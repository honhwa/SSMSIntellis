using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

#pragma warning disable CS0618 // legacy ICompletionBroker: observation of the native (legacy) list only

namespace Spike.AsyncCompletion
{
    internal sealed class ViewState
    {
        public int Id;
        public IVsTextView VsView;
        public IWpfTextView WpfView;
        public NoOpFilter Filter;     // null while detached
        public bool Closed;
    }

    /// <summary>UI-thread registry of SQL views; thread-safe id lookup (CWT) for MEF/worker callbacks.</summary>
    internal static class ViewRegistry
    {
        private static readonly Dictionary<IVsTextView, ViewState> ByAdapter = new Dictionary<IVsTextView, ViewState>();
        private static readonly ConditionalWeakTable<ITextView, ViewState> ByView = new ConditionalWeakTable<ITextView, ViewState>();
        private static int _nextId;

        public static ICompletionBroker LegacyBroker;
        public static IAsyncCompletionBroker AsyncBroker;
        private static int _brokerHooked;

        public static int Count => ByAdapter.Count;

        public static int IdOf(ITextView view) => view != null && ByView.TryGetValue(view, out var st) ? st.Id : 0;

        public static List<ViewState> Snapshot()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return new List<ViewState>(ByAdapter.Values);
        }

        public static void HookBroker(ICompletionBroker legacy, IAsyncCompletionBroker asyncBroker)
        {
            if (Interlocked.CompareExchange(ref _brokerHooked, 1, 0) != 0) return;
            LegacyBroker = legacy;
            AsyncBroker = asyncBroker;
            if (asyncBroker != null) asyncBroker.CompletionTriggered += OnCompletionTriggered;
            SpikeLog.Write("broker-hooked", "legacy=" + SpikeState.B(legacy != null) + "\tasync=" + SpikeState.B(asyncBroker != null));
        }

        /// <summary>Every async session in the process; only SQL views are probed (sessions from the native LS included).</summary>
        private static void OnCompletionTriggered(object sender, CompletionTriggeredEventArgs e)
        {
            try
            {
                if (IdOf(e.TextView) == 0) return;
                var probe = SessionProbe.Attach(e.CompletionSession, "broker-triggered");
                SpikeLog.Write("async-triggered",
                    "view=" + probe.ViewId + "\tsession=" + probe.SessionId + "\tlegacyActive=" + SpikeState.B(LegacyActive(e.TextView)) +
                    "\tsw=" + System.Diagnostics.Stopwatch.GetTimestamp());
            }
            catch (Exception ex)
            {
                Guard.Report("OnCompletionTriggered", ex);
            }
        }

        public static bool LegacyActive(ITextView v)
        {
            try { return v != null && LegacyBroker != null && LegacyBroker.IsCompletionActive(v); } catch { return false; }
        }

        public static bool AsyncSessionOpen(ITextView v)
        {
            try { return v != null && AsyncBroker != null && AsyncBroker.GetSession(v) != null; } catch { return false; }
        }

        public static void Register(IVsTextView vsView, IWpfTextView wpf, string by)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (ByAdapter.ContainsKey(vsView)) return;
            var st = new ViewState { Id = ++_nextId, VsView = vsView, WpfView = wpf };
            ByAdapter[vsView] = st;
            if (wpf != null)
            {
                ByView.Add(wpf, st);
                wpf.Closed += (s, e) => Unregister(vsView);
            }

            SpikeLog.Write("view-registered",
                "view=" + st.Id + "\tby=" + by + "\tct=" + (wpf?.TextBuffer.ContentType.TypeName ?? "<null>") +
                "\tbaseChain=" + SqlBufferPredicate.DescribeBases(wpf?.TextBuffer.ContentType) +
                "\tasyncSupported=" + SpikeState.B(wpf != null && AsyncBroker != null && AsyncBroker.IsCompletionSupported(wpf.TextBuffer.ContentType)) +
                "\t" + SpikeState.Describe() + "\tswFreq=" + SpikeState.SwFrequency);

            if (SpikeState.FilterAttached) AttachFilter(st, by);
        }

        public static void AttachFilter(ViewState st, string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (st.Filter != null || st.Closed) return;
            var filter = new NoOpFilter(st);
            int hr = st.VsView.AddCommandFilter(filter, out IOleCommandTarget next);
            if (hr != VSConstants.S_OK || next == null)
            {
                SpikeLog.Write("filter-attach-failed", "view=" + st.Id + "\thr=0x" + hr.ToString("X8"));
                return;
            }

            filter.Next = next;
            st.Filter = filter;
            SpikeLog.Write("filter-attached", "view=" + st.Id + "\treason=" + reason + "\tnext=" + next.GetType().FullName);
        }

        public static void DetachFilter(ViewState st, string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (st.Filter == null) return;
            int hr = st.VsView.RemoveCommandFilter(st.Filter);
            st.Filter = null;
            SpikeLog.Write("filter-detached", "view=" + st.Id + "\treason=" + reason + "\thr=0x" + hr.ToString("X8"));
        }

        private static void Unregister(IVsTextView vsView)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (!ByAdapter.TryGetValue(vsView, out var st)) return;
                DetachFilter(st, "view-closed");
                st.Closed = true;
                ByAdapter.Remove(vsView);
                SpikeLog.Write("view-closed", "view=" + st.Id);
            }
            catch (Exception ex)
            {
                Guard.Report("Unregister", ex);
            }
        }
    }

    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class SpikeViewListener : IVsTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;
        [Import] internal ICompletionBroker LegacyBroker = null;
        [Import] internal IAsyncCompletionBroker AsyncBroker = null;

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                SpikeLog.SetUiThread(Environment.CurrentManagedThreadId);
                ViewRegistry.HookBroker(LegacyBroker, AsyncBroker);
                var wpf = Adapters?.GetWpfTextView(textViewAdapter);
                if (wpf == null) return;
                if (SqlBufferPredicate.IsSqlView(Adapters, wpf, "view-listener"))
                    ViewRegistry.Register(textViewAdapter, wpf, "creation");
                else
                    ScheduleRecheck(textViewAdapter, wpf);
            }
            catch (Exception ex)
            {
                Guard.Report("VsTextViewCreated", ex);
            }
        }

        /// <summary>The LS may be assigned to the buffer after view creation; re-evaluate once.</summary>
        private void ScheduleRecheck(IVsTextView adapter, IWpfTextView wpf)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(750).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (wpf.IsClosed) return;
                    if (SqlBufferPredicate.IsSqlView(Adapters, wpf, "view-listener-recheck"))
                        ViewRegistry.Register(adapter, wpf, "recheck+750ms");
                }
                catch (Exception ex)
                {
                    Guard.Report("Recheck", ex);
                }
            });
#pragma warning restore VSSDK007
        }
    }
}
