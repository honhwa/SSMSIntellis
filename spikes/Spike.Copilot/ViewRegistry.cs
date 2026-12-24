using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Language.Suggestions;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Utilities;

namespace Spike.Copilot
{
    internal sealed class ViewState
    {
        public int Id;
        public IVsTextView VsView;
        public IWpfTextView WpfView;
        public CopilotFilter Filter;
        public string AttachedBy;
        public int ReattachCount;
        public string LastProbe = "<none>";
        public volatile bool Closed;

        // Ghost state (D1), written by SuggestionServiceBase event handlers (any thread), read at Tab time (UI thread).
        public int GhostVisible;          // 0/1, Volatile
        public int GhostKind;             // GhostKind
        public volatile string GhostProvider = "<none>";
        public long DisplayCount, AcceptCount, DismissCount, RejectCount;
        public long LastDisplayedTicks;

        // D2 cross-check (UI thread only).
        public int OptGrayText = -1;

        // Command routing evidence (UI thread only).
        public volatile string LastWatchedExec = "<none>";
        public long LastWatchedExecTicks;
        public long OurCommitCount;

        // Key-route probe (UI thread only).
        public long KeySeq;
        public string LastKeyName = "<none>";
        public long LastKeyTicks;
        public string ExecSeenSinceKey = "<none>";
        public long KeyWindowUntilTicks;
    }

    /// <summary>UI-thread-only registry: exactly one filter per IVsTextView. Lookup by ITextView is thread-safe (CWT).</summary>
    internal static class ViewRegistry
    {
        private static readonly Dictionary<IVsTextView, ViewState> ByAdapter = new Dictionary<IVsTextView, ViewState>();
        private static readonly ConditionalWeakTable<ITextView, ViewState> ByWpf = new ConditionalWeakTable<ITextView, ViewState>();
        private static int _nextId;

        /// <summary>Tracked SQL view that currently has aggregate keyboard focus (UI thread), or null.</summary>
        public static ViewState Focused;

        public static IEnumerable<ViewState> All
        {
            get
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                return new List<ViewState>(ByAdapter.Values);
            }
        }

        public static int Count => ByAdapter.Count;

        /// <summary>Thread-safe lookup for event callbacks. Null when not a tracked SQL view.</summary>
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
            var filter = new CopilotFilter(st);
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
                wpf.GotAggregateFocus += (s, e) => { Focused = st; };
                wpf.LostAggregateFocus += (s, e) => { if (ReferenceEquals(Focused, st)) Focused = null; };
                if (wpf.HasAggregateFocus) Focused = st;
            }

            SpikeLog.Write("attach",
                "view=" + st.Id + "\tby=" + by + "\t" + evidence +
                "\tct=" + (wpf?.TextBuffer?.ContentType?.TypeName ?? "<null>") +
                "\troles=" + (wpf != null ? string.Join(",", wpf.Roles) : "<null>") +
                "\tnextType=" + ChainProbe.Describe(next) + "\t" + SpikeState.Describe() +
                "\tserviceAvailable=" + GhostTracker.B(GhostTracker.ServiceAvailable));

            if (wpf != null) GhostTracker.AttachOptionChannel(st);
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
                if (ReferenceEquals(Focused, st)) Focused = null;
                ByAdapter.Remove(vsView);
                int hr = vsView.RemoveCommandFilter(st.Filter);
                SpikeLog.Write("detach",
                    "view=" + st.Id + "\thr=0x" + hr.ToString("X8") + "\treattachCount=" + st.ReattachCount +
                    "\tdisplayed=" + st.DisplayCount + "\taccepted=" + st.AcceptCount + "\tdismissed=" + st.DismissCount +
                    "\trejected=" + st.RejectCount + "\tourCommits=" + st.OurCommitCount);
            }
            catch (Exception ex)
            {
                Guard.Report("Detach", ex);
            }
        }
    }

    /// <summary>
    /// Attach path (PLAN §5.2 primary): adapter-level MEF listener. Predicate is provisional (see ViewPredicate).
    /// MEF part: does not depend on the package being loaded (P-23).
    /// </summary>
    [Export(typeof(IVsTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    [TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]
    internal sealed class CopilotViewListener : IVsTextViewCreationListener
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;

        // Public VS SDK type (Microsoft.VisualStudio.Language). AllowDefault: never fail composition if the editor lacks it.
        [Import(AllowDefault = true)] internal SuggestionServiceBase SuggestionService = null;

        public void VsTextViewCreated(IVsTextView textViewAdapter)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                SpikeLog.SetUiThread(Environment.CurrentManagedThreadId);
                GhostTracker.EnsureInit(SuggestionService);
                KeyRouteProbe.EnsureInstalled();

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
