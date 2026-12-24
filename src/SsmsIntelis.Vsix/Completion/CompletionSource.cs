using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Vsix.Editor;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Completion
{
    /// <summary>Applicable span = identifier characters around the caret (VS adapter concern; Core keeps its own ReplaceSpan).</summary>
    internal static class WordSpan
    {
        public static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '#' || c == '$';

        public static SnapshotSpan Around(SnapshotPoint p)
        {
            var line = p.GetContainingLine();
            int start = p.Position, end = p.Position;
            while (start > line.Start.Position && IsWordChar(p.Snapshot[start - 1])) start--;
            while (end < line.End.Position && IsWordChar(p.Snapshot[end])) end++;
            return new SnapshotSpan(p.Snapshot, Span.FromBounds(start, end));
        }
    }

    /// <summary>Data our source leaves on the session for the item and commit managers.</summary>
    internal sealed class SessionData
    {
        public SessionData(ViewSession view, PresentedList list, Dictionary<PresentedItem, CompletionItem> map, long startTicks)
        {
            View = view;
            List = list;
            Map = map;
            StartTicks = startTicks;
        }

        public ViewSession View { get; }
        public PresentedList List { get; }
        public Dictionary<PresentedItem, CompletionItem> Map { get; }
        public long StartTicks { get; }

        /// <summary>Start of the word the session was opened for (H1 same-word check); null when unknown.</summary>
        public ITrackingPoint WordStart { get; set; }

        /// <summary>The engine's ReplaceSpan (edge-inclusive) for plan and Tab-only items (SSMS-004); null when unknown.</summary>
        public ITrackingSpan EngineSpan { get; set; }
        public int Updates;
        public int Committed;
        /// <summary>1 once a recompute restart was scheduled for this capped list.</summary>
        public int RecomputeRequested;
    }

    [Export(typeof(IAsyncCompletionSourceProvider))]
    [Name("SsmsIntelis.CompletionSource")]
    [ContentType("SQL")]
    internal sealed class CompletionSourceProvider : IAsyncCompletionSourceProvider
    {
        public IAsyncCompletionSource GetOrCreate(ITextView textView)
        {
            try
            {
                var view = ViewSession.Of(textView);
                if (view == null) return null;
                return textView.Properties.GetOrCreateSingletonProperty(typeof(CompletionSource), () => new CompletionSource(view));
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSourceProvider.GetOrCreate", ex);
                return null;
            }
        }
    }

    internal sealed class CompletionSource : IAsyncCompletionSource
    {
        private readonly ViewSession _view;

        public CompletionSource(ViewSession view) { _view = view; }

        /// <summary>UI thread, cheap: participation from TriggerPolicy. Context-dependent typed triggers are decided off the UI thread.</summary>
        public CompletionStartData InitializeCompletion(CompletionTrigger trigger, SnapshotPoint triggerLocation, CancellationToken token)
        {
            try
            {
                if (!IntelisRuntime.Enabled || !TryMap(trigger, out TriggerKind kind)) return CompletionStartData.DoesNotParticipateInCompletion;
                if (kind == TriggerKind.Explicit && !_view.OwnTrigger) Interlocked.Increment(ref IntelisRuntime.ForeignInvokes);
                // Typed: only characters that can start depending on context (never digits, F3); the context is decided off the UI thread.
                bool participate = kind == TriggerKind.Typed
                    ? TriggerPolicy.MayStart(trigger.Character)
                    : TriggerPolicy.Decide(kind, trigger.Character, sessionOpen: false, context: null) == TriggerDecision.Start;
                return participate
                    ? new CompletionStartData(CompletionParticipation.ProvidesItems, WordSpan.Around(triggerLocation))
                    : CompletionStartData.DoesNotParticipateInCompletion;
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSource.InitializeCompletion", ex);
                return CompletionStartData.DoesNotParticipateInCompletion;
            }
        }

        public Task<CompletionContext> GetCompletionContextAsync(IAsyncCompletionSession session, CompletionTrigger trigger,
            SnapshotPoint triggerLocation, SnapshotSpan applicableToSpan, CancellationToken token)
        {
            // Off the UI thread, from the immutable snapshot.
            return Task.Run(() => Compute(session, trigger, triggerLocation), token);
        }

        private CompletionContext Compute(IAsyncCompletionSession session, CompletionTrigger trigger, SnapshotPoint location)
        {
            try
            {
                if (!IntelisRuntime.Enabled || !TryMap(trigger, out TriggerKind kind)) return CompletionContext.Empty;
                PresentedList list = _view.Compute(location.Snapshot, location.Position);
                if (kind == TriggerKind.Typed)
                {
                    var d = TriggerPolicy.Decide(kind, trigger.Character, sessionOpen: false, context: list.Context, typedWord: list.Context.Filter);
                    string why = d != TriggerDecision.Start ? "policy-" + d : list.Items.Count == 0 ? "no-items" : null;
                    // Declines only (H1 evidence is in); no text, only lengths and kinds.
                    if (why != null && char.IsLetter(trigger.Character))
                        Log.Trace("start-declined\tch=" + Show(trigger.Character) + "\tkind=" + list.Context.Kind + "\tclause=" + list.Context.Clause +
                              "\tfilterLen=" + list.Context.Filter.Length + "\titems=" + list.Items.Count + "\tpool=" + list.Pool.Count +
                              "\tdocLen=" + location.Snapshot.Length + "\tpos=" + location.Position + "\tresult=" + why);
                    if (d != TriggerDecision.Start) { _view.TakeTypechar(); return CompletionContext.Empty; }
                }

                // No list on this key: drop its typechar mark, or a later list (cross-db restart) is timed from this old key.
                if (list.Items.Count == 0) { _view.TakeTypechar(); return CompletionContext.Empty; }

                // The whole pool goes to the session (hidden rows can come back on refilter, G3); the item manager shows list.Items first.
                var builder = ImmutableArray.CreateBuilder<CompletionItem>(list.Pool.Count);
                var map = new Dictionary<PresentedItem, CompletionItem>(list.Pool.Count);
                foreach (PresentedItem p in list.Pool)
                {
                    var item = new CompletionItem(p.DisplayText, this, GlyphMap.Get(p.GlyphId), ImmutableArray<CompletionFilter>.Empty,
                        p.Suffix ?? string.Empty, p.InsertText, p.DisplayText, p.FilterText, ImmutableArray<Microsoft.VisualStudio.Text.Adornments.ImageElement>.Empty);
                    item.Properties.AddProperty(typeof(PresentedItem), p);
                    builder.Add(item);
                    map[p] = item;
                }

                var data = new SessionData(_view, list, map, Stopwatch.GetTimestamp())
                {
                    WordStart = location.Snapshot.CreateTrackingPoint(WordSpan.Around(location).Start, PointTrackingMode.Negative),
                    EngineSpan = Track(location.Snapshot, list.Context.ReplaceSpan.Start, list.Context.ReplaceSpan.Length),
                };
                session.Properties[typeof(SessionData)] = data;
                Interlocked.Increment(ref IntelisRuntime.SessionsWithItems);
                session.ItemCommitted += (s, e) => Interlocked.Exchange(ref data.Committed, 1);
                session.Dismissed += (s, e) => OnDismissed(data);
                return new CompletionContext(builder.MoveToImmutable());
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSource.Compute", ex);
                return CompletionContext.Empty;
            }
        }

        /// <summary>
        /// SPIKE-006 note (c): count sessions that close within 1 s without a commit (reported by Write diagnostics).
        /// H1: a session the editor itself dismissed (ViewSpecificFormatMap on the first popup of a fresh view) is
        /// restarted once per view, as decided by TriggerPolicy.RestartOnForeignDismiss.
        /// </summary>
        private static void OnDismissed(SessionData data)
        {
            try
            {
                if (Volatile.Read(ref data.Committed) != 0) { Interlocked.Increment(ref IntelisRuntime.SessionsCommitted); return; }
                double ms = (Stopwatch.GetTimestamp() - data.StartTicks) * 1000.0 / Stopwatch.Frequency;
                bool shortLived = ms < 1000;
                bool canRestart = Volatile.Read(ref data.View.FirstSessionRestarted) == 0 && IntelisRuntime.Enabled;
                if (!shortLived && !canRestart) return;
                string who = FindDismisser();
                if (shortLived)
                {
                    Interlocked.Increment(ref IntelisRuntime.SessionsShortLived);
                    if (IntelisRuntime.ShortLivedDismissers.Count < 32 || IntelisRuntime.ShortLivedDismissers.ContainsKey(who))
                        IntelisRuntime.ShortLivedDismissers.AddOrUpdate(who, 1, (k, v) => v + 1);
                }

                if (!canRestart || !ThreadHelper.CheckAccess()) return;
                bool sameWord = CaretInSameWord(data, out string word);
                if (TriggerPolicy.IsNumericWord(word)) sameWord = false;
                if (!TriggerPolicy.RestartOnForeignDismiss(who, committed: false, data.List.Items.Count, ms, sameWord, alreadyRestarted: false)) return;
                if (Interlocked.CompareExchange(ref data.View.FirstSessionRestarted, 1, 0) != 0) return;
                char ch = word[word.Length - 1];
                Log.Info("first-session-restart\tdismisser=" + who + "\tageMs=" + ((int)ms).ToString(System.Globalization.CultureInfo.InvariantCulture));
                Interlocked.Increment(ref IntelisRuntime.FirstSessionRestarts);
                ViewSession view = data.View;
                // After the dismissal has finished: re-check the caret, then trigger ours as the self-start path does.
                _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
                {
                    try
                    {
                        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(alwaysYield: true);
                        if (!IntelisRuntime.Enabled || view.View.IsClosed || !CaretInSameWord(data, out string now) || now.Length == 0) return;
                        var open = IntelisRuntime.Broker?.GetSession(view.View);
                        if (open != null && !open.IsDismissed) return;
                        view.Filter?.TriggerTyped(now[now.Length - 1]);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("CompletionSource.FirstSessionRestart", ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSource.OnDismissed", ex);
            }
        }

        /// <summary>UI thread. The caret is at the end of a non-empty word starting where the session's word started.</summary>
        private static bool CaretInSameWord(SessionData data, out string word)
        {
            word = string.Empty;
            if (data.WordStart == null) return false;
            var caret = data.View.View.Caret.Position.BufferPosition;
            if (caret.Snapshot.TextBuffer != data.WordStart.TextBuffer) return false;
            int start = data.WordStart.GetPosition(caret.Snapshot);
            var line = caret.GetContainingLine();
            int s = caret.Position;
            while (s > line.Start.Position && WordSpan.IsWordChar(caret.Snapshot[s - 1])) s--;
            if (s != start || s == caret.Position) return false;
            word = caret.Snapshot.GetText(s, caret.Position - s);
            return true;
        }

        /// <summary>F1 diagnostics: the first caller type outside the editor's async completion internals (type names only).</summary>
        private static string FindDismisser()
        {
            try
            {
                var st = new StackTrace(2, false);
                string who = "unknown";
                for (int i = 0; i < st.FrameCount; i++)
                {
                    Type t = st.GetFrame(i)?.GetMethod()?.DeclaringType;
                    string n = t?.FullName;
                    if (n == null || n.StartsWith("System.", StringComparison.Ordinal)
                        || n.StartsWith("SsmsIntelis.Vsix.Completion.CompletionSource", StringComparison.Ordinal)
                        || n.IndexOf("GuardedOperations", StringComparison.Ordinal) >= 0
                        || (n.StartsWith("Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion", StringComparison.Ordinal)
                            && n.IndexOf("CompletionCommandHandler", StringComparison.Ordinal) < 0)
                        || n.StartsWith("Microsoft.VisualStudio.Threading", StringComparison.Ordinal)
                        || n.StartsWith("Microsoft.VisualStudio.Utilities", StringComparison.Ordinal)
                        || n.StartsWith("Microsoft.VisualStudio.Text.Utilities", StringComparison.Ordinal))
                        continue;
                    int plus = n.IndexOf('+');
                    who = plus > 0 ? n.Substring(0, plus) : n;
                    break;
                }

                return who;
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSource.FindDismisser", ex);
                return "unknown";
            }
        }

        public Task<object> GetDescriptionAsync(IAsyncCompletionSession session, CompletionItem item, CancellationToken token)
        {
            try
            {
                return Task.FromResult<object>(item.Properties.TryGetProperty(typeof(PresentedItem), out PresentedItem p) && !string.IsNullOrEmpty(p.Suffix)
                    ? p.DisplayText + "  " + p.Suffix
                    : null);
            }
            catch (Exception ex)
            {
                Log.Error("CompletionSource.GetDescriptionAsync", ex);
                return Task.FromResult<object>(null);
            }
        }

        private static ITrackingSpan Track(ITextSnapshot snapshot, int start, int length)
        {
            if (start < 0 || length < 0 || start + length > snapshot.Length) return null;
            return snapshot.CreateTrackingSpan(start, length, SpanTrackingMode.EdgeInclusive);
        }

        /// <summary>One trigger character for the trace (never text).</summary>
        internal static string Show(char c) => c == ' ' ? "sp" : c == '\t' ? "tab" : char.IsControl(c) ? ((int)c).ToString(System.Globalization.CultureInfo.InvariantCulture) : c.ToString();

        private static bool TryMap(CompletionTrigger trigger, out TriggerKind kind)
        {
            switch (trigger.Reason)
            {
                case CompletionTriggerReason.Insertion: kind = TriggerKind.Typed; return true;
                case CompletionTriggerReason.Deletion:
                case CompletionTriggerReason.Backspace: kind = TriggerKind.Backspace; return true;
                case CompletionTriggerReason.Invoke:
                case CompletionTriggerReason.InvokeAndCommitIfUnique: kind = TriggerKind.Explicit; return true;
                default: kind = TriggerKind.Typed; return false;
            }
        }
    }
}
