using System.Collections.Generic;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>Parses column definition lists: <c>name type [constraints...], ...</c> (CREATE/ALTER TABLE, TABLE variables, OPENJSON WITH).</summary>
    internal static class ColumnDefParser
    {
        /// <summary>
        /// Reads entries until an unmatched ')' (not consumed) or the end of the range. Table constraints, indexes and
        /// PERIOD entries are skipped; <c>name AS expr</c> gives a column without type.
        /// </summary>
        /// <param name="c">Cursor on the first entry.</param>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text.</param>
        /// <param name="columns">Receives the columns.</param>
        public static void Parse(ref TokenCursor c, TokenBuffer tokens, ITextSource text, List<ColumnSymbol> columns)
        {
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind == TokenKind.CloseParen) return;
                if (t.Kind == TokenKind.Comma)
                {
                    c.Next();
                    continue;
                }

                if (t.Kind == TokenKind.Word && (IsTableConstraint(t.Keyword) || (t.Keyword == Keyword.None && c.IsWord("PERIOD") && c.Peek(1).Keyword == Keyword.FOR)))
                {
                    SkipToListSeparator(ref c);
                    continue;
                }

                if (t.Kind == TokenKind.Word || t.Kind == TokenKind.QuotedIdentifier)
                {
                    string name = TokenText.GetIdentifierName(text, t);
                    c.Next();
                    string? type = null;
                    if (c.Is(Keyword.AS)) c.Next();
                    else type = TypeNames.ReadType(ref c, tokens, text);
                    columns.Add(new ColumnSymbol(name, type));
                    SkipToListSeparator(ref c);
                    continue;
                }

                c.Next();
            }
        }

        /// <summary>Moves to the next ',' or unmatched ')' at depth 0 (not consumed), or to the end.</summary>
        /// <param name="c">Cursor.</param>
        public static void SkipToListSeparator(ref TokenCursor c)
        {
            int depth = 0;
            while (!c.AtEnd)
            {
                TokenKind k = c.Current.Kind;
                if (k == TokenKind.OpenParen)
                {
                    depth++;
                }
                else if (k == TokenKind.CloseParen)
                {
                    if (depth == 0) return;
                    depth--;
                }
                else if (k == TokenKind.Comma && depth == 0)
                {
                    return;
                }

                c.Next();
            }
        }

        private static bool IsTableConstraint(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.CONSTRAINT: case Keyword.PRIMARY: case Keyword.UNIQUE: case Keyword.INDEX: case Keyword.CHECK: case Keyword.FOREIGN:
                    return true;
                default:
                    return false;
            }
        }
    }
}
