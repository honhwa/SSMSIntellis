using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;
using SsmsIntelis.Vsix.Infrastructure;

// VSTHRD010: every COM call below runs on the UI thread (MEF listener callbacks, checked with CheckAccess where needed).
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>SPIKE-001: a buffer is T-SQL when its legacy LS is {c4d96929-…} (RadLangSvc). Positive results are cached on the buffer.</summary>
    internal static class SqlViewPredicate
    {
        public static readonly Guid SqlLanguageServiceGuid = new Guid("c4d96929-a9b0-42cc-b3e0-adac0435d7f2");
        private static readonly object PositiveKey = new object();

        public static bool IsSqlBuffer(IVsEditorAdaptersFactoryService adapters, ITextBuffer buffer)
        {
            if (buffer == null) return false;
            if (buffer.Properties.ContainsProperty(PositiveKey)) return true;
            if (adapters == null || !ThreadHelper.CheckAccess()) return false;
            var vsBuffer = adapters.GetBufferAdapter(buffer);
            if (vsBuffer == null) return false;
            if (vsBuffer.GetLanguageServiceID(out Guid ls) != VSConstants.S_OK || ls != SqlLanguageServiceGuid) return false;
            buffer.Properties[PositiveKey] = true;
            return true;
        }
    }

    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("SQL")]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class ViewListener : IVsTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;
        [Import] internal IAsyncCompletionBroker Broker = null;

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            try
            {
                if (IntelisRuntime.Broker == null) IntelisRuntime.Broker = Broker;
                var wpf = Adapters?.GetWpfTextView(textViewAdapter);
                if (wpf == null) return;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                if (SqlViewPredicate.IsSqlBuffer(Adapters, wpf.TextBuffer)) Register(textViewAdapter, wpf);
                else ScheduleRecheck(textViewAdapter, wpf);
                UiStallWatch.Check("view-created", t0);
            }
            catch (Exception ex)
            {
                Log.Error("ViewListener.VsTextViewCreated", ex);
            }
        }

        private static readonly int[] RecheckDelaysMs = { 50, 100, 250, 400, 1200 };

        /// <summary>The LS can be assigned after view creation; re-evaluate at 50 ms … 2 s (SPIKE-001; G1: typing starts early).</summary>
        private void ScheduleRecheck(IVsTextView adapter, IWpfTextView wpf)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    // G1: a new query window can be typed into right away; register as soon as the LS is known.
                    int waited = 0;
                    foreach (int delay in RecheckDelaysMs)
                    {
                        await Task.Delay(delay).ConfigureAwait(false);
                        waited += delay;
                        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                        if (wpf.IsClosed) return;
                        if (SqlViewPredicate.IsSqlBuffer(Adapters, wpf.TextBuffer))
                        {
                            Log.Trace("view-registered-late\tafterMs=" + waited + "\tdocLen=" + wpf.TextBuffer.CurrentSnapshot.Length);
                            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                            Register(adapter, wpf);
                            UiStallWatch.Check("view-registered", t0);
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("ViewListener.Recheck", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        private static void Register(IVsTextView adapter, IWpfTextView wpf)
        {
            if (wpf.Properties.ContainsProperty(typeof(ViewSession))) return;
            var session = new ViewSession(adapter, wpf);
            wpf.Properties[typeof(ViewSession)] = session;

            var filter = new CommandFilter(session);
            if (adapter.AddCommandFilter(filter, out IOleCommandTarget next) == VSConstants.S_OK && next != null)
            {
                filter.Next = next;
                session.Filter = filter;
            }
            else
            {
                Log.Info("command-filter-attach-failed\t" + session.FrameId);
            }

            wpf.GotAggregateFocus += OnFocus;
            wpf.Closed += OnClosed;
            IntelisRuntime.Sessions[session] = 0;
            Connection.ConnectionBridge.Instance?.Attach(session);
            if (wpf.HasAggregateFocus) Connection.ConnectionBridge.Instance?.OnFocus(session);
        }

        private static void OnFocus(object sender, EventArgs e)
        {
            try
            {
                var s = ViewSession.Of(sender as ITextView);
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                if (s != null) Connection.ConnectionBridge.Instance?.OnFocus(s);
                UiStallWatch.Check("focus", t0);
            }
            catch (Exception ex)
            {
                Log.Error("ViewListener.OnFocus", ex);
            }
        }

        private static void OnClosed(object sender, EventArgs e)
        {
            try
            {
                var wpf = sender as IWpfTextView;
                var s = ViewSession.Of(wpf);
                if (s == null) return;
                s.Placeholders.End("closed");
                s.TypeOver.Clear();
                wpf.GotAggregateFocus -= OnFocus;
                wpf.Closed -= OnClosed;
                wpf.Properties.RemoveProperty(typeof(ViewSession));
                IntelisRuntime.Sessions.TryRemove(s, out _);
                Connection.ConnectionBridge.Instance?.Detach(s);
                if (s.Filter != null) s.VsView.RemoveCommandFilter(s.Filter);
                s.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("ViewListener.OnClosed", ex);
            }
        }
    }
}
