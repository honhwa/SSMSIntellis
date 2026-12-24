using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace Spike.Suppression
{
    internal sealed class ViewState
    {
        public int Id;
        public IVsTextView VsView;
        public IWpfTextView WpfView;
        public SuppressionFilter Filter;
        public string AttachedBy;
        public int ReattachCount;
        public string LastProbe = "<none>";
        public bool Closed;
    }

    /// <summary>UI-thread-only registry: exactly one filter per IVsTextView.</summary>
    internal static class ViewRegistry
    {
        private static readonly Dictionary<IVsTextView, ViewState> ByAdapter = new Dictionary<IVsTextView, ViewState>();
        private static readonly ConditionalWeakTable<ITextView, ViewState> ByWpf = new ConditionalWeakTable<ITextView, ViewState>();
        private static int _nextId;

        public static IEnumerable<ViewState> All
        {
            get
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                return new List<ViewState>(ByAdapter.Values);
            }
        }

        public static int Count => ByAdapter.Count;

        /// <summary>Thread-safe lookup for MEF callbacks (CWT is thread-safe). Null when not a tracked SQL view.</summary>
        public static ViewState Find(ITextView view)
        {
            if (view == null) return null;
            return ByWpf.TryGetValue(view, out var st) && !st.Closed ? st : null;
        }

        public static void Attach(IVsTextView vsView, IWpfTextView wpf, string by, string evidence)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (ByAdapter.TryGetValue(vsView, out var existing))
            {
                SpikeLog.Write("attach-skip-duplicate", "view=" + existing.Id + "\tby=" + by);
                return;
            }

            var st = new ViewState { Id = ++_nextId, VsView = vsView, WpfView = wpf, AttachedBy = by };
            var filter = new SuppressionFilter(st);
            int hr = vsView.AddCommandFilter(filter, out IOleCommandTarget next);
            if (hr != VSConstants.S_OK || next == null)
            {
                SpikeLog.Write("attach-failed", "view=" + st.Id + "\thr=0x" + hr.ToString("X8") + "\t" + evidence);
                return;
            }

            filter.Next = next;
            st.Filter = filter;
            ByAdapter[vsView] = st;
            if (wpf != null)
            {
                ByWpf.Add(wpf, st);
                wpf.Closed += (s, e) => Detach(vsView);
            }

            SpikeLog.Write("attach",
                "view=" + st.Id + "\tby=" + by + "\t" + evidence +
                "\tct=" + (wpf?.TextBuffer?.ContentType?.TypeName ?? "<null>") +
                "\tnextType=" + ChainProbe.Describe(next) +
                "\tmode=" + SpikeState.EffectiveName + "\tswFreq=" + SpikeState.SwFrequency);

            ChainProbe.ProbeNow(st, "attach+0");
            ChainProbe.Schedule(st, 750, "attach+750ms");
            ChainProbe.Schedule(st, 3000, "attach+3s");
        }

        private static void Detach(IVsTextView vsView)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (!ByAdapter.TryGetValue(vsView, out var st)) return;
                st.Closed = true;
                ByAdapter.Remove(vsView);
                int hr = vsView.RemoveCommandFilter(st.Filter);
                SpikeLog.Write("detach", "view=" + st.Id + "\thr=0x" + hr.ToString("X8") + "\treattachCount=" + st.ReattachCount);
            }
            catch (Exception ex)
            {
                Guard.Report("Detach", ex);
            }
        }
    }

    /// <summary>
    /// Attach path (PLAN §5.2 primary): adapter-level MEF listener. Predicate is provisional (see ViewPredicate).
    /// </summary>
    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class SuppressionViewListener : IVsTextViewCreationListener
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
                NativeCompletion.Init(LegacyBroker, AsyncBroker);

                var wpf = Adapters?.GetWpfTextView(textViewAdapter);
                if (ViewPredicate.IsSqlQueryView(textViewAdapter, out string evidence))
                {
                    ViewRegistry.Attach(textViewAdapter, wpf, "creation", evidence);
                }
                else
                {
                    SpikeLog.Write("not-target", evidence + "\tct=" + (wpf?.TextBuffer?.ContentType?.TypeName ?? "<null>"));
                    ScheduleRecheck(textViewAdapter, wpf);
                }
            }
            catch (Exception ex)
            {
                Guard.Report("VsTextViewCreated", ex);
            }
        }

        /// <summary>The language service may be assigned to the buffer after view creation; re-evaluate once.</summary>
        private static void ScheduleRecheck(IVsTextView adapter, IWpfTextView wpf)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(750).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (wpf != null && wpf.IsClosed) return;
                    if (ViewPredicate.IsSqlQueryView(adapter, out string evidence))
                    {
                        ViewRegistry.Attach(adapter, wpf, "recheck+750ms", evidence);
                    }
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
