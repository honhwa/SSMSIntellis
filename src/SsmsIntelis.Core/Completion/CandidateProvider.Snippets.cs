using System;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    internal sealed partial class CandidateProvider
    {
        /// <summary>Snippets to offer (CompletionOptions.Snippets); null or empty offers none.</summary>
        internal SnippetCatalog? SnippetSource { get; set; }

        /// <summary>Resolver for DATE, TIME, USER, MACHINE, DBNAME (CompletionOptions.SnippetVariable); null gives "".</summary>
        internal Func<string, string>? SnippetVariables { get; set; }

        /// <summary>
        /// Snippet candidates (phase4.md section 5). Only where keywords are allowed and a word is typed; weight is the
        /// keyword weight minus 1 (Weights.Of); an exact name match gets +1500. Raw insert = the name; the plan is attached to
        /// the surviving items by <see cref="AttachSnippetPlans"/>.
        /// </summary>
        private void AddSnippets()
        {
            SnippetCatalog? catalog = SnippetSource;
            if (catalog == null) return;
            if (_ctx.Kind == ContextKind.None || _ctx.Kind == ContextKind.Member) return;
            if ((_ctx.Allowed & CandidateKinds.Keywords) == 0 || _filter.Length == 0) return;
            System.Collections.Generic.IReadOnlyList<Snippet> items = catalog.Items;
            for (int i = 0; i < items.Count; i++)
            {
                Snippet s = items[i];
                int bonus = string.Equals(s.Name, _filter, StringComparison.OrdinalIgnoreCase) ? 1500 : 0;
                _rk.Add(s.Name, CompletionItemKind.Snippet, bonus, s.Description, null, (byte)(CandidateFlags.Raw | CandidateFlags.TabOnly));
            }
        }

        /// <summary>
        /// Replaces the Snippet items of the ranked result (top-K only) with items that carry an <see cref="InsertPlan"/>.
        /// The indentation is the leading whitespace of the caret's line. Returns the same array.
        /// </summary>
        internal CompletionItem[] AttachSnippetPlans(CompletionItem[] items)
        {
            SnippetCatalog? catalog = SnippetSource;
            if (catalog == null || items.Length == 0) return items;
            string? indent = null;
            for (int i = 0; i < items.Length; i++)
            {
                CompletionItem it = items[i];
                if (it.Kind != CompletionItemKind.Snippet || it.Plan != null) continue;
                if (!catalog.TryGet(it.DisplayText, out Snippet s)) continue;
                if (indent == null) indent = LineIndentAt(_ctx.ReplaceSpan.Start);
                InsertPlan plan = SnippetExpander.Build(s, indent, SnippetVariables);
                items[i] = new CompletionItem(it.DisplayText, plan.Text, CompletionItemKind.Snippet, it.Detail, it.Score, plan, true);
            }

            return items;
        }

        /// <summary>Leading spaces and tabs of the line that contains <paramref name="position"/>, up to the position.</summary>
        private string LineIndentAt(int position)
        {
            ITextSource text = _doc.Text;
            if (position > text.Length) position = text.Length;
            if (position < 0) position = 0;
            int start = position;
            while (start > 0)
            {
                char c = text[start - 1];
                if (c == '\n' || c == '\r') break;
                start--;
            }

            int end = start;
            while (end < position)
            {
                char c = text[end];
                if (c != ' ' && c != '\t') break;
                end++;
            }

            if (end == start) return string.Empty;
            var buf = new char[end - start];
            text.CopyTo(start, buf, 0, buf.Length);
            return new string(buf);
        }
    }
}
