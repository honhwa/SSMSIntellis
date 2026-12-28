using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.OLE.Interop;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Vsix.Infrastructure;

// VSTHRD010: the shell calls IOleCommandTarget on the UI thread only; no per-command thread assertion on the hot path.
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>
    /// Per-view command filter. Enabled: Ctrl+Space/Ctrl+J are swallowed and open our async session; TYPECHAR is
    /// forwarded first, then TriggerPolicy may dismiss (and re-trigger) our open session. Everything else is forwarded.
    /// Disabled: full passthrough (P-22). Works wherever it sits in the chain (SPIKE-002 a). No I/O, no logging per key.
    /// </summary>
    internal sealed class CommandFilter : IOleCommandTarget
    {
        private readonly ViewSession _view;

        public CommandFilter(ViewSession view) { _view = view; }

        public IOleCommandTarget Next { get; set; }

        public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
        {
            try
            {
                if (IntelisRuntime.Enabled && pguidCmdGroup == VSConstants.VSStd2K && cCmds == 1 && prgCmds != null && IsListCommand(prgCmds[0].cmdID))
                {
                    prgCmds[0].cmdf = (uint)(OLECMDF.OLECMDF_SUPPORTED | OLECMDF.OLECMDF_ENABLED);
                    return VSConstants.S_OK;
                }
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.QueryStatus", ex);
            }

            return Next.QueryStatus(ref pguidCmdGroup, cCmds, prgCmds, pCmdText);
        }

        // Freeze diagnosis (owner report 2026-12-28): time spent in our own code per command, excluding the rest of the chain
        // (editor, other extensions). Logged only when slow; no text, only the command id and milliseconds.
        private static readonly long SlowOursTicks = Stopwatch.Frequency / 20;   // 50 ms
        private static readonly long SlowTotalTicks = Stopwatch.Frequency;       // 1 s
        private long _nextTicks;

        public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            long start = Stopwatch.GetTimestamp();
            long nextBefore = _nextTicks;
            try
            {
                return ExecCore(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            }
            finally
            {
                long total = Stopwatch.GetTimestamp() - start;
                long next = _nextTicks - nextBefore;
                long ours = total - next;
                if (ours > SlowOursTicks || total > SlowTotalTicks)
                    Log.Info("ui-slow\top=command\tcmd=" + nCmdID + "\toursMs=" + Ms(ours) + "\tchainMs=" + Ms(next) + "\ttotalMs=" + Ms(total));
            }
        }

        private static long Ms(long ticks) => ticks * 1000 / Stopwatch.Frequency;

        private int NextExec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            long s = Stopwatch.GetTimestamp();
            try { return Next.Exec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut); }
            finally { _nextTicks += Stopwatch.GetTimestamp() - s; }
        }

        private int ExecCore(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
        {
            if (!IntelisRuntime.Enabled)
            {
                // P-22: full passthrough; a placeholder session left from before the toggle just ends.
                if (_view.Placeholders.IsActive) EndPlaceholders("disabled");
                return NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            }

            if (pguidCmdGroup != VSConstants.VSStd2K)
                return NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

            if (_view.Placeholders.IsActive && TryMapSessionKey(nCmdID, out SessionKey key) && HandlePlaceholderKey(key))
                return VSConstants.S_OK;

            if (IsListCommand(nCmdID))
            {
                try
                {
                    TriggerOurs(new CompletionTrigger(CompletionTriggerReason.Invoke, _view.View.TextSnapshot));
                    return VSConstants.S_OK;
                }
                catch (Exception ex)
                {
                    Log.Error("CommandFilter.ListCommand", ex);
                    return NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                }
            }

            if (nCmdID == (uint)VSConstants.VSStd2KCmdID.RETURN && IntelisRuntime.Options.UppercaseKeywords)
            {
                // Enter may commit an open list (caret stays on the line) or break the line (list open or not, e.g. "from" typed
                // with the keyword list showing): finish the keyword only when the caret really moved to the next line.
                int lineBefore = -1;
                try { lineBefore = _view.View.Caret.Position.BufferPosition.GetContainingLine().LineNumber; }
                catch (Exception ex) { Log.Error("CommandFilter.KeywordCase", ex); }

                int hrReturn = NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
                try
                {
                    if (lineBefore >= 0 && _view.View.Caret.Position.BufferPosition.GetContainingLine().LineNumber == lineBefore + 1)
                        UppercaseKeywordBeforeLineBreak();
                }
                catch (Exception ex) { Log.Error("CommandFilter.KeywordCase", ex); }

                return hrReturn;
            }

            if (nCmdID != (uint)VSConstants.VSStd2KCmdID.TYPECHAR)
                return NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);

            if (_view.TypeOver.HasEntries && pvaIn != IntPtr.Zero && TryTypeOver(pvaIn)) return VSConstants.S_OK;

            _view.MarkTypechar(Stopwatch.GetTimestamp());
            IAsyncCompletionSession before = null;
            try { before = IntelisRuntime.Broker?.GetSession(_view.View); } catch (Exception ex) { Log.Error("CommandFilter.GetSession", ex); }

            int hr = NextExec(ref pguidCmdGroup, nCmdID, nCmdexecopt, pvaIn, pvaOut);
            if (pvaIn == IntPtr.Zero) return hr;

            try
            {
                char ch = (char)(ushort)Marshal.GetObjectForNativeVariant(pvaIn);
                if (ch == ' ' || ch == '(' || ch == ';' || ch == ',' || ch == ')') UppercaseKeywordBeforeTypedChar(ch);
                if (before != null && !before.IsDismissed) AfterTypechar(before, ch);
                else EnsureStarted(ch);
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.AfterTypechar", ex);
            }

            return hr;
        }

        /// <summary>
        /// Placeholder session active (phase4 §6, D-029.3): Tab/Shift+Tab/Enter/Esc go to the session only when Host's rules say so
        /// (our list closed; Tab yields to a visible Copilot suggestion). Returns true when the key was consumed.
        /// </summary>
        private bool HandlePlaceholderKey(SessionKey key)
        {
            try
            {
                IAsyncCompletionSession open = IntelisRuntime.Broker?.GetSession(_view.View);
                bool listOpen = open != null && !open.IsDismissed;
                bool ghost = false;
                string owner = null;
                if (key == SessionKey.Tab && !listOpen) ghost = GhostText.IsVisible(_view.View, out owner);
                if (PlaceholderRules.TakesKey(key, IntelisRuntime.Enabled, _view.Placeholders.IsActive, listOpen, ghost))
                    return _view.Placeholders.OnKey(key);
                if (ghost) _view.Placeholders.NoteTabYield(owner);
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.PlaceholderKey", ex);
                EndPlaceholders("error");
            }

            return false;
        }

        /// <summary>
        /// Typed ")" directly before the ")" our function commit inserted (Host TypeOverRules): step over it instead of inserting.
        /// An open list is dismissed first (as a typed ")" would). Returns true when the key was consumed.
        /// </summary>
        private bool TryTypeOver(IntPtr pvaIn)
        {
            try
            {
                char ch = (char)(ushort)Marshal.GetObjectForNativeVariant(pvaIn);
                if (ch != ')') return false;
                if (!_view.View.Selection.IsEmpty) return false;
                var caret = _view.View.Caret.Position.BufferPosition;
                int? target = _view.TypeOver.TryTypeOver(ch, caret);
                if (!target.HasValue) return false;
                var open = IntelisRuntime.Broker?.GetSession(_view.View);
                if (open != null && !open.IsDismissed) open.Dismiss();
                _view.View.Caret.MoveTo(new Microsoft.VisualStudio.Text.SnapshotPoint(caret.Snapshot, target.Value));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.TypeOver", ex);
                return false;
            }
        }

        /// <summary>Typed a word-ending char (already in the buffer at caret-1): upper-case the reserved keyword before it.</summary>
        private void UppercaseKeywordBeforeTypedChar(char ch)
        {
            try
            {
                if (!IntelisRuntime.Options.UppercaseKeywords || !_view.View.Selection.IsEmpty) return;
                var caret = _view.View.Caret.Position.BufferPosition;
                int pos = caret.Position;
                if (pos < 2 || caret.Snapshot[pos - 1] != ch) return;
                UppercaseKeywordEndingAt(caret.Snapshot, pos - 1);
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.KeywordCase", ex);
            }
        }

        /// <summary>After Enter: the caret is on the new line; upper-case a keyword that ended the previous line.</summary>
        private void UppercaseKeywordBeforeLineBreak()
        {
            try
            {
                if (!_view.View.Selection.IsEmpty) return;
                var caret = _view.View.Caret.Position.BufferPosition;
                var line = caret.GetContainingLine();
                if (line.LineNumber == 0) return;
                var prev = caret.Snapshot.GetLineFromLineNumber(line.LineNumber - 1);
                UppercaseKeywordEndingAt(caret.Snapshot, prev.End.Position);
            }
            catch (Exception ex)
            {
                Log.Error("CommandFilter.KeywordCase", ex);
            }
        }

        /// <summary>
        /// Replaces the keyword ending at <paramref name="wordEnd"/> by its upper-case form (same length, caret stays). Its own undo
        /// unit, so Ctrl+Z gives the lower-case word back. Verifies the caret did not move.
        /// </summary>
        private void UppercaseKeywordEndingAt(Microsoft.VisualStudio.Text.ITextSnapshot snap, int wordEnd)
        {
            if (!SsmsIntelis.Core.Completion.KeywordCasing.TryGetUppercase(new SnapshotTextSource(snap), wordEnd, out int start, out string upper)) return;

            var buffer = snap.TextBuffer;
            int caretBefore = _view.View.Caret.Position.BufferPosition.Position;
            Microsoft.VisualStudio.Text.Operations.ITextUndoHistory history = null;
            try { Completion.CommitManager.UndoRegistry?.TryGetHistory(buffer, out history); } catch (Exception ex) { Log.Error("CommandFilter.KeywordCase.UndoHistory", ex); }
            Microsoft.VisualStudio.Text.Operations.ITextUndoTransaction tx = null;
            try { tx = history?.CreateTransaction("SSMSIntellis: uppercase keyword"); } catch (Exception ex) { Log.Error("CommandFilter.KeywordCase.UndoTransaction", ex); }
            try
            {
                using (var edit = buffer.CreateEdit())
                {
                    edit.Replace(start, upper.Length, upper);
                    edit.Apply();
                    if (edit.Canceled) { tx?.Cancel(); return; }
                }

                tx?.Complete();
            }
            finally
            {
                tx?.Dispose();
            }

            var now = _view.View.Caret.Position.BufferPosition;
            if (now.Position != caretBefore && caretBefore <= now.Snapshot.Length)
                _view.View.Caret.MoveTo(new Microsoft.VisualStudio.Text.SnapshotPoint(now.Snapshot, caretBefore));
        }

        private void EndPlaceholders(string reason)
        {
            try { _view.Placeholders.End(reason); }
            catch (Exception ex) { Log.Error("CommandFilter.EndPlaceholders", ex); }
        }

        private static bool TryMapSessionKey(uint id, out SessionKey key)
        {
            switch ((VSConstants.VSStd2KCmdID)id)
            {
                case VSConstants.VSStd2KCmdID.TAB: key = SessionKey.Tab; return true;
                case VSConstants.VSStd2KCmdID.BACKTAB: key = SessionKey.ShiftTab; return true;
                case VSConstants.VSStd2KCmdID.RETURN: key = SessionKey.Enter; return true;
                case VSConstants.VSStd2KCmdID.CANCEL: key = SessionKey.Escape; return true;
                default: key = SessionKey.Tab; return false;
            }
        }

        /// <summary>A session of ours was open before the key: execute the TriggerPolicy decision (the Vsix decides nothing itself).</summary>
        private void AfterTypechar(IAsyncCompletionSession before, char ch)
        {
            var decision = TriggerPolicy.Decide(TriggerKind.Typed, ch, sessionOpen: true, context: null, typedWord: TypedWord());
            switch (decision)
            {
                case TriggerDecision.Dismiss:
                    if (char.IsLetterOrDigit(ch)) Interlocked.Increment(ref IntelisRuntime.DigitDismissals);
                    before.Dismiss();
                    return;
                case TriggerDecision.Restart:
                    // The async session cannot re-analyze ('.', "FROM "): replace it; the fresh one starts only if its context allows.
                    before.Dismiss();
                    TriggerTyped(ch);
                    return;
            }
        }

        /// <summary>
        /// No session of ours was open before the key. If the char may start one and the editor chain left none (it was
        /// never triggered, or dismissed synchronously by the legacy language service), trigger it ourselves after the
        /// chain, as the '.' path always did (F1). The context decision stays in TriggerPolicy, off the UI thread.
        /// </summary>
        private void EnsureStarted(char ch)
        {
            if (!TriggerPolicy.MayStart(ch)) return;
            var broker = IntelisRuntime.Broker;
            if (broker == null) return;
            var existing = broker.GetSession(_view.View);
            if (existing != null && !existing.IsDismissed) return;
            if (TriggerPolicy.IsNumericWord(TypedWord())) return;
            Interlocked.Increment(ref IntelisRuntime.TypecharSelfStarts);
            TriggerTyped(ch);
        }

        /// <summary>UI thread: trigger our typed session (also used by the H1 first-session restart).</summary>
        internal void TriggerTyped(char ch) =>
            TriggerOurs(new CompletionTrigger(CompletionTriggerReason.Insertion, _view.View.TextSnapshot, ch));

        /// <summary>UI thread: open our session as Ctrl+Space would (D-028 restart after a referenced database loaded).</summary>
        internal void TriggerExplicit() =>
            TriggerOurs(new CompletionTrigger(CompletionTriggerReason.Invoke, _view.View.TextSnapshot));

        /// <summary>Identifier text from its start up to the caret (short; only the current word).</summary>
        private string TypedWord()
        {
            var caret = _view.View.Caret.Position.BufferPosition;
            var line = caret.GetContainingLine();
            int start = caret.Position;
            while (start > line.Start.Position && Completion.WordSpan.IsWordChar(caret.Snapshot[start - 1])) start--;
            return start == caret.Position ? string.Empty : caret.Snapshot.GetText(start, caret.Position - start);
        }

        private void TriggerOurs(CompletionTrigger trigger)
        {
            var broker = IntelisRuntime.Broker;
            if (broker == null) return;
            var caret = _view.View.Caret.Position.BufferPosition;
            _view.OwnTrigger = true;
            try
            {
                var session = broker.TriggerCompletion(_view.View, trigger, caret, CancellationToken.None);
                session?.OpenOrUpdate(trigger, caret, CancellationToken.None);
            }
            finally
            {
                _view.OwnTrigger = false;
            }
        }

        private static bool IsListCommand(uint id) =>
            id == (uint)VSConstants.VSStd2KCmdID.COMPLETEWORD || id == (uint)VSConstants.VSStd2KCmdID.SHOWMEMBERLIST;
    }
}
