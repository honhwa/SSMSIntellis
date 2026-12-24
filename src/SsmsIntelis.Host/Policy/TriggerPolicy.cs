using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Options;

namespace SsmsIntelis.Host.Policy
{
    /// <summary>How the completion request originated.</summary>
    public enum TriggerKind
    {
        /// <summary>Ctrl+Space or Ctrl+J.</summary>
        Explicit,
        /// <summary>A character was typed.</summary>
        Typed,
        /// <summary>Backspace was pressed.</summary>
        Backspace,
    }

    /// <summary>What to do with the session.</summary>
    public enum TriggerDecision
    {
        /// <summary>Leave everything as is.</summary>
        None,
        /// <summary>Open a session.</summary>
        Start,
        /// <summary>Keep the session and refilter.</summary>
        Continue,
        /// <summary>Close the session.</summary>
        Dismiss,
        /// <summary>Close the open session and trigger a fresh one; the fresh one starts only if its context allows (e.g. '.', "FROM ").</summary>
        Restart,
    }

    /// <summary>Pure trigger rules (P-01, P-22, SSMS-002 F1-F3).</summary>
    public static class TriggerPolicy
    {
        /// <summary>Decides the action. <paramref name="context"/> is the engine's Analyze result at the caret (null when unknown).</summary>
        /// <param name="kind">Origin of the request.</param>
        /// <param name="ch">The typed character (ignored for Explicit/Backspace).</param>
        /// <param name="sessionOpen">Whether one of our sessions is open.</param>
        /// <param name="context">Analysis at the caret, or null when not computed yet.</param>
        /// <param name="enabled">Options.Enabled; false always yields None (P-22).</param>
        /// <param name="typedWord">Identifier text from its start to the caret (after the key), when known. A digit-led
        /// word is a number: it never starts or keeps a session (F3).</param>
        public static TriggerDecision Decide(TriggerKind kind, char ch, bool sessionOpen, CompletionContext? context, bool enabled = true, string? typedWord = null)
        {
            if (!enabled) return TriggerDecision.None;
            if (kind == TriggerKind.Explicit) return TriggerDecision.Start;
            if (kind == TriggerKind.Backspace) return sessionOpen ? TriggerDecision.Continue : TriggerDecision.None;

            if (IsNumericWord(typedWord) && (char.IsLetterOrDigit(ch) || ch == '_'))
                return sessionOpen ? TriggerDecision.Dismiss : TriggerDecision.None;

            if (IsIdentifierStart(ch))
            {
                if (sessionOpen) return TriggerDecision.Continue;
                return StartsOnWord(context);
            }
            if (ch == '.' || ch == '[')
            {
                // The open list belongs to the word before the '.'/'['; a member/bracket list needs a fresh analysis.
                if (sessionOpen) return TriggerDecision.Restart;
                return StartsOnWord(context);
            }
            if (char.IsDigit(ch)) return sessionOpen ? TriggerDecision.Continue : TriggerDecision.None;
            if (ch == ' ' || ch == ',' || ch == '(')
            {
                if (sessionOpen) return TriggerDecision.Restart;
                return context != null && StartsOnSeparator(context) ? TriggerDecision.Start : TriggerDecision.None;
            }
            // Typed '*' opens the one-item expansion list only where Analyze allows StarExpansion (select item, not COUNT(*)).
            // An open list (e.g. the column list after "SELECT ") belongs to the text before the '*': without a context, replace
            // it with a fresh session that starts only if its context allows StarExpansion (SSMS-004).
            if (ch == '*')
            {
                if (context == null) return sessionOpen ? TriggerDecision.Restart : TriggerDecision.Dismiss;
                if ((context.Allowed & CandidateKinds.StarExpansion) != 0) return TriggerDecision.Start;
            }
            return TriggerDecision.Dismiss;
        }

        /// <summary>
        /// After a committed item that had an insert plan and started no placeholder session: Start when the caret context is a
        /// name or type list (ObjectRef, ColumnRef, Member, ExecTarget, DataType, Database), else None (never Keyword-only).
        /// </summary>
        /// <param name="context">Analysis at the caret after the commit; null when unknown.</param>
        /// <param name="enabled">Options.Enabled; false always yields None (P-22).</param>
        public static TriggerDecision DecideAfterCommit(CompletionContext? context, bool enabled = true)
        {
            if (!enabled || context == null) return TriggerDecision.None;
            switch (context.Kind)
            {
                case ContextKind.ObjectRef:
                case ContextKind.ColumnRef:
                case ContextKind.Member:
                case ContextKind.ExecTarget:
                case ContextKind.DataType:
                case ContextKind.Database:
                    return TriggerDecision.Start;
                default:
                    return TriggerDecision.None;
            }
        }

        /// <summary>
        /// Item-aware overload (SSMS-004 decision 2026-12-23): a function whose plan puts the caret after ")" (known to take no
        /// parameters, e.g. GETDATE()) never opens a list; everything else follows <see cref="DecideAfterCommit(CompletionContext?, bool)"/>.
        /// </summary>
        /// <param name="context">Analysis at the caret after the commit; null when unknown.</param>
        /// <param name="kind">Kind of the committed item.</param>
        /// <param name="plan">Plan of the committed item (null: no plan → None).</param>
        /// <param name="enabled">Options.Enabled; false always yields None (P-22).</param>
        public static TriggerDecision DecideAfterCommit(CompletionContext? context, CompletionItemKind kind, InsertPlan? plan, bool enabled = true)
        {
            if (plan == null) return TriggerDecision.None;
            if (Editing.TypeOverRules.IsFunctionKind(kind) && plan.CaretOffset >= plan.Text.Length) return TriggerDecision.None;
            return DecideAfterCommit(context, enabled);
        }

        /// <summary>Convenience overload reading <c>Enabled</c> from the options.</summary>
        public static TriggerDecision Decide(IntelisOptions options, TriggerKind kind, char ch, bool sessionOpen, CompletionContext? context)
        {
            return Decide(kind, ch, sessionOpen, context, options.Enabled);
        }

        /// <summary>
        /// True when typing <paramref name="ch"/> with no session open can start one, depending on the context computed
        /// off the UI thread. Hosts use it to decide participation, and to start a session themselves after the key when
        /// the editor did not (F1). Digits never start.
        /// </summary>
        public static bool MayStart(char ch) => IsIdentifierStart(ch) || ch == '.' || ch == '[' || ch == ' ' || ch == ',' || ch == '(' || ch == '*';

        /// <summary>A word that starts with a digit is a number literal (F3).</summary>
        public static bool IsNumericWord(string? word) => !string.IsNullOrEmpty(word) && char.IsDigit(word![0]);

        /// <summary>
        /// Contexts that open on space, ',' and '(' (F2): object/column/member/type/database/EXEC target lists, JOIN ON,
        /// GROUP BY, INSERT column lists, and the SET statement's option/ON-OFF keywords. Other keyword positions
        /// (statement start, after "FROM t") and EXEC arguments stay closed until a letter or Ctrl+Space.
        /// </summary>
        public static bool StartsOnSeparator(CompletionContext context)
        {
            switch (context.Kind)
            {
                case ContextKind.ObjectRef:
                case ContextKind.ColumnRef:
                case ContextKind.Member:
                case ContextKind.ExecTarget:
                case ContextKind.DataType:
                case ContextKind.Database:
                case ContextKind.JoinOn:
                case ContextKind.GroupBy:
                case ContextKind.InsertColumns:
                    return true;
                case ContextKind.Keyword:
                    return context.Clause == ClauseKind.SetStatement;
                default:
                    return false;
            }
        }

        /// <summary>Restart window for a foreign dismissal that has no recognised dismisser (H1).</summary>
        public const double ForeignDismissWindowMs = 1000;

        /// <summary>
        /// H1: the first completion session in a fresh view is closed by the editor itself
        /// (ViewSpecificFormatMap / classification format change while the first popup is built). Restart it once per
        /// view when it had items, was not committed, the caret is still in the same word, and the dismisser is the
        /// editor's classification/format code, or (dismisser unknown) it lived under <see cref="ForeignDismissWindowMs"/>.
        /// A user dismissal (Escape, our own policy, commit, typing a separator) never restarts.
        /// </summary>
        /// <param name="dismisser">Type name of the first non-completion frame that dismissed the session ("unknown" when not found).</param>
        /// <param name="committed">An item was committed.</param>
        /// <param name="itemCount">Items the session was given.</param>
        /// <param name="ageMs">Milliseconds since the session got its items.</param>
        /// <param name="caretInSameWord">The caret is still inside (at the end of) the word the session was opened for.</param>
        /// <param name="alreadyRestarted">This view already used its one restart.</param>
        /// <param name="enabled">Options.Enabled; false never restarts (P-22).</param>
        public static bool RestartOnForeignDismiss(string? dismisser, bool committed, int itemCount, double ageMs,
            bool caretInSameWord, bool alreadyRestarted, bool enabled = true)
        {
            if (!enabled || alreadyRestarted || committed || itemCount <= 0 || !caretInSameWord) return false;
            if (IsFormatMapDismisser(dismisser)) return true;
            return (dismisser == null || dismisser == "unknown") && ageMs >= 0 && ageMs < ForeignDismissWindowMs;
        }

        /// <summary>The editor's classification/format-map code (not a user command).</summary>
        public static bool IsFormatMapDismisser(string? dismisser) =>
            dismisser != null && (dismisser.IndexOf("ViewSpecificFormatMap", StringComparison.Ordinal) >= 0
                                  || dismisser.IndexOf(".Text.Classification.", StringComparison.Ordinal) >= 0);

        private static TriggerDecision StartsOnWord(CompletionContext? context) =>
            context != null && context.Kind != ContextKind.None && !IsNumericWord(context.Filter) ? TriggerDecision.Start : TriggerDecision.None;

        private static bool IsIdentifierStart(char ch) => char.IsLetter(ch) || ch == '_' || ch == '@' || ch == '#';
    }
}
