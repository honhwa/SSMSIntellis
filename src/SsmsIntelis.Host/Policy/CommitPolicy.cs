using System;
using SsmsIntelis.Host.Options;

namespace SsmsIntelis.Host.Policy
{
    /// <summary>Key pressed while a session is open.</summary>
    public enum CommitKey
    {
        /// <summary>Tab.</summary>
        Tab,
        /// <summary>Enter.</summary>
        Enter,
        /// <summary>Space.</summary>
        Space,
        /// <summary>Any other typed character.</summary>
        Other,
    }

    /// <summary>Outcome of a key while a session is open.</summary>
    public enum CommitDecision
    {
        /// <summary>Insert the selected item and close.</summary>
        Commit,
        /// <summary>Close the session and let the editor handle the key.</summary>
        DismissAndPassThrough,
        /// <summary>Insert the character and keep the session.</summary>
        InsertAndContinue,
    }

    /// <summary>Pure commit rules (SPIKE-006 a, b, 7h).</summary>
    public static class CommitPolicy
    {
        /// <summary>Decides what a key does.</summary>
        /// <param name="key">The key.</param>
        /// <param name="options">User options.</param>
        /// <param name="selectedInsertText">Insert text of the selected row, or null when nothing is selected.</param>
        /// <param name="typedText">Identifier text typed so far.</param>
        /// <param name="commitTabOnly">The selected row is Tab-only (snippets, star expansion): only Tab commits, whatever the commit-key
        /// option says; Enter and Space close the list and reach the editor (phase4 §6).</param>
        public static CommitDecision Decide(CommitKey key, IntelisOptions options, string? selectedInsertText, string? typedText,
            bool commitTabOnly = false)
        {
            // A number being typed is never replaced by a list item (F3: "= 1" + Enter must not insert LOG10).
            bool hasSelection = selectedInsertText != null && !TriggerPolicy.IsNumericWord(typedText);
            switch (key)
            {
                case CommitKey.Tab:
                    if (!hasSelection) return CommitDecision.DismissAndPassThrough;
                    if (options.CommitKeys == CommitKeys.Enter && !commitTabOnly) return CommitDecision.DismissAndPassThrough;
                    return CommitDecision.Commit;
                case CommitKey.Enter:
                    if (commitTabOnly && hasSelection) return CommitDecision.DismissAndPassThrough;
                    if (options.CommitKeys == CommitKeys.Tab || !hasSelection) return CommitDecision.DismissAndPassThrough;
                    if (string.Equals(typedText, selectedInsertText, StringComparison.OrdinalIgnoreCase)) return CommitDecision.DismissAndPassThrough;
                    return CommitDecision.Commit;
                case CommitKey.Space:
                    if (commitTabOnly && hasSelection) return CommitDecision.DismissAndPassThrough;
                    return options.CommitOnSpace && hasSelection ? CommitDecision.Commit : CommitDecision.InsertAndContinue;
                default:
                    return CommitDecision.InsertAndContinue;
            }
        }
    }
}
