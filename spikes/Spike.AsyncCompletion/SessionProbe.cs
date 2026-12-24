using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Threading;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text.Editor;

namespace Spike.AsyncCompletion
{
    /// <summary>
    /// One probe per async completion session (stored in session.Properties, created thread-safely).
    /// Latency end points:
    ///   "items-updated" = IAsyncCompletionSession.ItemsUpdated (worker thread, filtering + sorting finished), timestamp first.
    ///   "ui-idle"       = a Background-priority dispatcher callback queued from ItemsUpdated; it runs after the presenter's
    ///                     Normal-priority update and the Render pass, so it is an upper bound for "list visible".
    /// Start point: "key" lines from the no-op command filter (Stopwatch at filter entry).
    /// </summary>
    internal sealed class SessionProbe
    {
        private static int _nextSession;
        private static long _updSeq;

        public int SessionId;
        public int ViewId;
        private int _updates;
        private readonly IAsyncCompletionSession _session;

        private SessionProbe(IAsyncCompletionSession session, string by)
        {
            _session = session;
            SessionId = Interlocked.Increment(ref _nextSession);
            ViewId = ViewRegistry.IdOf(session.TextView);
            session.ItemsUpdated += OnItemsUpdated;
            session.ItemCommitted += OnItemCommitted;
            session.Dismissed += OnDismissed;
            SpikeLog.Write("session-probe",
                "view=" + ViewId + "\tsession=" + SessionId + "\tby=" + by + "\tct=" + session.TextView.TextBuffer.ContentType.TypeName +
                "\tsw=" + Stopwatch.GetTimestamp());
        }

        public static SessionProbe Attach(IAsyncCompletionSession session, string by)
        {
            return session.Properties.GetOrCreateSingletonProperty(typeof(SessionProbe), () => new SessionProbe(session, by));
        }

        private void OnItemsUpdated(object sender, ComputedCompletionItemsEventArgs e)
        {
            long sw = Stopwatch.GetTimestamp();
            try
            {
                long upd = Interlocked.Increment(ref _updSeq);
                int n = Interlocked.Increment(ref _updates);
                var items = e.Items;
                int count = items.Items is System.Collections.Generic.IReadOnlyCollection<CompletionItem> col ? col.Count : -1;
                string sel = items.SelectedItem?.DisplayText ?? "<none>";

                string composition = "";
                if (n == 1)
                {
                    // First update only: are native (foreign) items merged into the same list?
                    int ours = 0, foreign = 0;
                    string firstForeign = null;
                    foreach (var it in items.Items)
                    {
                        if (ReferenceEquals(it.Source, SpikeCompletionSource.Instance)) ours++;
                        else { foreign++; if (firstForeign == null) firstForeign = it.DisplayText + "|" + it.Source?.GetType().FullName; }
                    }

                    composition = "\tours=" + ours + "\tforeign=" + foreign + "\tfirstForeign=" + (firstForeign ?? "<none>");
                }

                SpikeLog.Write("items-updated",
                    "view=" + ViewId + "\tsession=" + SessionId + "\tupd=" + upd + "\tn=" + n + "\tcount=" + count + "\tsel=" + sel +
                    "\tsoft=" + SpikeState.B(items.UsesSoftSelection) + composition + "\tsw=" + sw);

                if (_session.TextView is IWpfTextView wpf)
                {
#pragma warning disable VSTHRD001 // intentional: the explicit Background priority is the measurement (runs after Render)
                    _ = wpf.VisualElement.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        long sw2 = Stopwatch.GetTimestamp();
                        SpikeLog.Write("ui-idle", "view=" + ViewId + "\tsession=" + SessionId + "\tupd=" + upd + "\tsw=" + sw2);
                    }));
#pragma warning restore VSTHRD001
                }
            }
            catch (Exception ex)
            {
                Guard.Report("SessionProbe.ItemsUpdated", ex);
            }
        }

        private void OnItemCommitted(object sender, CompletionItemEventArgs e)
        {
            try
            {
                SpikeLog.Write("session-committed",
                    "view=" + ViewId + "\tsession=" + SessionId + "\titem=" + e.Item?.DisplayText + "\tsw=" + Stopwatch.GetTimestamp());
            }
            catch (Exception ex)
            {
                Guard.Report("SessionProbe.ItemCommitted", ex);
            }
        }

        private void OnDismissed(object sender, EventArgs e)
        {
            try
            {
                SpikeLog.Write("session-dismissed",
                    "view=" + ViewId + "\tsession=" + SessionId + "\tupdates=" + _updates + "\tsw=" + Stopwatch.GetTimestamp());
                _session.ItemsUpdated -= OnItemsUpdated;
                _session.ItemCommitted -= OnItemCommitted;
                _session.Dismissed -= OnDismissed;
            }
            catch (Exception ex)
            {
                Guard.Report("SessionProbe.Dismissed", ex);
            }
        }
    }
}
