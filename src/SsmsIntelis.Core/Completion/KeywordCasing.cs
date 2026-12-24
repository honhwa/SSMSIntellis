using System;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>
    /// Decides whether the word that has just been finished is a reserved T-SQL keyword typed in lower or mixed case,
    /// so the editor can upper-case it. Pure and cheap: the false path allocates nothing.
    /// </summary>
    public static class KeywordCasing
    {
        private const int MaxWordLength = 30;
        // Lexed only after the cheap keyword pre-check passes: from the document start (or a line start 64 KB back), so a
        // string or block comment that began on an earlier line is seen (dynamic SQL in N'...' must stay untouched).
        private const int MaxLookBack = 65536;

        /// <summary>Tests the word that ends exactly at <paramref name="wordEnd"/>.</summary>
        /// <param name="text">The text, with the just-typed character already in it at <paramref name="wordEnd"/>.</param>
        /// <param name="wordEnd">Offset just after the last character of the word.</param>
        /// <param name="start">Start offset of the word when the result is true.</param>
        /// <param name="upper">Upper-case replacement (same length) when the result is true.</param>
        /// <returns>True when the word is a reserved keyword that is not already upper case.</returns>
        public static bool TryGetUppercase(ITextSource text, int wordEnd, out int start, out string upper)
        {
            start = 0;
            upper = string.Empty;
            if (text == null || wordEnd <= 0 || wordEnd > text.Length) return false;
            if (wordEnd < text.Length && IsIdentChar(text[wordEnd])) return false;

            // Cheap pre-check on the word alone: find its start, length, and whether it has a lower-case letter.
            int ws = wordEnd;
            bool hasLower = false;
            while (ws > 0 && IsIdentChar(text[ws - 1]))
            {
                ws--;
                if (wordEnd - ws > MaxWordLength) return false;
            }

            int len = wordEnd - ws;
            if (len < 2) return false;

            Span<char> buf = stackalloc char[MaxWordLength];
            for (int i = 0; i < len; i++)
            {
                char c = text[ws + i];
                if (c >= 'a' && c <= 'z') hasLower = true;
                buf[i] = c;
            }

            if (!hasLower) return false;
            if (!KeywordTable.TryGet(buf.Slice(0, len), out Keyword kw) || !KeywordTable.IsReserved(kw)) return false;

            // Confirm with the lexer (strings, comments, quoted names, dotted names), starting at a line start.
            int from = Math.Max(0, ws - MaxLookBack);
            if (from > 0)
            {
                while (from < ws && text[from - 1] != '\n') from++;
            }

            bool ok = false;
            TokenKind prev = TokenKind.Invalid;
            TextWindow w = TextWindow.Acquire(text, from);
            try
            {
                bool newline = from == 0 || text[from - 1] == '\n' || text[from - 1] == '\r';
                while (Lexer.Next(w, newline, out Token t))
                {
                    newline = false;
                    if (t.Start >= wordEnd) break;
                    if (t.Start == ws && t.End == wordEnd)
                    {
                        ok = t.Kind == TokenKind.Word && (t.Flags & TokenFlags.Reserved) != 0 && prev != TokenKind.Dot;
                        break;
                    }

                    if (t.Kind != TokenKind.LineComment && t.Kind != TokenKind.BlockComment) prev = t.Kind;
                }
            }
            finally
            {
                TextWindow.Release(w);
            }

            if (!ok) return false;
            start = ws;
            upper = new string(buf.Slice(0, len).ToArray()).ToUpperInvariant();
            return true;
        }

        private static bool IsIdentChar(char c)
        {
            if (c < 128)
            {
                return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '_' || c == '@' || c == '#' || c == '$';
            }

            return char.IsLetterOrDigit(c);
        }
    }
}
