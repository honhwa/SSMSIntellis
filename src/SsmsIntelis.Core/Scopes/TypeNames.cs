using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>Reads and normalizes data type names (scopes-symbols.md section 4, "Type-name format").</summary>
    internal static class TypeNames
    {
        private static readonly Lazy<HashSet<string>> BuiltinSet = new Lazy<HashSet<string>>(LoadBuiltin, true);

        private static HashSet<string> LoadBuiltin()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<BuiltinType> types = BuiltinCatalog.Default.DataTypes;
            for (int i = 0; i < types.Count; i++) set.Add(types[i].Name);
            return set;
        }

        /// <summary>True when the name is a built-in data type (OrdinalIgnoreCase).</summary>
        /// <param name="name">Type name.</param>
        public static bool IsBuiltin(string name) => BuiltinSet.Value.Contains(name);

        /// <summary>
        /// Reads a data type at the cursor: <c>name[.name]</c> with optional <c>(args)</c>. Built-in types are normalized
        /// (lower-case, no blanks in the arguments, <c>max</c>); other types are returned as written.
        /// </summary>
        /// <param name="c">Cursor on the first type token; moved past the type.</param>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text.</param>
        /// <returns>The type, or null when the cursor is not on a type name (the cursor does not move).</returns>
        public static string? ReadType(ref TokenCursor c, TokenBuffer tokens, ITextSource text)
        {
            if (c.AtEnd) return null;
            Token first = c.Current;
            if (first.Kind == TokenKind.Word)
            {
                if ((first.Flags & TokenFlags.Reserved) != 0) return null;
            }
            else if (first.Kind != TokenKind.QuotedIdentifier)
            {
                return null;
            }

            if (!c.TryReadMultiPartName(out MultiPartName? name, out int lastIdx) || name == null) return null;
            int endOffset = tokens[lastIdx].End;
            StringBuilder? args = null;
            if (c.Is(TokenKind.OpenParen))
            {
                args = new StringBuilder();
                int depth = 0;
                while (!c.AtEnd)
                {
                    Token t = c.Current;
                    if (t.Kind == TokenKind.OpenParen)
                    {
                        depth++;
                        if (depth > 1) args.Append('(');
                    }
                    else if (t.Kind == TokenKind.CloseParen)
                    {
                        depth--;
                        endOffset = t.End;
                        if (depth == 0)
                        {
                            c.Next();
                            break;
                        }

                        args.Append(')');
                    }
                    else
                    {
                        endOffset = t.End;
                        if (t.Kind == TokenKind.Word && t.Keyword == Keyword.MAX) args.Append("max");
                        else args.Append(TokenText.GetString(text, t));
                    }

                    c.Next();
                }
            }

            if (name.Count == 1 && IsBuiltin(name.Last))
            {
                string baseName = name.Last.ToLowerInvariant();
                return args == null ? baseName : baseName + "(" + args.ToString() + ")";
            }

            return Slice(text, first.Start, endOffset);
        }

        /// <summary>Copies a text range. Allocates.</summary>
        /// <param name="text">Text.</param>
        /// <param name="start">Start offset.</param>
        /// <param name="end">Exclusive end offset.</param>
        public static string Slice(ITextSource text, int start, int end)
        {
            int length = end - start;
            if (length <= 0) return string.Empty;
            if (text is StringTextSource s) return s.Text.Substring(start, length);
            var buffer = new char[length];
            text.CopyTo(start, buffer, 0, length);
            return new string(buffer);
        }
    }

    /// <summary>Small token helpers shared by the scope builder and the symbol builder.</summary>
    internal static class TokenUtil
    {
        /// <summary>True for line and block comments.</summary>
        public static bool IsComment(TokenBuffer tokens, int i)
        {
            TokenKind k = tokens[i].Kind;
            return k == TokenKind.LineComment || k == TokenKind.BlockComment;
        }

        /// <summary>First non-comment token at or after <paramref name="i"/>, or <paramref name="end"/>.</summary>
        public static int NextNc(TokenBuffer tokens, int i, int end)
        {
            while (i < end && IsComment(tokens, i)) i++;
            return i < end ? i : end;
        }

        /// <summary>Last non-comment token at or before <paramref name="i"/>, not below <paramref name="floor"/>.</summary>
        public static int PrevNc(TokenBuffer tokens, int i, int floor)
        {
            while (i > floor && IsComment(tokens, i)) i--;
            return i;
        }

        /// <summary>Index of the ')' matching the '(' at <paramref name="open"/> within <c>[open, end)</c>, or -1.</summary>
        public static int MatchParen(TokenBuffer tokens, int open, int end)
        {
            int depth = 0;
            for (int i = open; i < end; i++)
            {
                TokenKind k = tokens[i].Kind;
                if (k == TokenKind.OpenParen) depth++;
                else if (k == TokenKind.CloseParen && --depth == 0) return i;
            }

            return -1;
        }
    }
}
