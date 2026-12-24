using System;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Statements
{
    /// <summary>Receives statements from <see cref="StatementIndex.ForEachStatement"/>.</summary>
    /// <param name="statement">The statement.</param>
    public delegate void StatementVisitor(in StatementInfo statement);

    /// <summary>
    /// Lazily built, incrementally invalidated list of statements over a <see cref="TokenBuffer"/>.
    /// Statements never cross GO batches. Parsing is tolerant: unknown constructs stay inside the current
    /// statement, incomplete SQL never throws (P-03). Not thread-safe (E6).
    /// </summary>
    public sealed class StatementIndex
    {
        private const int OpenEnd = int.MaxValue;
        private const int ParenStack = 64;

        private readonly TokenBuffer _tokens;
        private readonly int[] _parenCase = new int[ParenStack];

        private int[] _first = new int[64];
        private int[] _last = new int[64];
        private int[] _reach = new int[64];
        private int[] _batch = new int[64];
        private byte[] _kind = new byte[64];
        private int _count;

        private int[] _batchFirst = new int[8];
        private int[] _batchEnd = new int[8];
        private int _batchCount;

        private int _nextStart;
        private bool _complete;

        private struct ScanState
        {
            public StatementKind Eff;
            public bool InsertPending;
            public bool AlterTable;
            public int Ordinal;
            public int Prev;
        }

        /// <summary>Creates an index; nothing is scanned until a query is made.</summary>
        /// <param name="tokens">Token buffer (kept by reference).</param>
        /// <param name="text">Text matching the tokens.</param>
        public StatementIndex(TokenBuffer tokens, ITextSource text)
        {
            _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Truncate(0);
        }

        /// <summary>Text the index describes.</summary>
        public ITextSource Text { get; private set; }

        /// <summary>Number of statements scanned so far.</summary>
        internal int ScannedCount => _count;

        /// <summary>Scans the whole buffer.</summary>
        internal void ScanAll()
        {
            while (!_complete) ScanOne();
        }

        /// <summary>Statement containing the token, or the one that ends right before it.</summary>
        /// <param name="tokenIndex">Token index.</param>
        /// <returns>The statement, or an empty statement when none precedes the token.</returns>
        public StatementInfo Locate(int tokenIndex)
        {
            if (tokenIndex < 0) tokenIndex = 0;
            EnsureScanned(tokenIndex);
            int lo = 0;
            int hi = _count - 1;
            int found = -1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (_first[mid] <= tokenIndex)
                {
                    found = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            if (found >= 0) return At(found);
            return new StatementInfo(tokenIndex, tokenIndex - 1, StatementKind.Empty, BatchOf(tokenIndex));
        }

        /// <summary>Statement the caret belongs to (statement-locator.md section 4).</summary>
        /// <param name="caret">Caret offset.</param>
        /// <returns>The statement; an empty statement when the caret starts a new one.</returns>
        public StatementInfo LocateForCaret(int caret)
        {
            int i = _tokens.FindIndexAtOrBefore(caret);
            if (i < 0) return new StatementInfo(0, -1, StatementKind.Empty, 0);

            ref readonly Token t = ref _tokens[i];
            if (t.Kind == TokenKind.BatchSeparator)
            {
                if (caret <= t.Start) return Locate(i);
                EnsureScanned(i);
                return new StatementInfo(i + 1, i, StatementKind.Empty, BatchOf(i + 1));
            }

            int pi = i;
            while (pi >= 0 && IsComment(pi)) pi--;
            if (pi >= 0 && _tokens[pi].Kind == TokenKind.Semicolon)
            {
                bool past = pi == i
                    ? caret >= t.End
                    : caret > t.End || (t.Kind == TokenKind.BlockComment && caret == t.End);
                if (past)
                {
                    EnsureScanned(pi);
                    return new StatementInfo(i + 1, i, StatementKind.Empty, BatchOf(pi));
                }
            }

            return Locate(i);
        }

        /// <summary>Token range of the batch containing the token (the preceding batch for a GO token).</summary>
        /// <param name="tokenIndex">Token index.</param>
        /// <returns>First and last token of the batch, GO excluded; last is less than first for an empty batch.</returns>
        public (int FirstToken, int LastToken) GetBatch(int tokenIndex)
        {
            if (tokenIndex < 0) tokenIndex = 0;
            EnsureScanned(tokenIndex);
            int b = BatchOf(tokenIndex);
            while (!_complete && _batchEnd[b] == OpenEnd) ScanOne();
            int end = _batchEnd[b];
            if (end == OpenEnd) end = _tokens.Count - 1;
            return (_batchFirst[b], end);
        }

        /// <summary>Visits every statement that overlaps the token range.</summary>
        /// <param name="fromToken">First token of the range.</param>
        /// <param name="toToken">Last token of the range, inclusive.</param>
        /// <param name="visitor">Callback.</param>
        public void ForEachStatement(int fromToken, int toToken, StatementVisitor visitor)
        {
            if (visitor == null) throw new ArgumentNullException(nameof(visitor));
            if (fromToken < 0) fromToken = 0;
            EnsureScanned(toToken);
            int lo = 0;
            int hi = _count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (_last[mid] >= fromToken) hi = mid;
                else lo = mid + 1;
            }

            for (int i = lo; i < _count && _first[i] <= toToken; i++)
            {
                StatementInfo info = At(i);
                visitor(in info);
            }
        }

        /// <summary>Drops every statement whose decision depended on a token at or after the first changed index.</summary>
        /// <param name="change">Result of the relex that updated the token buffer.</param>
        public void Invalidate(RelexResult change)
        {
            int fc = change.FirstChangedIndex;
            int keep = 0;
            while (keep < _count && _reach[keep] < fc) keep++;
            Truncate(keep);
        }

        /// <summary>Invalidates after a relex and records the new text.</summary>
        /// <param name="change">Result of the relex.</param>
        /// <param name="newText">Text after the edit.</param>
        public void Invalidate(RelexResult change, ITextSource newText)
        {
            Text = newText ?? throw new ArgumentNullException(nameof(newText));
            Invalidate(change);
        }

        /// <summary>Forgets everything (after a full relex).</summary>
        /// <param name="newText">New text.</param>
        public void Reset(ITextSource newText)
        {
            Text = newText ?? throw new ArgumentNullException(nameof(newText));
            Truncate(0);
        }

        private StatementInfo At(int i) => new StatementInfo(_first[i], _last[i], (StatementKind)_kind[i], _batch[i]);

        private void Truncate(int keep)
        {
            _count = keep;
            _complete = false;
            if (keep > 0)
            {
                _nextStart = _last[keep - 1] + 1;
                int b = _batch[keep - 1];
                _batchCount = b + 1;
                _batchEnd[b] = OpenEnd;
            }
            else
            {
                _nextStart = 0;
                _batchCount = 1;
                _batchFirst[0] = 0;
                _batchEnd[0] = OpenEnd;
            }
        }

        private void EnsureScanned(int tokenIndex)
        {
            while (!_complete && _nextStart <= tokenIndex) ScanOne();
        }

        private int BatchOf(int tokenIndex)
        {
            int lo = 0;
            int hi = _batchCount - 1;
            int found = 0;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (_batchFirst[mid] <= tokenIndex)
                {
                    found = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return found;
        }

        private bool IsComment(int j)
        {
            TokenKind k = _tokens[j].Kind;
            return k == TokenKind.LineComment || k == TokenKind.BlockComment;
        }

        private int Nc(int j, int n, ref int reach)
        {
            while (j < n && IsComment(j)) j++;
            if (j > reach) reach = j;
            return j;
        }

        private Keyword Kw(int j, int n)
        {
            if (j >= n) return Keyword.None;
            ref readonly Token t = ref _tokens[j];
            return t.Kind == TokenKind.Word ? t.Keyword : Keyword.None;
        }

        private void AddStatement(int first, int last, StatementKind kind, int reach)
        {
            if (_count == _first.Length)
            {
                int cap = _count * 2;
                Array.Resize(ref _first, cap);
                Array.Resize(ref _last, cap);
                Array.Resize(ref _reach, cap);
                Array.Resize(ref _batch, cap);
                Array.Resize(ref _kind, cap);
            }

            _first[_count] = first;
            _last[_count] = last;
            _reach[_count] = reach;
            _batch[_count] = _batchCount - 1;
            _kind[_count] = (byte)kind;
            _count++;
        }

        private void OpenBatch(int first)
        {
            if (_batchCount == _batchFirst.Length)
            {
                Array.Resize(ref _batchFirst, _batchCount * 2);
                Array.Resize(ref _batchEnd, _batchCount * 2);
            }

            _batchFirst[_batchCount] = first;
            _batchEnd[_batchCount] = OpenEnd;
            _batchCount++;
        }

        private void ScanOne()
        {
            int n = _tokens.Count;
            int s = _nextStart;
            int p = s;
            while (p < n && IsComment(p)) p++;

            if (p >= n)
            {
                if (s < n) AddStatement(s, n - 1, StatementKind.Empty, n);
                _batchEnd[_batchCount - 1] = n - 1;
                _nextStart = n;
                _complete = true;
                return;
            }

            if (_tokens[p].Kind == TokenKind.BatchSeparator)
            {
                if (s < p) AddStatement(s, p - 1, StatementKind.Empty, p);
                _batchEnd[_batchCount - 1] = p - 1;
                OpenBatch(p + 1);
                _nextStart = p + 1;
                return;
            }

            ScanStatement(s, p, n);
        }

        private void ScanStatement(int s, int p, int n)
        {
            int reach = p;
            StatementKind kind = StatementKind.Unknown;
            var st = new ScanState { Prev = p, Ordinal = 1 };
            int end = p;
            int depth = 0;
            bool fixedForm = false;
            bool allowSemi = false;
            bool header = false;

            ref readonly Token t0 = ref _tokens[p];
            switch (t0.Kind)
            {
                case TokenKind.Semicolon:
                    kind = StatementKind.Empty;
                    fixedForm = true;
                    break;
                case TokenKind.SqlCmdCommand:
                    fixedForm = true;
                    break;
                case TokenKind.OpenParen:
                    depth = 1;
                    _parenCase[0] = 0;
                    if (Kw(Nc(p + 1, n, ref reach), n) == Keyword.SELECT) kind = StatementKind.Select;
                    break;
                case TokenKind.Word:
                    switch (t0.Keyword)
                    {
                        case Keyword.BEGIN:
                        {
                            int q = Nc(p + 1, n, ref reach);
                            Keyword qk = Kw(q, n);
                            if (qk == Keyword.TRY) { kind = StatementKind.BeginTry; end = q; fixedForm = true; allowSemi = true; }
                            else if (qk == Keyword.CATCH) { kind = StatementKind.BeginCatch; end = q; fixedForm = true; allowSemi = true; }
                            else if (qk == Keyword.TRAN || qk == Keyword.TRANSACTION || qk == Keyword.DISTRIBUTED) kind = StatementKind.BeginTran;
                            else { kind = StatementKind.Begin; fixedForm = true; allowSemi = true; }
                            break;
                        }

                        case Keyword.END:
                        {
                            int q = Nc(p + 1, n, ref reach);
                            Keyword qk = Kw(q, n);
                            if (qk == Keyword.TRY) { kind = StatementKind.EndTry; end = q; }
                            else if (qk == Keyword.CATCH) { kind = StatementKind.EndCatch; end = q; }
                            else kind = StatementKind.End;
                            fixedForm = true;
                            allowSemi = true;
                            break;
                        }

                        case Keyword.ELSE:
                            kind = StatementKind.Else;
                            fixedForm = true;
                            allowSemi = true;
                            break;
                        case Keyword.SAVE:
                        {
                            Keyword qk = Kw(Nc(p + 1, n, ref reach), n);
                            kind = qk == Keyword.TRAN || qk == Keyword.TRANSACTION ? StatementKind.Save : StatementKind.Unknown;
                            break;
                        }

                        case Keyword.CREATE:
                        case Keyword.ALTER:
                        {
                            kind = t0.Keyword == Keyword.CREATE ? StatementKind.Create : StatementKind.Alter;
                            int k = Nc(p + 1, n, ref reach);
                            Keyword kk = Kw(k, n);
                            if (kk == Keyword.TABLE) st.AlterTable = true;
                            if (kk == Keyword.OR)
                            {
                                k = Nc(k + 1, n, ref reach);
                                if (Kw(k, n) == Keyword.ALTER) k = Nc(k + 1, n, ref reach);
                                kk = Kw(k, n);
                            }

                            if (kk == Keyword.PROC || kk == Keyword.PROCEDURE || kk == Keyword.FUNCTION
                                || kk == Keyword.TRIGGER || kk == Keyword.VIEW)
                            {
                                header = true;
                                kind = StatementKind.ModuleHeader;
                            }

                            break;
                        }

                        case Keyword.USE:
                        {
                            // USE takes exactly one name; whatever follows it starts a new statement (USE db <newline> ssf).
                            kind = StatementKind.Use;
                            int q = Nc(p + 1, n, ref reach);
                            if (q < n)
                            {
                                ref readonly Token qt = ref _tokens[q];
                                if (qt.Kind == TokenKind.QuotedIdentifier
                                    || (qt.Kind == TokenKind.Word && (qt.Flags & TokenFlags.Reserved) == 0))
                                {
                                    end = q;
                                    fixedForm = true;
                                    allowSemi = true;
                                }
                            }

                            break;
                        }

                        default:
                            kind = KindOfStart(t0.Keyword);
                            break;
                    }

                    break;
            }

            if (fixedForm)
            {
                if (allowSemi)
                {
                    int q = Nc(end + 1, n, ref reach);
                    if (q < n && _tokens[q].Kind == TokenKind.Semicolon) end = q;
                }
            }
            else
            {
                st.Eff = kind;
                st.InsertPending = kind == StatementKind.Insert;
                int caseDepth = 0;
                int j = p + 1;
                for (; j < n; j++)
                {
                    ref readonly Token t = ref _tokens[j];
                    TokenKind tk = t.Kind;
                    if (tk == TokenKind.LineComment || tk == TokenKind.BlockComment) continue;
                    if (j > reach) reach = j;
                    if (tk == TokenKind.BatchSeparator) break;
                    if (tk == TokenKind.Semicolon)
                    {
                        end = j;
                        break;
                    }

                    if (tk == TokenKind.OpenParen)
                    {
                        if (depth < ParenStack) _parenCase[depth] = caseDepth;
                        depth++;
                    }
                    else if (tk == TokenKind.CloseParen)
                    {
                        if (depth > 0)
                        {
                            depth--;
                            if (depth < ParenStack) caseDepth = _parenCase[depth];
                        }
                    }
                    else if (tk == TokenKind.Word && t.Keyword != Keyword.None)
                    {
                        Keyword kw = t.Keyword;
                        if (kw == Keyword.CASE)
                        {
                            caseDepth++;
                        }
                        else if (kw == Keyword.END && caseDepth > 0)
                        {
                            caseDepth--;
                        }
                        else if (depth == 0)
                        {
                            if (header && kw == Keyword.AS)
                            {
                                ref readonly Token pt = ref _tokens[st.Prev];
                                bool skip = pt.Kind == TokenKind.Variable
                                    || (pt.Kind == TokenKind.Word && (pt.Keyword == Keyword.EXEC || pt.Keyword == Keyword.EXECUTE));
                                if (!skip)
                                {
                                    end = j;
                                    break;
                                }
                            }
                            else if (kw == Keyword.ELSE && caseDepth > 0)
                            {
                            }
                            else
                            {
                                if (st.Eff == StatementKind.Insert && (kw == Keyword.VALUES || kw == Keyword.DEFAULT)) st.InsertPending = false;
                                if (IsStart(kw) && !Continues(j, kw, ref st, n, ref reach)) break;
                            }
                        }
                    }

                    end = j;
                    st.Prev = j;
                    st.Ordinal++;
                }

                if (j >= n) reach = n;
            }

            int last = end;
            int tail = end + 1;
            while (tail < n && IsComment(tail)) tail++;
            if (tail > reach) reach = tail;
            if (tail >= n || _tokens[tail].Kind == TokenKind.BatchSeparator) last = tail - 1;

            AddStatement(s, last, kind, reach);
            _nextStart = last + 1;
        }

        private bool Continues(int j, Keyword kw, ref ScanState st, int n, ref int reach)
        {
            Keyword pk = Keyword.None;
            TokenKind ptk = TokenKind.None;
            if (st.Prev >= 0)
            {
                ref readonly Token pt = ref _tokens[st.Prev];
                ptk = pt.Kind;
                if (ptk == TokenKind.Word) pk = pt.Keyword;
            }

            StatementKind eff = st.Eff;
            if ((eff == StatementKind.Grant || eff == StatementKind.Deny || eff == StatementKind.Revoke) && kw != Keyword.WITH
                && (ptk == TokenKind.Comma || pk == Keyword.GRANT || pk == Keyword.DENY || pk == Keyword.REVOKE || pk == Keyword.FOR))
            {
                return true;
            }

            switch (kw)
            {
                case Keyword.SELECT:
                    if (pk == Keyword.UNION || pk == Keyword.ALL || pk == Keyword.EXCEPT || pk == Keyword.INTERSECT || pk == Keyword.FOR
                        || ptk == TokenKind.OpenParen)
                    {
                        return true;
                    }

                    if (eff == StatementKind.With)
                    {
                        st.Eff = StatementKind.Select;
                        return true;
                    }

                    if (eff == StatementKind.Insert && st.InsertPending)
                    {
                        st.InsertPending = false;
                        return true;
                    }

                    return false;

                case Keyword.INSERT:
                case Keyword.UPDATE:
                case Keyword.DELETE:
                {
                    if (eff == StatementKind.With)
                    {
                        st.Eff = kw == Keyword.INSERT ? StatementKind.Insert : kw == Keyword.UPDATE ? StatementKind.Update : StatementKind.Delete;
                        st.InsertPending = kw == Keyword.INSERT;
                        return true;
                    }

                    if (eff == StatementKind.Merge) return true;
                    if (pk == Keyword.FOR || pk == Keyword.AFTER || pk == Keyword.OF || pk == Keyword.INSTEAD) return true;
                    bool ddl = eff == StatementKind.Create || eff == StatementKind.Alter || eff == StatementKind.ModuleHeader;
                    if (ddl && (ptk == TokenKind.Comma || pk == Keyword.ON)) return true;
                    return kw == Keyword.INSERT && pk == Keyword.BULK;
                }

                case Keyword.MERGE:
                    if (eff == StatementKind.With)
                    {
                        st.Eff = StatementKind.Merge;
                        return true;
                    }

                    return false;

                case Keyword.EXEC:
                case Keyword.EXECUTE:
                    if (eff == StatementKind.Insert && st.InsertPending)
                    {
                        st.InsertPending = false;
                        return true;
                    }

                    return pk == Keyword.WITH || (eff == StatementKind.ModuleHeader && ptk == TokenKind.Comma);

                case Keyword.SET:
                    if (eff == StatementKind.Update || eff == StatementKind.Merge || eff == StatementKind.Alter) return true;
                    return (pk == Keyword.UPDATE || pk == Keyword.DELETE) && eff == StatementKind.Create;

                case Keyword.IF:
                {
                    bool existsNext = false;
                    if (eff == StatementKind.Drop && st.Ordinal == 2) existsNext = Kw(Nc(j + 1, n, ref reach), n) == Keyword.EXISTS;
                    else if (eff == StatementKind.Alter && (pk == Keyword.CONSTRAINT || pk == Keyword.COLUMN || pk == Keyword.INDEX))
                    {
                        existsNext = Kw(Nc(j + 1, n, ref reach), n) == Keyword.EXISTS;
                    }

                    return existsNext;
                }

                case Keyword.WITH:
                    if (eff == StatementKind.ModuleHeader) return true;
                    return !IsCteHead(j, n, ref reach);

                case Keyword.GRANT:
                case Keyword.DENY:
                case Keyword.REVOKE:
                    return pk == Keyword.WITH || pk == Keyword.REVOKE;

                case Keyword.CREATE:
                    return pk == Keyword.WITH;

                case Keyword.ALTER:
                    return pk == Keyword.WITH || pk == Keyword.OR || (eff == StatementKind.Alter && st.AlterTable);

                case Keyword.DROP:
                    return pk == Keyword.WITH || eff == StatementKind.Alter;

                case Keyword.FETCH:
                    return pk == Keyword.ROW || pk == Keyword.ROWS;

                case Keyword.COMMIT:
                case Keyword.ROLLBACK:
                    return pk == Keyword.WITH;

                case Keyword.SAVE:
                {
                    Keyword nk = Kw(Nc(j + 1, n, ref reach), n);
                    return !(nk == Keyword.TRAN || nk == Keyword.TRANSACTION);
                }

                case Keyword.BULK:
                    return eff == StatementKind.Insert;

                case Keyword.ENABLE:
                case Keyword.DISABLE:
                    // ALTER TABLE t DISABLE TRIGGER, ALTER INDEX ... DISABLE, ALTER LOGIN ... ENABLE.
                    if (eff == StatementKind.Alter || eff == StatementKind.Create || eff == StatementKind.ModuleHeader) return true;
                    return !StartsWord(j, Keyword.TRIGGER, ref st, n, ref reach);

                case Keyword.SEND:
                    return !StartsWord(j, Keyword.ON, ref st, n, ref reach);

                case Keyword.GET:
                case Keyword.MOVE:
                    return !StartsWord(j, Keyword.CONVERSATION, ref st, n, ref reach);

                case Keyword.SETUSER:
                case Keyword.READTEXT:
                case Keyword.WRITETEXT:
                case Keyword.UPDATETEXT:
                    return false;

                default:
                    return false;
            }
        }

        // Non-reserved words (ENABLE, SEND, GET, MOVE) are plain identifiers in most places. They start a statement only
        // when the required word follows, or when the word ends a line of operands and nothing else follows yet (being typed).
        private bool StartsWord(int j, Keyword required, ref ScanState st, int n, ref int reach)
        {
            int m = Nc(j + 1, n, ref reach);
            if (m < n && _tokens[m].Kind == TokenKind.Word && _tokens[m].Keyword == required) return true;
            if (!PrevEndsOperand(st.Prev)) return false;
            if (m >= n) return true;
            TokenKind k = _tokens[m].Kind;
            if (k == TokenKind.Semicolon || k == TokenKind.BatchSeparator) return true;
            return k == TokenKind.Word && _tokens[m].Keyword == Keyword.None;
        }

        private bool PrevEndsOperand(int p)
        {
            if (p < 0) return false;
            ref readonly Token t = ref _tokens[p];
            switch (t.Kind)
            {
                case TokenKind.Word: return (t.Flags & TokenFlags.Reserved) == 0;
                case TokenKind.QuotedIdentifier:
                case TokenKind.CloseParen:
                case TokenKind.Number:
                case TokenKind.String:
                case TokenKind.UnicodeString:
                case TokenKind.Variable:
                    return true;
                default:
                    return false;
            }
        }

        // WITH name [(cols)] AS (   or   WITH XMLNAMESPACES (
        private bool IsCteHead(int j, int n, ref int reach)
        {
            int k = Nc(j + 1, n, ref reach);
            if (k >= n) return false;
            if (Kw(k, n) == Keyword.XMLNAMESPACES)
            {
                int o = Nc(k + 1, n, ref reach);
                return o < n && _tokens[o].Kind == TokenKind.OpenParen;
            }

            TokenKind tk = _tokens[k].Kind;
            if (tk != TokenKind.Word && tk != TokenKind.QuotedIdentifier) return false;
            int m = Nc(k + 1, n, ref reach);
            if (m < n && _tokens[m].Kind == TokenKind.OpenParen)
            {
                m = Nc(SkipParens(m, n, ref reach), n, ref reach);
                if (m >= n) return false;
            }

            if (Kw(m, n) != Keyword.AS) return false;
            int open = Nc(m + 1, n, ref reach);
            return open < n && _tokens[open].Kind == TokenKind.OpenParen;
        }

        // Returns the index after the matching ')', or n when unbalanced or a batch separator intervenes.
        private int SkipParens(int open, int n, ref int reach)
        {
            int depth = 0;
            for (int i = open; i < n; i++)
            {
                TokenKind k = _tokens[i].Kind;
                if (k == TokenKind.BatchSeparator)
                {
                    if (i > reach) reach = i;
                    return n;
                }

                if (k == TokenKind.OpenParen) depth++;
                else if (k == TokenKind.CloseParen && --depth == 0)
                {
                    if (i > reach) reach = i;
                    return i + 1;
                }
            }

            reach = n;
            return n;
        }

        private static bool IsStart(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.SELECT: case Keyword.INSERT: case Keyword.UPDATE: case Keyword.DELETE: case Keyword.MERGE:
                case Keyword.WITH: case Keyword.DECLARE: case Keyword.SET: case Keyword.IF: case Keyword.ELSE: case Keyword.WHILE:
                case Keyword.BEGIN: case Keyword.END: case Keyword.EXEC: case Keyword.EXECUTE: case Keyword.CREATE: case Keyword.ALTER:
                case Keyword.DROP: case Keyword.TRUNCATE: case Keyword.USE: case Keyword.PRINT: case Keyword.RETURN: case Keyword.THROW:
                case Keyword.RAISERROR: case Keyword.BREAK: case Keyword.CONTINUE: case Keyword.GOTO: case Keyword.WAITFOR:
                case Keyword.GRANT: case Keyword.DENY: case Keyword.REVOKE: case Keyword.OPEN: case Keyword.CLOSE: case Keyword.FETCH:
                case Keyword.DEALLOCATE: case Keyword.DBCC: case Keyword.BACKUP: case Keyword.RESTORE: case Keyword.BULK:
                case Keyword.KILL: case Keyword.CHECKPOINT: case Keyword.RECONFIGURE: case Keyword.SHUTDOWN: case Keyword.COMMIT:
                case Keyword.ROLLBACK: case Keyword.SAVE:
                case Keyword.ENABLE: case Keyword.DISABLE: case Keyword.SETUSER: case Keyword.READTEXT: case Keyword.WRITETEXT:
                case Keyword.UPDATETEXT: case Keyword.SEND: case Keyword.GET: case Keyword.MOVE:
                    return true;
                default:
                    return false;
            }
        }

        private static StatementKind KindOfStart(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.SELECT: return StatementKind.Select;
                case Keyword.INSERT: return StatementKind.Insert;
                case Keyword.UPDATE: return StatementKind.Update;
                case Keyword.DELETE: return StatementKind.Delete;
                case Keyword.MERGE: return StatementKind.Merge;
                case Keyword.WITH: return StatementKind.With;
                case Keyword.DECLARE: return StatementKind.Declare;
                case Keyword.SET: return StatementKind.Set;
                case Keyword.IF: return StatementKind.If;
                case Keyword.WHILE: return StatementKind.While;
                case Keyword.EXEC:
                case Keyword.EXECUTE: return StatementKind.Exec;
                case Keyword.DROP: return StatementKind.Drop;
                case Keyword.TRUNCATE: return StatementKind.Truncate;
                case Keyword.USE: return StatementKind.Use;
                case Keyword.PRINT: return StatementKind.Print;
                case Keyword.RETURN: return StatementKind.Return;
                case Keyword.THROW: return StatementKind.Throw;
                case Keyword.RAISERROR: return StatementKind.Raiserror;
                case Keyword.BREAK: return StatementKind.Break;
                case Keyword.CONTINUE: return StatementKind.Continue;
                case Keyword.GOTO: return StatementKind.Goto;
                case Keyword.WAITFOR: return StatementKind.Waitfor;
                case Keyword.GRANT: return StatementKind.Grant;
                case Keyword.DENY: return StatementKind.Deny;
                case Keyword.REVOKE: return StatementKind.Revoke;
                case Keyword.OPEN: return StatementKind.Open;
                case Keyword.CLOSE: return StatementKind.Close;
                case Keyword.FETCH: return StatementKind.Fetch;
                case Keyword.DEALLOCATE: return StatementKind.Deallocate;
                case Keyword.DBCC: return StatementKind.Dbcc;
                case Keyword.BACKUP: return StatementKind.Backup;
                case Keyword.RESTORE: return StatementKind.Restore;
                case Keyword.BULK: return StatementKind.Bulk;
                case Keyword.KILL: return StatementKind.Kill;
                case Keyword.CHECKPOINT: return StatementKind.Checkpoint;
                case Keyword.RECONFIGURE: return StatementKind.Reconfigure;
                case Keyword.SHUTDOWN: return StatementKind.Shutdown;
                case Keyword.COMMIT: return StatementKind.Commit;
                case Keyword.ROLLBACK: return StatementKind.Rollback;
                default: return StatementKind.Unknown;
            }
        }
    }
}
