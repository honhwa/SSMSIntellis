using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Scopes;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Core.Tests.Scopes
{
    /// <summary>Builds a document and the scope of the statement at the caret marker (no marker: first statement).</summary>
    internal sealed class ScopeFixture : IDisposable
    {
        public readonly string Text;
        public readonly int Caret;
        public readonly DocumentState Doc;
        public readonly int CaretToken;
        public readonly StatementInfo Statement;
        public readonly StatementScope Scope;

        public ScopeFixture(string marked, char marker = '|')
        {
            if (marked.IndexOf(marker) >= 0)
            {
                (Text, Caret) = CaretText.Parse(marked, marker);
            }
            else
            {
                Text = marked;
                Caret = 0;
            }

            Doc = new DocumentState(new StringTextSource(Text));
            CaretToken = Math.Max(0, Doc.Tokens.FindIndexAtOrBefore(Caret));
            Statement = Doc.Statements.Locate(CaretToken);
            Scope = StatementScope.Build(Doc.Tokens, Doc.Text, Statement);
        }

        public void Dispose() => Doc.Dispose();

        public static string Names(IReadOnlyList<ColumnSymbol> cols)
        {
            if (cols == null) return "<null>";
            var names = new string[cols.Count];
            for (int i = 0; i < cols.Count; i++) names[i] = cols[i].Name;
            return string.Join(",", names);
        }

        public static string Describe(SourceRef s)
        {
            string name = s.Name == null ? string.Empty : s.Name.ToString();
            return s.Kind + ":" + name + (s.Alias != null ? " " + s.Alias : string.Empty);
        }

        public static string Sources(QueryBlock b)
        {
            var parts = new string[b.Sources.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = Describe(b.Sources[i]);
            return string.Join("; ", parts);
        }
    }
}
