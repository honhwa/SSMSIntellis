using System.Collections.Generic;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>Query blocks, sources, CTEs and DML target of one statement (scopes-symbols.md).</summary>
    internal sealed class StatementScope
    {
        private readonly List<QueryBlock> _blocks;

        internal StatementScope(IReadOnlyList<CteDefinition> ctes, QueryBlock root, SourceRef? target, List<QueryBlock> blocks)
        {
            Ctes = ctes;
            Root = root;
            Target = target;
            _blocks = blocks;
        }

        /// <summary>Number of unexpected exceptions swallowed by <see cref="Build"/> (diagnostics; tests assert it stays 0).</summary>
        internal static int InternalErrors { get; set; }

        /// <summary>CTEs of the statement, in order.</summary>
        public IReadOnlyList<CteDefinition> Ctes { get; }

        /// <summary>Statement-level block (the first block of a query; the DML block for INSERT/UPDATE/DELETE/MERGE). Never null.</summary>
        public QueryBlock Root { get; }

        /// <summary>UPDATE/DELETE/INSERT/MERGE target, resolved to its FROM alias where applicable (P-05).</summary>
        public SourceRef? Target { get; }

        /// <summary>Innermost block whose token range contains <paramref name="tokenIndex"/>; <see cref="Root"/> when none does.</summary>
        /// <param name="tokenIndex">Token index.</param>
        public QueryBlock FindInnermost(int tokenIndex)
        {
            QueryBlock? best = null;
            int bestSpan = int.MaxValue;
            for (int i = 0; i < _blocks.Count; i++)
            {
                QueryBlock b = _blocks[i];
                if (tokenIndex < b.FirstToken || tokenIndex > b.LastToken) continue;
                int span = b.LastToken - b.FirstToken;
                if (span <= bestSpan)
                {
                    best = b;
                    bestSpan = span;
                }
            }

            return best ?? Root;
        }

        /// <summary>Builds the scope of a statement. Never throws; scans the whole statement including tokens after the caret.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text of the tokens.</param>
        /// <param name="statement">The statement.</param>
        public static StatementScope Build(TokenBuffer tokens, ITextSource text, StatementInfo statement)
        {
            var builder = new ScopeBuilder(tokens, text, statement);
            return builder.Build();
        }
    }
}
