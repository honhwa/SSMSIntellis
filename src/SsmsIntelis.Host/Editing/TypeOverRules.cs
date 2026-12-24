using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Host.Editing
{
    /// <summary>
    /// Type-over of an auto-inserted ")" (SSMS-004 decision 2026-12-23). After a function commit "name(|)" the host tracks the ")".
    /// Typing ")" directly before it moves the caret past it instead of inserting a second one, as long as that ")" is still the
    /// one we inserted (tracked span of length 1, still ")") and the caret never left the parentheses. Pure; the host applies it.
    /// </summary>
    public static class TypeOverRules
    {
        /// <summary>Function kinds that get E3 parentheses.</summary>
        public static bool IsFunctionKind(CompletionItemKind kind) =>
            kind == CompletionItemKind.ScalarFunction || kind == CompletionItemKind.AggregateFunction || kind == CompletionItemKind.WindowFunction
            || kind == CompletionItemKind.RowsetFunction || kind == CompletionItemKind.TableFunction;

        /// <summary>
        /// Offset in <paramref name="plan"/>'s text of an auto-inserted ")" the host should track, or -1: only for function items whose
        /// plan text ends with "()" and puts the caret between them (functions with parameters or an unknown count).
        /// </summary>
        public static int AutoCloseOffset(CompletionItemKind kind, InsertPlan? plan)
        {
            if (plan == null || !IsFunctionKind(kind)) return -1;
            string t = plan.Text;
            int n = t.Length;
            if (n < 2 || t[n - 1] != ')' || t[n - 2] != '(' || plan.CaretOffset != n - 1) return -1;
            return n - 1;
        }

        /// <summary>The tracked ")" is still ours and the caret is inside the parentheses (innerStart ≤ caret ≤ closeStart).</summary>
        /// <param name="caret">Caret offset.</param>
        /// <param name="innerStart">Offset just after the "(" (tracked).</param>
        /// <param name="closeStart">Offset of the tracked ")".</param>
        /// <param name="closeLength">Current length of the tracked ")" span (1 while untouched).</param>
        /// <param name="closeChar">Current character at <paramref name="closeStart"/>.</param>
        public static bool KeepTracking(int caret, int innerStart, int closeStart, int closeLength, char closeChar) =>
            closeLength == 1 && closeChar == ')' && innerStart <= closeStart && caret >= innerStart && caret <= closeStart;

        /// <summary>True when typing <paramref name="typed"/> should step over the tracked ")" instead of inserting.</summary>
        public static bool TypeOver(char typed, int caret, int innerStart, int closeStart, int closeLength, char closeChar) =>
            typed == ')' && caret == closeStart && KeepTracking(caret, innerStart, closeStart, closeLength, closeChar);
    }
}
