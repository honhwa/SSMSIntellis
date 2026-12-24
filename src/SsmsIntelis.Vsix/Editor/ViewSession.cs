using System;
using System.Threading;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>Per tracked SQL view: one CompletionController, the command filter and the frame id. Disposed on close.</summary>
    internal sealed class ViewSession : IDisposable
    {
        private readonly object _sync = new object();
        private ITextSnapshot _synced;
        private long _lastTypechar;

        public ViewSession(IVsTextView vsView, IWpfTextView view)
        {
            VsView = vsView;
            View = view;
            FrameId = "view-" + Guid.NewGuid().ToString("N");
            Controller = new CompletionController(IntelisRuntime.Options, Log.EngineError) { Snippets = IntelisRuntime.Snippets, Usage = IntelisRuntime.Usage };
            Placeholders = new PlaceholderAdapter(view);
            TypeOver = new TypeOverTracker();
        }

        public IVsTextView VsView { get; }
        public IWpfTextView View { get; }
        public string FrameId { get; }
        public CompletionController Controller { get; }
        public CommandFilter Filter { get; set; }

        /// <summary>UI thread: the placeholder (tab stop) session adapter of this view (SSMS-004).</summary>
        public PlaceholderAdapter Placeholders { get; }

        /// <summary>UI thread: auto-inserted ")" tracking for type-over (SSMS-004).</summary>
        public TypeOverTracker TypeOver { get; }

        /// <summary>UI thread: the hosting window frame and its DocView (SqlScriptEditorControl), resolved by ConnectionBridge.</summary>
        public Microsoft.VisualStudio.Shell.Interop.IVsWindowFrame Frame { get; set; }

        public object DocView { get; set; }

        /// <summary>Removes the per-editor event handlers (set by ConnectionBridge).</summary>
        public Action UnhookDocView { get; set; }

        /// <summary>Last Query.Execute batch not yet confirmed by the editor's completion event (ConnectionBridge).</summary>
        public Connection.ExecutedBatch PendingBatch;

        /// <summary>H1: 1 once this view used its one restart of an editor-dismissed session (Interlocked).</summary>
        public int FirstSessionRestarted;

        public static ViewSession Of(ITextView view) =>
            view != null && view.Properties.TryGetProperty(typeof(ViewSession), out ViewSession s) ? s : null;

        /// <summary>Stopwatch tick of the last TYPECHAR entry (UI thread writes, the item manager consumes).</summary>
        public void MarkTypechar(long ticks) => Volatile.Write(ref _lastTypechar, ticks);

        /// <summary>UI thread: true only while our own command filter triggers a session (tells our Ctrl+Space from the legacy shim's Invoke).</summary>
        public bool OwnTrigger { get; set; }

        /// <summary>Buffer version of the last recompute restart (ItemManager loop guard); -1 for none.</summary>
        public int LastRecomputeVersion { get; set; } = -1;

        public long TakeTypechar() => Interlocked.Exchange(ref _lastTypechar, 0);

        /// <summary>Background thread. Feeds the controller the edits since the last computed snapshot (one envelope change).</summary>
        public PresentedList Compute(ITextSnapshot snapshot, int caret)
        {
            ISchemaCatalog catalog = IntelisRuntime.Tracker?.CatalogFor(FrameId);
            string server = UsageServerKey();
            lock (_sync)
            {
                TextChange? change = Diff(_synced, snapshot);
                var list = Controller.Compute(new SnapshotTextSource(snapshot), change, caret, catalog, server);
                _synced = snapshot;
                return list;
            }
        }

        /// <summary>Any thread, lock-free: the server of this view's connection ("most picked first" key); null when not connected.</summary>
        private string UsageServerKey() => IntelisRuntime.Tracker?.KeyFor(FrameId)?.Server;

        /// <summary>
        /// UI thread, after our item was committed: counts the pick on the thread pool (the store may load its file on first use;
        /// the disk write is debounced inside the store). No-op rules live in Host (CompletionController.RecordUsage).
        /// </summary>
        public void RecordUsage(Host.Presentation.PresentedItem item)
        {
            if (item == null || Controller.Usage == null || !IntelisRuntime.Options.UsageRanking) return;
            string server = UsageServerKey();
            if (string.IsNullOrWhiteSpace(server)) return;
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try { Controller.RecordUsage(server, item); }
                catch (Exception ex) { Log.Error("ViewSession.RecordUsage", ex); }
            });
        }

        /// <summary>Background thread. Analysis only at <paramref name="caret"/> (DecideAfterCommit), same envelope sync as Compute.</summary>
        public Core.Completion.CompletionContext Analyze(ITextSnapshot snapshot, int caret)
        {
            lock (_sync)
            {
                TextChange? change = Diff(_synced, snapshot);
                var ctx = Controller.Analyze(new SnapshotTextSource(snapshot), change, caret);
                _synced = snapshot;
                return ctx;
            }
        }

        /// <summary>
        /// Background thread. Host decides whether a session should start now that <paramref name="db"/> is loaded (D-028).
        /// The controller re-analyzes from a full reset, so the next Compute must also reset (no envelope diff).
        /// </summary>
        public bool ShouldRestartAfterLoad(ITextSnapshot snapshot, int caret, string db)
        {
            lock (_sync)
            {
                try
                {
                    return Controller.ShouldRestartAfterLoad(new SnapshotTextSource(snapshot), caret, db);
                }
                finally
                {
                    _synced = null;
                }
            }
        }

        /// <summary>Envelope of all changes between two versions of the same buffer, in old-text coordinates; null = full reset.</summary>
        private static TextChange? Diff(ITextSnapshot from, ITextSnapshot to)
        {
            if (from == null || from.TextBuffer != to.TextBuffer || from.Version.VersionNumber >= to.Version.VersionNumber) return null;
            int s = -1, oe = 0, ne = 0;
            for (ITextVersion v = from.Version; v != null && v != to.Version; v = v.Next)
            {
                if (v.Changes == null) return null;
                foreach (ITextChange c in v.Changes)
                {
                    if (s < 0) { s = c.OldPosition; oe = c.OldEnd; ne = c.NewEnd; continue; }
                    int start = Math.Min(s, c.OldPosition);
                    oe += Math.Max(0, c.OldEnd - ne);
                    ne = Math.Max(ne, c.OldEnd) + c.Delta;
                    s = start;
                }
            }

            if (s < 0) return null;
            return new TextChange(s, oe - s, ne - s);
        }

        public void Dispose()
        {
            try
            {
                IntelisRuntime.Tracker?.Forget(FrameId);
                Controller.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("ViewSession.Dispose", ex);
            }
        }
    }

    /// <summary>ITextSource over an immutable ITextSnapshot (thread-safe).</summary>
    internal sealed class SnapshotTextSource : ITextSource
    {
        private readonly ITextSnapshot _s;

        public SnapshotTextSource(ITextSnapshot s) { _s = s; }

        public int Length => _s.Length;

        public char this[int index] => _s[index];

        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count) =>
            _s.CopyTo(sourceIndex, destination, destinationIndex, count);
    }
}
