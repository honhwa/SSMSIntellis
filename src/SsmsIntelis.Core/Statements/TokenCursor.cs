using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Statements
{
    /// <summary>
    /// Forward cursor over the non-comment tokens of a range. Shared by the context analyzer and the scope builder.
    /// Never throws on incomplete SQL; at the end of the range <see cref="Current"/> is an empty token.
    /// </summary>
    internal struct TokenCursor
    {
        private static readonly Token EndToken = default;

        private readonly TokenBuffer _tokens;
        private readonly ITextSource _text;
        private readonly int _limit;
        private int _index;

        /// <summary>Creates a cursor positioned at the first non-comment token at or after <paramref name="start"/>.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text of the tokens.</param>
        /// <param name="start">First token index.</param>
        /// <param name="limit">Exclusive end token index.</param>
        public TokenCursor(TokenBuffer tokens, ITextSource text, int start, int limit)
        {
            _tokens = tokens;
            _text = text;
            _limit = limit < tokens.Count ? limit : tokens.Count;
            _index = start < 0 ? 0 : start;
            SkipComments();
        }

        /// <summary>Index of the current token (the limit when at the end).</summary>
        public int Index => _index;

        /// <summary>True when no token is left.</summary>
        public bool AtEnd => _index >= _limit;

        /// <summary>Current token, or an empty token at the end.</summary>
        public ref readonly Token Current
        {
            get
            {
                if (_index >= _limit) return ref EndToken;
                return ref _tokens[_index];
            }
        }

        /// <summary>Moves to the next non-comment token.</summary>
        /// <returns>False when the cursor reached the end.</returns>
        public bool Next()
        {
            if (_index >= _limit) return false;
            _index++;
            SkipComments();
            return _index < _limit;
        }

        /// <summary>Token <paramref name="k"/> non-comment tokens ahead (0 is the current one).</summary>
        /// <param name="k">Distance.</param>
        /// <returns>The token, or an empty token past the end.</returns>
        public Token Peek(int k)
        {
            int i = _index;
            while (i < _limit)
            {
                if (!IsComment(i))
                {
                    if (k == 0) return _tokens[i];
                    k--;
                }

                i++;
            }

            return EndToken;
        }

        /// <summary>True when the current token is the keyword.</summary>
        /// <param name="keyword">Keyword.</param>
        public bool Is(Keyword keyword)
        {
            if (_index >= _limit) return false;
            ref readonly Token t = ref _tokens[_index];
            return t.Kind == TokenKind.Word && t.Keyword == keyword;
        }

        /// <summary>True when the current token has the kind.</summary>
        /// <param name="kind">Kind.</param>
        public bool Is(TokenKind kind) => _index < _limit && _tokens[_index].Kind == kind;

        /// <summary>True when the current token is an unquoted word equal to <paramref name="word"/> (ignoring case).</summary>
        /// <param name="word">Word to compare with.</param>
        public bool IsWord(string word)
        {
            if (_index >= _limit) return false;
            ref readonly Token t = ref _tokens[_index];
            return t.Kind == TokenKind.Word && TokenText.EqualsIgnoreCase(_text, t, word);
        }

        /// <summary>When on '(', moves past the matching ')' or to the limit. Skips any unknown construct (P-03).</summary>
        /// <returns>True when the matching ')' was found; false when not on '(' (no move) or unbalanced (cursor at the end).</returns>
        public bool SkipBalancedParens()
        {
            if (_index >= _limit || _tokens[_index].Kind != TokenKind.OpenParen) return false;
            int depth = 0;
            int i = _index;
            while (i < _limit)
            {
                TokenKind k = _tokens[i].Kind;
                if (k == TokenKind.OpenParen)
                {
                    depth++;
                }
                else if (k == TokenKind.CloseParen && --depth == 0)
                {
                    _index = i + 1;
                    SkipComments();
                    return true;
                }

                i++;
            }

            _index = _limit;
            return false;
        }

        /// <summary>Reads <c>part(.part)*</c> with up to four parts; empty parts for <c>..</c>. Stops before a trailing dot.</summary>
        /// <param name="name">The name, or null when the cursor is not on a Word or QuotedIdentifier.</param>
        /// <param name="lastTokenIndex">Index of the last token that belongs to the name, or -1.</param>
        /// <returns>True when a name was read; the cursor is then after it.</returns>
        public bool TryReadMultiPartName(out MultiPartName? name, out int lastTokenIndex)
        {
            name = null;
            lastTokenIndex = -1;
            if (!IsNamePart(_index)) return false;

            string[] buffer = new string[4];
            int count = 0;
            buffer[count++] = TokenText.GetIdentifierName(_text, _tokens[_index]);
            lastTokenIndex = _index;
            int j = NextNc(_index + 1);
            while (count < 4 && j < _limit && _tokens[j].Kind == TokenKind.Dot)
            {
                int k = NextNc(j + 1);
                if (IsNamePart(k))
                {
                    buffer[count++] = TokenText.GetIdentifierName(_text, _tokens[k]);
                    lastTokenIndex = k;
                    j = NextNc(k + 1);
                }
                else if (k < _limit && _tokens[k].Kind == TokenKind.Dot)
                {
                    buffer[count++] = string.Empty;
                    lastTokenIndex = j;
                    j = k;
                }
                else
                {
                    break;
                }
            }

            if (count < 4)
            {
                var trimmed = new string[count];
                for (int i = 0; i < count; i++) trimmed[i] = buffer[i];
                buffer = trimmed;
            }

            name = new MultiPartName(buffer);
            _index = j;
            return true;
        }

        /// <summary>Reads an optional AS and an alias (word that is not reserved or a clause keyword, quoted identifier or legacy string).</summary>
        /// <param name="alias">The alias, or null.</param>
        /// <returns>True when an alias was read; otherwise the cursor does not move (also an AS without alias stays unread).</returns>
        public bool TryReadAlias(out string? alias)
        {
            alias = null;
            int j = _index;
            if (j >= _limit) return false;
            if (_tokens[j].Kind == TokenKind.Word && _tokens[j].Keyword == Keyword.AS) j = NextNc(j + 1);
            if (j >= _limit) return false;

            ref readonly Token t = ref _tokens[j];
            switch (t.Kind)
            {
                case TokenKind.Word:
                    if ((t.Flags & TokenFlags.Reserved) != 0 || IsClauseKeyword(t.Keyword)) return false;
                    alias = TokenText.GetString(_text, t);
                    break;
                case TokenKind.QuotedIdentifier:
                    alias = TokenText.GetIdentifierName(_text, t);
                    break;
                case TokenKind.String:
                {
                    int start = t.Start + 1;
                    int end = t.End;
                    if ((t.Flags & TokenFlags.Unterminated) == 0 && end > start) end--;
                    alias = end > start ? TokenText.GetString(_text, new Token(start, end - start, TokenKind.Word, TokenFlags.None, Keyword.None)) : string.Empty;
                    break;
                }

                default:
                    return false;
            }

            _index = NextNc(j + 1);
            return true;
        }

        private static bool IsClauseKeyword(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.WHERE: case Keyword.JOIN: case Keyword.ON: case Keyword.GROUP: case Keyword.ORDER: case Keyword.INNER:
                case Keyword.LEFT: case Keyword.RIGHT: case Keyword.FULL: case Keyword.CROSS: case Keyword.OUTER: case Keyword.APPLY:
                case Keyword.PIVOT: case Keyword.UNPIVOT: case Keyword.WITH: case Keyword.OPTION: case Keyword.UNION:
                case Keyword.EXCEPT: case Keyword.INTERSECT: case Keyword.FOR: case Keyword.SET: case Keyword.OUTPUT:
                case Keyword.WHEN: case Keyword.THEN: case Keyword.USING:
                    return true;
                default:
                    return false;
            }
        }

        private bool IsNamePart(int i)
        {
            if (i >= _limit) return false;
            TokenKind k = _tokens[i].Kind;
            return k == TokenKind.Word || k == TokenKind.QuotedIdentifier;
        }

        private bool IsComment(int i)
        {
            TokenKind k = _tokens[i].Kind;
            return k == TokenKind.LineComment || k == TokenKind.BlockComment;
        }

        private int NextNc(int i)
        {
            while (i < _limit && IsComment(i)) i++;
            return i < _limit ? i : _limit;
        }

        private void SkipComments()
        {
            _index = NextNc(_index);
        }
    }
}
