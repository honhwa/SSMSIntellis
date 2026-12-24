using System.Collections.Generic;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>Type inference for select-list expressions (scopes-symbols.md section 4). Plain column references are not resolved here.</summary>
    internal static class TypeInference
    {
        private const int MaxNesting = 16;

        /// <summary>Infers the type of the expression <c>[first, last]</c>.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text.</param>
        /// <param name="first">First token of the expression.</param>
        /// <param name="last">Last token of the expression (inclusive).</param>
        /// <param name="variables">Variables for <c>@v</c> expressions; may be null.</param>
        /// <returns>Type in catalog format, or null when unknown.</returns>
        public static string? Infer(TokenBuffer tokens, ITextSource text, int first, int last, IReadOnlyList<VariableSymbol>? variables)
        {
            return Infer(tokens, text, first, last, variables, 0);
        }

        private static string? Infer(TokenBuffer tokens, ITextSource text, int first, int last, IReadOnlyList<VariableSymbol>? variables, int nesting)
        {
            if (first > last || nesting > MaxNesting || last >= tokens.Count) return null;
            var c = new TokenCursor(tokens, text, first, last + 1);
            if (c.AtEnd) return null;
            Token t = c.Current;
            if (t.Kind == TokenKind.Operator && t.Length == 1 && (text[t.Start] == '-' || text[t.Start] == '+'))
            {
                if (c.Peek(1).Kind == TokenKind.Number && c.Peek(2).Kind == TokenKind.None)
                {
                    c.Next();
                    t = c.Current;
                }
                else
                {
                    return null;
                }
            }

            bool single = c.Peek(1).Kind == TokenKind.None;
            switch (t.Kind)
            {
                case TokenKind.OpenParen:
                {
                    int close = TokenUtil.MatchParen(tokens, c.Index, last + 1);
                    return close == last ? Infer(tokens, text, c.Index + 1, close - 1, variables, nesting + 1) : null;
                }

                case TokenKind.Number:
                    return single ? NumberType(text, t) : null;
                case TokenKind.String:
                    return single ? StringType(text, t, t.Start + 1, "varchar", 8000) : null;
                case TokenKind.UnicodeString:
                    return single ? StringType(text, t, t.Start + 2, "nvarchar", 4000) : null;
                case TokenKind.Variable:
                    return single ? VariableType(text, t, variables) : null;
                case TokenKind.Word:
                    switch (t.Keyword)
                    {
                        case Keyword.CAST:
                        case Keyword.TRY_CAST:
                        case Keyword.CONVERT:
                        case Keyword.TRY_CONVERT:
                            return ConvertType(tokens, text, first, last, t.Keyword);
                        case Keyword.CASE:
                            return CaseType(tokens, text, first, last, variables, nesting);
                        default:
                            return null;
                    }

                default:
                    return null;
            }
        }

        private static string? VariableType(ITextSource text, in Token t, IReadOnlyList<VariableSymbol>? variables)
        {
            if (variables == null) return null;
            for (int i = variables.Count - 1; i >= 0; i--)
            {
                VariableSymbol v = variables[i];
                if (!v.IsTable && TokenText.EqualsIgnoreCase(text, t, v.Name)) return v.TypeName;
            }

            return null;
        }

        private static string? NumberType(ITextSource text, in Token t)
        {
            int dot = -1;
            for (int i = 0; i < t.Length; i++)
            {
                char ch = text[t.Start + i];
                if (ch == '.') dot = i;
                else if (ch < '0' || ch > '9') return null;
            }

            if (dot < 0)
            {
                int z = 0;
                while (z < t.Length - 1 && text[t.Start + z] == '0') z++;
                int digits = t.Length - z;
                if (digits < 10) return "int";
                if (digits == 10)
                {
                    long v = 0;
                    for (int i = z; i < t.Length; i++) v = (v * 10) + (text[t.Start + i] - '0');
                    return v > int.MaxValue ? "bigint" : "int";
                }

                if (digits <= 19) return "bigint";
                return "numeric(" + digits.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",0)";
            }

            int frac = t.Length - dot - 1;
            int zi = 0;
            while (zi < dot && text[t.Start + zi] == '0') zi++;
            int p = (dot - zi) + frac;
            if (p < 1) p = 1;
            if (p < frac) p = frac;
            return "numeric(" + p.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + frac.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        private static string StringType(ITextSource text, in Token t, int contentStart, string typeName, int maxLength)
        {
            int end = t.End;
            if ((t.Flags & TokenFlags.Unterminated) == 0 && end > contentStart) end--;
            int n = 0;
            for (int i = contentStart; i < end; i++)
            {
                if (text[i] == '\'' && i + 1 < end && text[i + 1] == '\'') i++;
                n++;
            }

            if (n < 1) n = 1;
            if (n > maxLength) return typeName + "(max)";
            return typeName + "(" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        private static string? ConvertType(TokenBuffer tokens, ITextSource text, int first, int last, Keyword keyword)
        {
            var c = new TokenCursor(tokens, text, first, last + 1);
            c.Next();
            if (!c.Is(TokenKind.OpenParen)) return null;
            int open = c.Index;
            int close = TokenUtil.MatchParen(tokens, open, last + 1);
            if (close >= 0 && close != last) return null;
            int limit = close >= 0 ? close : last + 1;
            int typeStart;
            if (keyword == Keyword.CAST || keyword == Keyword.TRY_CAST)
            {
                typeStart = -1;
                int depth = 0;
                for (int i = open + 1; i < limit; i++)
                {
                    TokenKind k = tokens[i].Kind;
                    if (k == TokenKind.OpenParen) depth++;
                    else if (k == TokenKind.CloseParen) depth--;
                    else if (depth == 0 && k == TokenKind.Word && tokens[i].Keyword == Keyword.AS)
                    {
                        typeStart = i + 1;
                        break;
                    }
                }

                if (typeStart < 0) return null;
            }
            else
            {
                typeStart = open + 1;
            }

            var tc = new TokenCursor(tokens, text, typeStart, limit);
            return TypeNames.ReadType(ref tc, tokens, text);
        }

        private static string? CaseType(TokenBuffer tokens, ITextSource text, int first, int last, IReadOnlyList<VariableSymbol>? variables, int nesting)
        {
            int caseDepth = 1;
            int paren = 0;
            int branchStart = -1;
            for (int i = first + 1; i <= last; i++)
            {
                if (TokenUtil.IsComment(tokens, i)) continue;
                ref readonly Token t = ref tokens[i];
                if (t.Kind == TokenKind.OpenParen)
                {
                    paren++;
                }
                else if (t.Kind == TokenKind.CloseParen)
                {
                    if (paren > 0) paren--;
                }
                else if (t.Kind == TokenKind.Word && paren == 0)
                {
                    Keyword kw = t.Keyword;
                    if (kw == Keyword.CASE)
                    {
                        caseDepth++;
                    }
                    else if (kw == Keyword.END)
                    {
                        if (caseDepth > 1)
                        {
                            caseDepth--;
                        }
                        else
                        {
                            return BranchType(tokens, text, branchStart, TokenUtil.PrevNc(tokens, i - 1, first), variables, nesting, out _);
                        }
                    }
                    else if (caseDepth == 1 && (kw == Keyword.WHEN || kw == Keyword.ELSE || kw == Keyword.THEN))
                    {
                        if (branchStart >= 0)
                        {
                            string? r = BranchType(tokens, text, branchStart, TokenUtil.PrevNc(tokens, i - 1, first), variables, nesting, out bool isNull);
                            if (!isNull) return r;
                            branchStart = -1;
                        }

                        if (kw != Keyword.WHEN) branchStart = TokenUtil.NextNc(tokens, i + 1, last + 1);
                    }
                }
            }

            return BranchType(tokens, text, branchStart, last, variables, nesting, out _);
        }

        private static string? BranchType(TokenBuffer tokens, ITextSource text, int start, int end, IReadOnlyList<VariableSymbol>? variables, int nesting, out bool isNullLiteral)
        {
            isNullLiteral = false;
            if (start < 0 || start > end) return null;
            if (start == end && tokens[start].Kind == TokenKind.Word && tokens[start].Keyword == Keyword.NULL)
            {
                isNullLiteral = true;
                return null;
            }

            return Infer(tokens, text, start, end, variables, nesting + 1);
        }
    }
}
