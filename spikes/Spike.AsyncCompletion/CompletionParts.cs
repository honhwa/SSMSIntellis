using System;
using System.Collections.Immutable;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace Spike.AsyncCompletion
{
    /// <summary>
    /// Source provider. Registered for "any" (provisional, see SqlBufferPredicate); returns null for every non-SQL view,
    /// so the broker gets no source from us there. One stateless source instance is shared by all SQL views because the
    /// cached items carry a reference to their source.
    /// </summary>
    [Export(typeof(IAsyncCompletionSourceProvider))]
    [Name("SsmsIntelis.Spike.AsyncCompletion.Source")]
    [ContentType("any")]
    internal sealed class SpikeCompletionSourceProvider : IAsyncCompletionSourceProvider
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;

        public IAsyncCompletionSource GetOrCreate(ITextView textView)
        {
            try
            {
                if (!SqlBufferPredicate.IsSqlView(Adapters, textView, "source-provider")) return null;
                textView.Properties.GetOrCreateSingletonProperty(typeof(SpikeCompletionSourceProvider), () =>
                {
                    SpikeLog.Write("source-provider-hit",
                        "view=" + ViewRegistry.IdOf(textView) + "\tct=" + textView.TextBuffer.ContentType.TypeName +
                        "\troles=" + string.Join(",", textView.Roles));
                    return new object();
                });
                return SpikeCompletionSource.Instance;
            }
            catch (Exception ex)
            {
                Guard.Report("SourceProvider.GetOrCreate", ex);
                return null;
            }
        }
    }

    internal sealed class SpikeCompletionSource : IAsyncCompletionSource
    {
        public static readonly SpikeCompletionSource Instance = new SpikeCompletionSource();

        private SpikeCompletionSource() { }

        /// <summary>UI thread. Must be cheap: no allocation beyond the returned struct, one queued log line.</summary>
        public CompletionStartData InitializeCompletion(CompletionTrigger trigger, SnapshotPoint triggerLocation, CancellationToken token)
        {
            long sw = Stopwatch.GetTimestamp();
            try
            {
                bool participate;
                switch (trigger.Reason)
                {
                    case CompletionTriggerReason.Insertion:
                        participate = char.IsLetter(trigger.Character) || trigger.Character == '_';
                        break;
                    case CompletionTriggerReason.Invoke:
                    case CompletionTriggerReason.InvokeAndCommitIfUnique:
                        participate = true;
                        break;
                    default:
                        participate = false;
                        break;
                }

                if (!SpikeState.SourceActive) participate = false;

                SpikeLog.Write("init-completion",
                    "reason=" + trigger.Reason + "\tch=" + CharName(trigger.Character) + "\tparticipate=" + SpikeState.B(participate) +
                    "\tsourceActive=" + SpikeState.B(SpikeState.SourceActive) + "\tpos=" + triggerLocation.Position + "\tsw=" + sw);

                if (!participate) return CompletionStartData.DoesNotParticipateInCompletion;
                return new CompletionStartData(CompletionParticipation.ProvidesItems, WordSpan(triggerLocation));
            }
            catch (Exception ex)
            {
                Guard.Report("Source.InitializeCompletion", ex);
                return CompletionStartData.DoesNotParticipateInCompletion;
            }
        }

        /// <summary>Returns the one cached context (5,000 items). No per-call item allocation.</summary>
        public Task<CompletionContext> GetCompletionContextAsync(IAsyncCompletionSession session, CompletionTrigger trigger,
            SnapshotPoint triggerLocation, SnapshotSpan applicableToSpan, CancellationToken token)
        {
            try
            {
                long sw = Stopwatch.GetTimestamp();
                var probe = SessionProbe.Attach(session, "source-context");
                var ctx = StaticItems.GetContext(this);
                SpikeLog.Write("context",
                    "view=" + probe.ViewId + "\tsession=" + probe.SessionId + "\treason=" + trigger.Reason + "\titems=" + StaticItems.Count +
                    "\tspan=" + applicableToSpan.Span + "\tsw=" + sw + "\tsw2=" + Stopwatch.GetTimestamp());
                return Task.FromResult(ctx);
            }
            catch (Exception ex)
            {
                Guard.Report("Source.GetCompletionContextAsync", ex);
                return Task.FromResult(CompletionContext.Empty);
            }
        }

        public Task<object> GetDescriptionAsync(IAsyncCompletionSession session, CompletionItem item, CancellationToken token)
        {
            try
            {
                var info = StaticItems.Info(item);
                if (info == null) return Task.FromResult<object>(null);
                return Task.FromResult<object>(item.DisplayText + " (" + info.Kind + ")  commit: " + info.Keys +
                    ", typed chars: [" + new string(item.CommitCharacters.IsDefault ? new char[0] : item.CommitCharacters.ToArray()) + "]");
            }
            catch (Exception ex)
            {
                Guard.Report("Source.GetDescriptionAsync", ex);
                return Task.FromResult<object>(null);
            }
        }

        /// <summary>Identifier characters around the trigger location (letters, digits, underscore).</summary>
        private static SnapshotSpan WordSpan(SnapshotPoint p)
        {
            var line = p.GetContainingLine();
            int start = p.Position, end = p.Position;
            while (start > line.Start.Position && IsWord((p.Snapshot[start - 1]))) start--;
            while (end < line.End.Position && IsWord(p.Snapshot[end])) end++;
            return new SnapshotSpan(p.Snapshot, Span.FromBounds(start, end));
        }

        private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

        internal static string CharName(char c)
        {
            switch (c)
            {
                case '\0': return "<0>";
                case ' ': return "<sp>";
                case '\t': return "<tab>";
                case '\n': return "<enter>";
                case '\r': return "<cr>";
                default: return c.ToString();
            }
        }
    }

    [Export(typeof(IAsyncCompletionCommitManagerProvider))]
    [Name("SsmsIntelis.Spike.AsyncCompletion.CommitManager")]
    [ContentType("any")]
    internal sealed class SpikeCommitManagerProvider : IAsyncCompletionCommitManagerProvider
    {
        [Import] internal IVsEditorAdaptersFactoryService Adapters = null;

        public IAsyncCompletionCommitManager GetOrCreate(ITextView textView)
        {
            try
            {
                if (!SqlBufferPredicate.IsSqlView(Adapters, textView, "commit-provider")) return null;
                return SpikeCommitManager.Instance;
            }
            catch (Exception ex)
            {
                Guard.Report("CommitManagerProvider.GetOrCreate", ex);
                return null;
            }
        }
    }

    /// <summary>
    /// Per-item commit rules. Tab ('\t') and Enter ('\n') are commit gestures, not typed characters: the editor calls TryCommit
    /// with them. Typed characters go through PotentialCommitCharacters/ShouldCommitCompletion and are then checked against the
    /// selected item's CommitCharacters in TryCommit. '\0' (Ctrl+Space unique match, double click, API) always commits.
    /// </summary>
    internal sealed class SpikeCommitManager : IAsyncCompletionCommitManager
    {
        public static readonly SpikeCommitManager Instance = new SpikeCommitManager();

        private SpikeCommitManager() { }

        public System.Collections.Generic.IEnumerable<char> PotentialCommitCharacters => StaticItems.PotentialCommitChars;

        public bool ShouldCommitCompletion(IAsyncCompletionSession session, SnapshotPoint location, char typedChar, CancellationToken token)
        {
            // Per-item decision happens in TryCommit (CancelCommit keeps the session alive and types the char).
            return true;
        }

        public CommitResult TryCommit(IAsyncCompletionSession session, ITextBuffer buffer, CompletionItem item, char typedChar, CancellationToken token)
        {
            long sw = Stopwatch.GetTimestamp();
            try
            {
                var info = StaticItems.Info(item);
                var probe = SessionProbe.Attach(session, "commit");
                if (info == null)
                {
                    SpikeLog.Write("commit", "view=" + probe.ViewId + "\tsession=" + probe.SessionId + "\titem=" + item?.DisplayText +
                        "\tours=0\tkey=" + SpikeCompletionSource.CharName(typedChar) + "\tdecision=unhandled\tsw=" + sw);
                    return CommitResult.Unhandled;
                }

                bool allowed;
                if (typedChar == '\t') allowed = (info.Keys & CommitKeys.Tab) != 0;
                else if (typedChar == '\n') allowed = (info.Keys & CommitKeys.Enter) != 0;
                else if (typedChar == '\0') allowed = true;
                else allowed = !item.CommitCharacters.IsDefault && item.CommitCharacters.Contains(typedChar);

                string decision;
                CommitResult result;
                if (allowed)
                {
                    var span = session.ApplicableToSpan.GetSpan(buffer.CurrentSnapshot);
                    using (var edit = buffer.CreateEdit())
                    {
                        edit.Replace(span, item.InsertText);
                        edit.Apply();
                    }

                    decision = "committed";
                    result = CommitResult.Handled;
                }
                else if (SpikeState.DisallowedPassKey && (typedChar == '\t' || typedChar == '\n'))
                {
                    // No edit; session ends as a handled commit and the Tab/Enter handlers run (inserts tab/newline).
                    decision = "no-edit+raise-key";
                    result = new CommitResult(true, CommitBehavior.RaiseFurtherReturnKeyAndTabKeyCommandHandlers);
                }
                else
                {
                    decision = "cancel-commit";
                    result = new CommitResult(false, CommitBehavior.CancelCommit);
                }

                SpikeLog.Write("commit",
                    "view=" + probe.ViewId + "\tsession=" + probe.SessionId + "\titem=" + item.DisplayText + "\tours=1\tkeys=" + info.Keys +
                    "\tkey=" + SpikeCompletionSource.CharName(typedChar) + "\tallowed=" + SpikeState.B(allowed) + "\tdecision=" + decision +
                    "\tdisallowedMode=" + (SpikeState.DisallowedPassKey ? "pass" : "cancel") + "\tsw=" + sw);
                return result;
            }
            catch (Exception ex)
            {
                Guard.Report("CommitManager.TryCommit", ex);
                return CommitResult.Unhandled;
            }
        }
    }
}
