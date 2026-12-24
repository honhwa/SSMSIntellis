using System;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Helpers to read token text.</summary>
    public static class TokenText
    {
        /// <summary>Raw token text. Allocates.</summary>
        /// <param name="text">Source text.</param>
        /// <param name="token">The token.</param>
        public static string GetString(ITextSource text, in Token token)
        {
            return Slice(text, token.Start, token.Length);
        }

        /// <summary>Identifier name: unquotes [x] / "x" and unescapes ]] and "". Allocates.</summary>
        /// <param name="text">Source text.</param>
        /// <param name="token">The token.</param>
        public static string GetIdentifierName(ITextSource text, in Token token)
        {
            if (!TryGetQuotedInner(text, token, out int start, out int end, out char closer))
            {
                return Slice(text, token.Start, token.Length);
            }

            bool hasEscape = false;
            for (int i = start; i + 1 < end; i++)
            {
                if (text[i] == closer && text[i + 1] == closer) { hasEscape = true; break; }
            }

            if (!hasEscape) return Slice(text, start, end - start);

            var sb = new System.Text.StringBuilder(end - start);
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                sb.Append(c);
                if (c == closer && i + 1 < end && text[i + 1] == closer) i++;
            }

            return sb.ToString();
        }

        /// <summary>
        /// Case-insensitive (ordinal) comparison of the token's name with <paramref name="value"/>.
        /// Quoted identifiers are compared by their unquoted, unescaped name. Does not allocate.
        /// </summary>
        /// <param name="text">Source text.</param>
        /// <param name="token">The token.</param>
        /// <param name="value">Value to compare with.</param>
        public static bool EqualsIgnoreCase(ITextSource text, in Token token, string value)
        {
            if (value == null) return false;
            if (!TryGetQuotedInner(text, token, out int start, out int end, out char closer))
            {
                if (token.Length != value.Length) return false;
                int s = token.Start;
                for (int i = 0; i < value.Length; i++)
                {
                    if (!CharFold.EqualsIgnoreCase(text[s + i], value[i])) return false;
                }

                return true;
            }

            int v = 0;
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                if (c == closer && i + 1 < end && text[i + 1] == closer) i++;
                if (v >= value.Length || !CharFold.EqualsIgnoreCase(c, value[v])) return false;
                v++;
            }

            return v == value.Length;
        }

        private static bool TryGetQuotedInner(ITextSource text, in Token token, out int start, out int end, out char closer)
        {
            start = 0;
            end = 0;
            closer = '\0';
            if (token.Kind != TokenKind.QuotedIdentifier || token.Length == 0) return false;
            char open = text[token.Start];
            if (open == '[') closer = ']';
            else if (open == '"') closer = '"';
            else return false;

            start = token.Start + 1;
            end = token.End;
            if ((token.Flags & TokenFlags.Unterminated) == 0 && end > start && text[end - 1] == closer) end--;
            return true;
        }

        private static string Slice(ITextSource text, int start, int length)
        {
            if (length <= 0) return string.Empty;
            if (text is StringTextSource s) return s.Text.Substring(start, length);
            var buffer = new char[length];
            text.CopyTo(start, buffer, 0, length);
            return new string(buffer);
        }
    }
}
