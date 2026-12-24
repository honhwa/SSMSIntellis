using System;
using System.Buffers;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Lexing
{
    /// <summary>Incremental T-SQL lexer (lexer.md).</summary>
    public static class Lexer
    {
        private const int MaxKeywordLength = 32;
        private const int InitialScratch = 256;

        /// <summary>Lexes the whole text into <paramref name="into"/>.</summary>
        /// <param name="text">Source text.</param>
        /// <param name="into">Destination buffer (cleared first).</param>
        public static void LexAll(ITextSource text, TokenBuffer into)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            TextWindow w = TextWindow.Acquire(text, 0);
            try
            {
                bool newline = true;
                while (Next(w, newline, out Token t))
                {
                    into.Add(t);
                    newline = false;
                }
            }
            finally
            {
                TextWindow.Release(w);
            }
        }

        /// <summary>Incrementally relexes after one edit.</summary>
        /// <param name="newText">Text after the edit.</param>
        /// <param name="tokens">Token buffer of the old text; updated in place.</param>
        /// <param name="change">The edit in old-text coordinates.</param>
        public static RelexResult Relex(ITextSource newText, TokenBuffer tokens, TextChange change)
        {
            if (newText == null) throw new ArgumentNullException(nameof(newText));
            if (tokens == null) throw new ArgumentNullException(nameof(tokens));

            int oldCount = tokens.Count;
            int start = change.Start;
            int oldEnd = start + change.OldLength;
            int newEnd = start + change.NewLength;
            int delta = change.Delta;
            int oldTextLength = newText.Length - delta;

            // Inconsistent change description: fall back to a full lex rather than corrupting the buffer.
            if (start < 0 || change.OldLength < 0 || change.NewLength < 0 || newEnd > newText.Length
                || oldEnd > oldTextLength || (oldCount > 0 && tokens[oldCount - 1].End > oldTextLength))
            {
                LexAll(newText, tokens);
                return new RelexResult(0, oldCount, tokens.Count);
            }

            // Step back two tokens beyond the last one starting before the edit: covers merges/splits
            // of adjacent tokens, including three-token numbers such as 1 e + 5.
            int idx = tokens.FindIndexAtOrBefore(start - 1);
            int k = idx - 2;
            if (k < 0) k = 0;

            int restart;
            bool newline;
            if (k == 0)
            {
                restart = 0;
                newline = true;
            }
            else
            {
                ref readonly Token tk = ref tokens[k];
                restart = tk.Start;
                newline = (tk.Flags & TokenFlags.PrecededByNewline) != 0;
            }

            // First old token that is part of the unchanged tail.
            int j = tokens.FindIndexAtOrBefore(oldEnd - 1) + 1;
            if (j < k) j = k;

            Token[] scratch = ArrayPool<Token>.Shared.Rent(InitialScratch);
            int n = 0;
            int resync = -1;
            TextWindow w = TextWindow.Acquire(newText, restart);
            try
            {
                while (Next(w, newline, out Token t))
                {
                    newline = false;
                    if (t.Start >= newEnd)
                    {
                        int target = t.Start - delta;
                        while (j < oldCount && tokens[j].Start < target) j++;
                        if (j < oldCount && tokens[j].Start == target && tokens[j].Shifted(delta).SameAs(t))
                        {
                            resync = j;
                            break;
                        }
                    }

                    if (n == scratch.Length)
                    {
                        Token[] bigger = ArrayPool<Token>.Shared.Rent(n * 2);
                        Array.Copy(scratch, bigger, n);
                        ArrayPool<Token>.Shared.Return(scratch);
                        scratch = bigger;
                    }

                    scratch[n++] = t;
                }

                int removeEnd = resync >= 0 ? resync : oldCount;
                tokens.Splice(k, removeEnd - k, new ReadOnlySpan<Token>(scratch, 0, n), delta);
                return new RelexResult(k, removeEnd - k, n);
            }
            finally
            {
                TextWindow.Release(w);
                ArrayPool<Token>.Shared.Return(scratch);
            }
        }

        // ---- scanning -------------------------------------------------------------------------

        private static bool IsIdentChar(char c)
        {
            if (c < 128)
            {
                return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '_' || c == '@' || c == '#' || c == '$';
            }

            return char.IsLetterOrDigit(c);
        }

        private static bool IsWordStart(char c)
        {
            if (c < 128) return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
            return char.IsLetter(c);
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static bool IsHex(char c) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

        private static bool IsBlank(char c) => c != '\n' && c != '\r' && (c == ' ' || c == '\t' || char.IsWhiteSpace(c));

        /// <summary>Scans the next token. Returns false at the end of the text.</summary>
        internal static bool Next(TextWindow w, bool newline, out Token token)
        {
            while (!w.AtEnd)
            {
                char ws = w.Peek();
                if (ws == '\n' || ws == '\r') newline = true;
                else if (ws != ' ' && ws != '\t' && !char.IsWhiteSpace(ws)) break;
                w.Advance(1);
            }

            if (w.AtEnd)
            {
                token = default;
                return false;
            }

            int start = w.Position;
            TokenFlags flags = newline ? TokenFlags.PrecededByNewline : TokenFlags.None;
            Keyword keyword = Keyword.None;
            TokenKind kind;
            char c = w.Peek();
            char c1 = w.Peek(1);

            switch (c)
            {
                case '-':
                    if (c1 == '-')
                    {
                        kind = TokenKind.LineComment;
                        SkipToLineEnd(w);
                    }
                    else
                    {
                        kind = TokenKind.Operator;
                        w.Advance(c1 == '=' ? 2 : 1);
                    }

                    break;
                case '/':
                    if (c1 == '*')
                    {
                        kind = TokenKind.BlockComment;
                        if (!ScanBlockComment(w)) flags |= TokenFlags.Unterminated;
                    }
                    else
                    {
                        kind = TokenKind.Operator;
                        w.Advance(c1 == '=' ? 2 : 1);
                    }

                    break;
                case '\'':
                    kind = TokenKind.String;
                    w.Advance(1);
                    if (!ScanQuoted(w, '\'')) flags |= TokenFlags.Unterminated;
                    break;
                case '[':
                    kind = TokenKind.QuotedIdentifier;
                    w.Advance(1);
                    if (!ScanQuoted(w, ']')) flags |= TokenFlags.Unterminated;
                    break;
                case '"':
                    kind = TokenKind.QuotedIdentifier;
                    flags |= TokenFlags.DoubleQuoted;
                    w.Advance(1);
                    if (!ScanQuoted(w, '"')) flags |= TokenFlags.Unterminated;
                    break;
                case '$':
                    if (c1 == '(')
                    {
                        kind = TokenKind.SqlCmdVariable;
                        w.Advance(2);
                        if (!ScanSqlCmdVariable(w)) flags |= TokenFlags.Unterminated;
                    }
                    else if (IsDigit(c1))
                    {
                        kind = TokenKind.Number;
                        w.Advance(1);
                        ScanNumber(w);
                    }
                    else
                    {
                        kind = TokenKind.Invalid;
                        w.Advance(1);
                    }

                    break;
                case ':':
                    if (newline && IsLetterAscii(c1))
                    {
                        kind = TokenKind.SqlCmdCommand;
                        SkipToLineEnd(w);
                    }
                    else if (c1 == ':')
                    {
                        kind = TokenKind.DoubleColon;
                        w.Advance(2);
                    }
                    else
                    {
                        kind = TokenKind.Invalid;
                        w.Advance(1);
                    }

                    break;
                case '@':
                    if (c1 == '@')
                    {
                        kind = TokenKind.SystemVariable;
                        w.Advance(2);
                    }
                    else
                    {
                        kind = TokenKind.Variable;
                        w.Advance(1);
                    }

                    SkipIdentChars(w);
                    break;
                case '#':
                    kind = TokenKind.Word;
                    if (c1 == '#')
                    {
                        flags |= TokenFlags.GlobalTempTable;
                        w.Advance(2);
                    }
                    else
                    {
                        flags |= TokenFlags.TempTable;
                        w.Advance(1);
                    }

                    SkipIdentChars(w);
                    break;
                case '.':
                    if (IsDigit(c1))
                    {
                        kind = TokenKind.Number;
                        w.Advance(1);
                        SkipDigits(w);
                        ScanExponent(w);
                    }
                    else
                    {
                        kind = TokenKind.Dot;
                        w.Advance(1);
                    }

                    break;
                case ',':
                    kind = TokenKind.Comma;
                    w.Advance(1);
                    break;
                case ';':
                    kind = TokenKind.Semicolon;
                    w.Advance(1);
                    break;
                case '(':
                    kind = TokenKind.OpenParen;
                    w.Advance(1);
                    break;
                case ')':
                    kind = TokenKind.CloseParen;
                    w.Advance(1);
                    break;
                case '=':
                    kind = TokenKind.Equals;
                    w.Advance(1);
                    break;
                case '*':
                    if (c1 == '=')
                    {
                        kind = TokenKind.Operator;
                        w.Advance(2);
                    }
                    else
                    {
                        kind = TokenKind.Star;
                        w.Advance(1);
                    }

                    break;
                case '<':
                    kind = TokenKind.Operator;
                    w.Advance(c1 == '>' || c1 == '=' ? 2 : 1);
                    break;
                case '>':
                    kind = TokenKind.Operator;
                    w.Advance(c1 == '=' ? 2 : 1);
                    break;
                case '!':
                    kind = TokenKind.Operator;
                    w.Advance(c1 == '=' || c1 == '<' || c1 == '>' ? 2 : 1);
                    break;
                case '+':
                case '%':
                case '&':
                case '^':
                    kind = TokenKind.Operator;
                    w.Advance(c1 == '=' ? 2 : 1);
                    break;
                case '|':
                    kind = TokenKind.Operator;
                    w.Advance(c1 == '=' || c1 == '|' ? 2 : 1);
                    break;
                case '~':
                    kind = TokenKind.Operator;
                    w.Advance(1);
                    break;
                default:
                    if (IsDigit(c))
                    {
                        if (c == '0' && (c1 == 'x' || c1 == 'X'))
                        {
                            kind = TokenKind.Binary;
                            w.Advance(2);
                            while (IsHex(w.Peek())) w.Advance(1);
                        }
                        else
                        {
                            kind = TokenKind.Number;
                            ScanNumber(w);
                        }
                    }
                    else if ((c == 'N' || c == 'n') && c1 == '\'')
                    {
                        kind = TokenKind.UnicodeString;
                        flags |= TokenFlags.NationalPrefix;
                        w.Advance(2);
                        if (!ScanQuoted(w, '\'')) flags |= TokenFlags.Unterminated;
                    }
                    else if (IsWordStart(c))
                    {
                        int goLength = (c == 'G' || c == 'g') && newline ? MatchGo(w) : 0;
                        if (goLength > 0)
                        {
                            kind = TokenKind.BatchSeparator;
                            w.Advance(goLength);
                        }
                        else
                        {
                            kind = TokenKind.Word;
                            keyword = ScanWord(w);
                            if (keyword != Keyword.None && KeywordTable.IsReserved(keyword)) flags |= TokenFlags.Reserved;
                        }
                    }
                    else
                    {
                        kind = TokenKind.Invalid;
                        w.Advance(1);
                    }

                    break;
            }

            token = new Token(start, w.Position - start, kind, flags, keyword);
            return true;
        }

        private static bool IsLetterAscii(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        private static void SkipToLineEnd(TextWindow w)
        {
            while (!w.AtEnd)
            {
                char c = w.Peek();
                if (c == '\n' || c == '\r') return;
                w.Advance(1);
            }
        }

        private static void SkipIdentChars(TextWindow w)
        {
            while (!w.AtEnd && IsIdentChar(w.Peek())) w.Advance(1);
        }

        private static void SkipDigits(TextWindow w)
        {
            while (IsDigit(w.Peek())) w.Advance(1);
        }

        /// <summary>Scans a word starting at the current position and looks it up in the keyword table.</summary>
        private static Keyword ScanWord(TextWindow w)
        {
            Span<char> buf = stackalloc char[MaxKeywordLength];
            int n = 0;
            while (!w.AtEnd)
            {
                char c = w.Peek();
                if (!IsIdentChar(c)) break;
                if (n < MaxKeywordLength) buf[n] = c;
                n++;
                w.Advance(1);
            }

            if (n <= MaxKeywordLength && KeywordTable.TryGet(buf.Slice(0, n), out Keyword kw)) return kw;
            return Keyword.None;
        }

        /// <summary>Scans digits, optional fraction and exponent (the first digit is at the current position or already consumed).</summary>
        private static void ScanNumber(TextWindow w)
        {
            SkipDigits(w);
            if (w.Peek() == '.' && IsDigit(w.Peek(1)))
            {
                w.Advance(1);
                SkipDigits(w);
            }

            ScanExponent(w);
        }

        private static void ScanExponent(TextWindow w)
        {
            char e = w.Peek();
            if (e != 'e' && e != 'E') return;
            int o = 1;
            char s = w.Peek(1);
            if (s == '+' || s == '-') o = 2;
            if (IsDigit(w.Peek(o)))
            {
                w.Advance(o);
                SkipDigits(w);
            }
        }

        /// <summary>Scans a nested block comment starting at the opening slash-star. Returns false when unterminated.</summary>
        private static bool ScanBlockComment(TextWindow w)
        {
            int depth = 1;
            w.Advance(2);
            while (!w.AtEnd)
            {
                char c = w.Peek();
                if (c == '/' && w.Peek(1) == '*')
                {
                    depth++;
                    w.Advance(2);
                }
                else if (c == '*' && w.Peek(1) == '/')
                {
                    depth--;
                    w.Advance(2);
                    if (depth == 0) return true;
                }
                else
                {
                    w.Advance(1);
                }
            }

            return false;
        }

        /// <summary>Scans up to and including the closing character; a doubled closer is an escape. Returns false when unterminated.</summary>
        private static bool ScanQuoted(TextWindow w, char closer)
        {
            while (!w.AtEnd)
            {
                char c = w.Peek();
                if (c == closer)
                {
                    if (w.Peek(1) == closer && !w.AtEndAt(1))
                    {
                        w.Advance(2);
                        continue;
                    }

                    w.Advance(1);
                    return true;
                }

                w.Advance(1);
            }

            return false;
        }

        /// <summary>Scans the remainder of a SQLCMD variable reference. Returns false when the closing parenthesis is missing.</summary>
        private static bool ScanSqlCmdVariable(TextWindow w)
        {
            while (!w.AtEnd)
            {
                char c = w.Peek();
                if (c == ')')
                {
                    w.Advance(1);
                    return true;
                }

                if (c == '\n' || c == '\r') return false;
                w.Advance(1);
            }

            return false;
        }

        /// <summary>Returns the length of a batch separator token (GO [n]) starting at the current position, or 0.</summary>
        private static int MatchGo(TextWindow w)
        {
            char o = w.Peek(1);
            if (o != 'O' && o != 'o') return 0;
            if (IsIdentChar(w.Peek(2))) return 0;

            int end = 2;
            int i = SkipBlanks(w, 2);
            int digits = i;
            while (IsDigit(w.Peek(i))) i++;
            if (i > digits) end = i;
            i = SkipBlanks(w, i);

            if (w.AtEndAt(i)) return end;
            char c = w.Peek(i);
            if (c == '\n' || c == '\r') return end;
            if (c == '-' && w.Peek(i + 1) == '-') return end;
            return 0;
        }

        private static int SkipBlanks(TextWindow w, int i)
        {
            while (i < TextWindow.Capacity - 2 && !w.AtEndAt(i) && IsBlank(w.Peek(i))) i++;
            return i;
        }
    }
}
