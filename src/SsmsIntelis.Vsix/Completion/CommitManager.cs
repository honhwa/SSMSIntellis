using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Threading;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using InsertPlan = SsmsIntelis.Core.Completion.InsertPlan;
using SsmsIntelis.Host.Diagnostics;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Vsix.Editor;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Completion
{
    [Export(typeof(IAsyncCompletionCommitManagerProvider))]
    [Name("SsmsIntelis.CommitManager")]
    [ContentType("SQL")]
    internal sealed class CommitManagerProvider : IAsyncCompletionCommitManagerProvider
    {
        [Import] internal ITextUndoHistoryRegistry UndoRegistry = null;

        public IAsyncCompletionCommitManager GetOrCreate(ITextView textView)
        {
            if (CommitManager.UndoRegistry == null) CommitManager.UndoRegistry = UndoRegistry;
            try { return ViewSession.Of(textView) != null ? CommitManager.Instance : null; }
            catch (Exception ex) { Log.Error("CommitManagerProvider.GetOrCreate", ex); return null; }
        }
    }

    /// <summary>
    /// CommitPolicy adapter. Tab ('\t') and Enter ('\n') arrive in TryCommit as gestures. Typed characters only reach
    /// TryCommit when ShouldCommitCompletion says Commit; otherwise the editor inserts them (SPIKE-006 7h fix: the
    /// spike's CancelCommit swallowed the char). '\0' (double click, unique Ctrl+Space) always commits.
    /// </summary>
    internal sealed class CommitManager : IAsyncCompletionCommitManager
    {
        public static readonly CommitManager Instance = new CommitManager();
        private static readonly char[] SpaceOnly = { ' ' };
        private static readonly char[] None = new char[0];

        private CommitManager() { }

        /// <summary>Set by the provider (MEF); null → the single ITextEdit is still one undo unit.</summary>
        internal static ITextUndoHistoryRegistry UndoRegistry;

        public IEnumerable<char> PotentialCommitCharacters => IntelisRuntime.Options.CommitOnSpace ? SpaceOnly : None;

        public bool ShouldCommitCompletion(IAsyncCompletionSession session, SnapshotPoint location, char typedChar, CancellationToken token)
        {
            try
            {
                if (!IntelisRuntime.Enabled) return false;
                // The selection is not known here without blocking; TryCommit re-checks against the real item.
                return CommitPolicy.Decide(Map(typedChar), IntelisRuntime.Options, string.Empty, null) == CommitDecision.Commit;
            }
            catch (Exception ex)
            {
                Log.Error("CommitManager.ShouldCommitCompletion", ex);
                return false;
            }
        }

        public CommitResult TryCommit(IAsyncCompletionSession session, ITextBuffer buffer, CompletionItem item, char typedChar, CancellationToken token)
        {
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                if (item == null || !item.Properties.TryGetProperty(typeof(PresentedItem), out PresentedItem p)) return CommitResult.Unhandled;

                SnapshotSpan span = session.ApplicableToSpan.GetSpan(buffer.CurrentSnapshot);
                CommitDecision d = typedChar == '\0'
                    ? CommitDecision.Commit
                    : CommitPolicy.Decide(Map(typedChar), IntelisRuntime.Options, p.InsertText, span.GetText(), p.CommitTabOnly);

                switch (d)
                {
                    case CommitDecision.Commit:
                        InsertPlan plan = p.Plan;
                        if (plan == null && !p.CommitTabOnly)
                        {
                            using (var edit = buffer.CreateEdit())
                            {
                                edit.Replace(span, p.InsertText);
                                edit.Apply();
                            }
                        }
                        else
                        {
                            session.Properties.TryGetProperty(typeof(SessionData), out SessionData sd);
                            ApplyPlan(sd, buffer, span, p, plan);
                        }

                        LatencyRecorder.Shared.Record(t0, Stopwatch.GetTimestamp(), LatencyKind.Commit);
                        RecordUsage(session, p);
                        // Tab/Enter are consumed; a typed commit char (Space) is still inserted after the item.
                        return new CommitResult(true, CommitBehavior.None);
                    case CommitDecision.DismissAndPassThrough:
                        return new CommitResult(true, CommitBehavior.RaiseFurtherReturnKeyAndTabKeyCommandHandlers);
                    default:
                        return CommitResult.Unhandled;
                }
            }
            catch (Exception ex)
            {
                Log.Error("CommitManager.TryCommit", ex);
                return CommitResult.Unhandled;
            }
        }

        /// <summary>
        /// UI thread. Plan / Tab-only item (phase4 §6): one ITextEdit inside one undo transaction (one Ctrl+Z removes the whole
        /// expansion), then the placeholder session or the final caret; with no stops, Host's DecideAfterCommit may open a new list.
        /// </summary>
        private static void ApplyPlan(SessionData sd, ITextBuffer buffer, SnapshotSpan applicable, PresentedItem p, InsertPlan plan)
        {
            ITextSnapshot snap = buffer.CurrentSnapshot;
            TextRange? engine = null;
            if (sd?.EngineSpan != null && sd.EngineSpan.TextBuffer == buffer)
            {
                Span e = sd.EngineSpan.GetSpan(snap).Span;
                engine = new TextRange(e.Start, e.End);
            }

            TextRange r = PlaceholderRules.CommitRange(new TextRange(applicable.Start.Position, applicable.End.Position), engine, plan != null, p.CommitTabOnly);
            var target = new SnapshotSpan(snap, Span.FromBounds(r.Start, r.End));
            InsertPlan np = plan?.NormalizeNewlines(LineBreakAt(target.Start));
            string text = np != null ? np.Text : p.InsertText;

            ITextUndoHistory history = null;
            try { UndoRegistry?.TryGetHistory(buffer, out history); } catch (Exception ex) { Log.Error("CommitManager.UndoHistory", ex); }
            ITextUndoTransaction tx = null;
            try { tx = history?.CreateTransaction("SSMSIntellis: " + p.DisplayText); } catch (Exception ex) { Log.Error("CommitManager.UndoTransaction", ex); }
            ITextSnapshot after;
            try
            {
                using (var edit = buffer.CreateEdit())
                {
                    edit.Replace(target, text);
                    after = edit.Apply();
                    if (edit.Canceled) { tx?.Cancel(); return; }
                }

                tx?.Complete();
            }
            finally
            {
                tx?.Dispose(); // an uncompleted transaction is cancelled
            }

            ViewSession view = sd?.View;
            if (np == null || view == null) return;
            int close = TypeOverRules.AutoCloseOffset(p.Kind, np);
            if (close >= 0) view.TypeOver.Add(after, r.Start + close);
            if (view.Placeholders.Start(after, r.Start, np)) return;
            AfterCommit(view, after, r.Start + np.CaretOffset, p.Kind, np);
        }

        /// <summary>UI thread, cheap: "most picked first" counts this commit of our item (work runs on the thread pool).</summary>
        private static void RecordUsage(IAsyncCompletionSession session, PresentedItem p)
        {
            try
            {
                if (session.Properties.TryGetProperty(typeof(SessionData), out SessionData sd)) sd?.View?.RecordUsage(p);
            }
            catch (Exception ex)
            {
                Log.Error("CommitManager.RecordUsage", ex);
            }
        }

        /// <summary>Line break of the document at <paramref name="at"/> (Host rule: this line, the line above, else CRLF).</summary>
        private static string LineBreakAt(SnapshotPoint at)
        {
            ITextSnapshotLine line = at.GetContainingLine();
            string current = line.LineBreakLength > 0 ? line.GetLineBreakText() : null;
            string previous = null;
            if (current == null && line.LineNumber > 0)
            {
                ITextSnapshotLine prev = at.Snapshot.GetLineFromLineNumber(line.LineNumber - 1);
                previous = prev.GetLineBreakText();
            }

            return PlaceholderRules.LineBreak(current, previous);
        }

        /// <summary>
        /// UI thread, after a plan without stops (owner rule: <c>ssf</c> + Tab opens the table list). Analysis off the UI thread;
        /// Host's DecideAfterCommit decides; the session is opened only if the caret and text did not change meanwhile.
        /// </summary>
        private static void AfterCommit(ViewSession view, ITextSnapshot after, int caret, SsmsIntelis.Core.Completion.CompletionItemKind kind, InsertPlan plan)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await System.Threading.Tasks.TaskScheduler.Default;
                    if (!IntelisRuntime.Enabled) return;
                    var ctx = view.Analyze(after, caret);
                    if (TriggerPolicy.DecideAfterCommit(ctx, kind, plan, IntelisRuntime.Enabled) != TriggerDecision.Start) return;
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(alwaysYield: true);
                    if (!IntelisRuntime.Enabled || view.View.IsClosed || view.Placeholders.IsActive) return;
                    SnapshotPoint now = view.View.Caret.Position.BufferPosition;
                    if (now.Snapshot.TextBuffer != after.TextBuffer || now.Snapshot.Version.VersionNumber != after.Version.VersionNumber || now.Position != caret) return;
                    var open = IntelisRuntime.Broker?.GetSession(view.View);
                    if (open != null && !open.IsDismissed) return;
                    view.Filter?.TriggerExplicit();
                }
                catch (Exception ex)
                {
                    Log.Error("CommitManager.AfterCommit", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        private static CommitKey Map(char c)
        {
            switch (c)
            {
                case '\t': return CommitKey.Tab;
                case '\n':
                case '\r': return CommitKey.Enter;
                case ' ': return CommitKey.Space;
                default: return CommitKey.Other;
            }
        }
    }
}
