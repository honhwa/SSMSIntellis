using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Analysis
{
    /// <summary>
    /// Decides what kind of completion the caret position calls for (context-analyzer.md, CORE-005).
    /// One forward scan over the statement up to the caret; no regex, no LINQ, bounded allocations.
    /// </summary>
    internal static class ContextAnalyzer
    {
        /// <summary>Analyzes the caret position. Never throws on incomplete SQL.</summary>
        /// <param name="document">Document state.</param>
        /// <param name="caret">Caret offset.</param>
        public static CompletionContext Analyze(DocumentState document, int caret) => Analyze(document, caret, false);

        /// <summary>Analyzes the caret position. Never throws on incomplete SQL.</summary>
        /// <param name="document">Document state.</param>
        /// <param name="caret">Caret offset.</param>
        /// <param name="expandStar">Report the star-expansion context right after a select-list "*" (E4).</param>
        public static CompletionContext Analyze(DocumentState document, int caret, bool expandStar)
        {
            TokenBuffer tokens = document.Tokens;
            ITextSource text = document.Text;
            if (caret < 0) caret = 0;
            else if (caret > text.Length) caret = text.Length;

            var b = new CompletionContext.Builder();
            b.ReplaceSpan = new TextSpan(caret, 0);
            int ti = tokens.FindIndexAtOrBefore(caret);
            b.CaretTokenIndex = ti;

            if (expandStar && TryStarContext(document, caret, ti, b)) return b.Build();

            if (!Classify(tokens, text, caret, ti, out int wordIdx)) return b.Build();

            TokenKind wordKind = TokenKind.None;
            if (wordIdx >= 0)
            {
                ref readonly Token w = ref tokens[wordIdx];
                wordKind = w.Kind;
                FillWord(text, in w, caret, b);
            }

            int lastBefore = wordIdx >= 0 ? wordIdx - 1 : (ti >= 0 && tokens[ti].Start < caret ? ti : ti - 1);
            int prevIdx = SkipCommentsBack(tokens, lastBefore);
            if (prevIdx >= 0 && tokens[prevIdx].Kind == TokenKind.Dot) b.Qualifier = ReadQualifier(tokens, text, prevIdx);

            StatementInfo stmt = document.Statements.LocateForCaret(caret);
            b.StatementFirstToken = stmt.FirstToken;
            b.StatementLastToken = stmt.LastToken;

            Frame frame;
            Pos pos;
            Keyword[]? fixedForm = FixedForm(tokens, in stmt, prevIdx);
            if (fixedForm != null)
            {
                frame = Frame.Create(FrameKind.Statement, ClauseKind.StatementStart, -1);
                pos = default;
                pos.Kind = ContextKind.Keyword;
                pos.Allowed = CandidateKinds.Keywords;
                pos.Keywords = fixedForm;
            }
            else
            {
                int last = prevIdx < stmt.LastToken ? prevIdx : stmt.LastToken;
                frame = ForwardScan.Run(tokens, stmt.FirstToken, last);
                pos = PositionDecider.Compute(tokens, in frame);
            }

            if (fixedForm == null && frame.Kind == FrameKind.ValuesList && wordKind == TokenKind.Word && b.Qualifier == null)
            {
                pos = PositionDecider.ValuesWord(tokens, in frame);
            }

            b.Clause = pos.ClauseOverride != ClauseKind.None ? pos.ClauseOverride : frame.Clause;
            if (pos.Kind == ContextKind.None && !pos.VarOk) return b.Build();

            bool wordIsVariable = wordKind == TokenKind.Variable || wordKind == TokenKind.SystemVariable;
            bool keepAsIs = pos.ArgName || (pos.Kind == ContextKind.ObjectRef && (pos.Allowed & CandidateKinds.TableVariables) != 0);
            if (wordIsVariable && !keepAsIs)
            {
                b.Kind = ContextKind.Variable;
                if (wordKind == TokenKind.SystemVariable) b.Allowed = CandidateKinds.SystemVariables;
                else if (b.Filter.Length <= 1) b.Allowed = CandidateKinds.Variables | CandidateKinds.SystemVariables;
                else b.Allowed = CandidateKinds.Variables;
                return b.Build();
            }

            if (pos.Kind == ContextKind.None) return b.Build();

            if (b.Qualifier == null && fixedForm == null && TryDatePart(tokens, text, in frame, b)) return b.Build();

            if (b.Qualifier != null)
            {
                CandidateKinds member = MemberAllowed(in pos);
                if (member == CandidateKinds.None) return b.Build();
                b.Kind = ContextKind.Member;
                b.Allowed = member;
                return b.Build();
            }

            // T-SQL needs no ';': a word typed first on its line after a finished clause ("FROM t\nSEL") may start the
            // next statement, which the statement index only splits off once the keyword is complete (SSMS-002 F1).
            if (pos.Kind == ContextKind.Keyword && b.Filter.Length > 0 && wordIdx >= 0 && prevIdx >= 0
                && tokens[wordIdx].Kind == TokenKind.Word && HasLineBreak(text, tokens[prevIdx].End, tokens[wordIdx].Start))
            {
                pos.Keywords = KeywordSets.WithStatementStart(pos.Keywords);
            }

            if (pos.Kind == ContextKind.Keyword && (pos.Keywords == null || pos.Keywords.Length == 0)) return b.Build();

            b.Kind = pos.Kind;
            b.Allowed = pos.Allowed;
            if ((pos.Allowed & CandidateKinds.Keywords) != 0 && pos.Keywords != null) b.AllowedKeywords = pos.Keywords;
            if ((pos.Allowed & CandidateKinds.Keywords) != 0 && b.Filter.Length > 0) b.Allowed |= CandidateKinds.Snippets;

            switch (pos.Kind)
            {
                case ContextKind.JoinOn:
                    b.TargetObject = ReadName(tokens, text, frame.OnStart, frame.OnEnd);
                    break;
                case ContextKind.ExecArgs:
                    b.TargetObject = ReadName(tokens, text, frame.TgtStart, frame.TgtEnd);
                    b.UsedNames = CollectExecNames(tokens, text, frame.TgtEnd >= 0 ? frame.TgtEnd + 1 : stmt.FirstToken, prevIdx);
                    break;
                case ContextKind.InsertColumns:
                    b.TargetObject = ReadName(tokens, text, frame.TgtStart, frame.TgtEnd);
                    b.UsedNames = CollectInsertColumns(tokens, text, frame.Open + 1, prevIdx);
                    break;
            }

            return b.Build();
        }

        // ---------------------------------------------------------------- datepart argument

        /// <summary>
        /// The caret is in the first argument of DATEADD, DATEDIFF, DATEDIFF_BIG, DATEPART, DATENAME, DATETRUNC or DATE_BUCKET
        /// (no argument token before it, the function is not schema-qualified): offer the date parts instead of expressions.
        /// </summary>
        private static bool TryDatePart(TokenBuffer tokens, ITextSource text, in Frame frame, CompletionContext.Builder b)
        {
            if (frame.Kind != FrameKind.FunctionArgs || frame.Prev >= 0 || frame.FuncTok < 0 || frame.IsTop || frame.IsCast || frame.IsConvert) return false;
            int fn = DateParts.FunctionOf(text, in tokens[frame.FuncTok]);
            if (fn == DateParts.None) return false;
            int before = SkipCommentsBack(tokens, frame.FuncTok - 1);
            if (before >= 0 && tokens[before].Kind == TokenKind.Dot) return false;
            b.Kind = ContextKind.ColumnRef;
            b.Allowed = CandidateKinds.DateParts;
            b.DatePartFunction = fn;
            return true;
        }

        // ---------------------------------------------------------------- star expansion (E4)

        /// <summary>
        /// The caret is right after a "*" (or "x.*") that is a select item: SELECT, DISTINCT, ALL, a select-list comma, or
        /// TOP (n) [PERCENT] [WITH TIES] before it. COUNT(*) and multiplication are not select items (P-08).
        /// </summary>
        private static bool TryStarContext(DocumentState document, int caret, int ti, CompletionContext.Builder b)
        {
            TokenBuffer tokens = document.Tokens;
            if (ti < 0 || ti >= tokens.Count) return false;
            ref readonly Token star = ref tokens[ti];
            if (star.Kind != TokenKind.Star || star.End != caret) return false;

            int startTok = ti;
            int j = SkipCommentsBack(tokens, ti - 1);
            int parts = 0;
            while (j >= 0 && tokens[j].Kind == TokenKind.Dot && parts < 3)
            {
                int k = SkipCommentsBack(tokens, j - 1);
                if (k < 0) return false;
                TokenKind kk = tokens[k].Kind;
                if (kk != TokenKind.Word && kk != TokenKind.QuotedIdentifier) return false;
                startTok = k;
                parts++;
                j = SkipCommentsBack(tokens, k - 1);
            }

            if (j < 0) return false;
            StatementInfo stmt = document.Statements.LocateForCaret(caret);
            if (stmt.IsEmpty || j < stmt.FirstToken || j > stmt.LastToken) return false;

            Frame f = ForwardScan.Run(tokens, stmt.FirstToken, j);
            if ((f.Kind != FrameKind.Statement && f.Kind != FrameKind.Subquery) || f.Clause != ClauseKind.Select || f.CaseDepth > 0) return false;

            ref readonly Token prev = ref tokens[j];
            bool ok = f.TopState == 2 || prev.Kind == TokenKind.Comma;
            if (!ok && prev.Kind == TokenKind.Word)
            {
                Keyword kw = prev.Keyword;
                ok = kw == Keyword.SELECT || kw == Keyword.DISTINCT || kw == Keyword.ALL;
            }

            if (!ok) return false;

            b.Kind = ContextKind.ColumnRef;
            b.Allowed = CandidateKinds.StarExpansion;
            b.Clause = ClauseKind.Select;
            int start = tokens[startTok].Start;
            b.ReplaceSpan = new TextSpan(start, star.End - start);
            b.StatementFirstToken = stmt.FirstToken;
            b.StatementLastToken = stmt.LastToken;
            return true;
        }

        // ---------------------------------------------------------------- caret classification (section 2)

        private static bool Classify(TokenBuffer tokens, ITextSource text, int caret, int ti, out int wordIdx)
        {
            wordIdx = -1;
            int ci = ti;
            if (ci >= 0 && tokens[ci].Start >= caret) ci--;
            if (ci < 0) return true;

            ref readonly Token t = ref tokens[ci];
            if (caret > t.End) return true;
            bool unterminated = (t.Flags & TokenFlags.Unterminated) != 0;
            switch (t.Kind)
            {
                case TokenKind.String:
                case TokenKind.UnicodeString:
                case TokenKind.Number:
                case TokenKind.Binary:
                case TokenKind.BatchSeparator:
                case TokenKind.Invalid:
                    return false;
                case TokenKind.LineComment:
                case TokenKind.SqlCmdCommand:
                    return caret == t.End && EndsWithNewline(text, in t);
                case TokenKind.BlockComment:
                case TokenKind.SqlCmdVariable:
                    return !unterminated && caret == t.End;
                case TokenKind.Word:
                case TokenKind.QuotedIdentifier:
                case TokenKind.Variable:
                case TokenKind.SystemVariable:
                    wordIdx = ci;
                    return true;
                default:
                    return true;
            }
        }

        private static bool HasLineBreak(ITextSource text, int from, int to)
        {
            if (from < 0) from = 0;
            if (to > text.Length) to = text.Length;
            for (int i = from; i < to; i++)
            {
                char c = text[i];
                if (c == '\n' || c == '\r') return true;
            }

            return false;
        }

        private static bool EndsWithNewline(ITextSource text, in Token t)
        {
            if (t.Length <= 0) return false;
            char c = text[t.End - 1];
            return c == '\n' || c == '\r';
        }

        // ---------------------------------------------------------------- current word (section 3)

        private static void FillWord(ITextSource text, in Token w, int caret, CompletionContext.Builder b)
        {
            if (w.Kind != TokenKind.QuotedIdentifier)
            {
                b.Filter = Slice(text, w.Start, caret - w.Start);
                b.ReplaceSpan = new TextSpan(w.Start, w.Length);
                return;
            }

            bool unterminated = (w.Flags & TokenFlags.Unterminated) != 0;
            char closer = text[w.Start] == '[' ? ']' : '"';
            int innerStart = w.Start + 1;
            int innerEnd = unterminated ? w.End : w.End - 1;
            int end = caret < innerEnd ? caret : innerEnd;
            if (end < innerStart) end = innerStart;

            var buffer = new char[end - innerStart];
            int n = 0;
            for (int i = innerStart; i < end; i++)
            {
                char c = text[i];
                buffer[n++] = c;
                if (c == closer && i + 1 < end && text[i + 1] == closer) i++;
            }

            b.Filter = new string(buffer, 0, n);
            b.FilterIsBracketed = true;
            b.ReplaceSpan = unterminated ? new TextSpan(w.Start, caret - w.Start) : new TextSpan(w.Start, w.Length);
        }

        private static string Slice(ITextSource text, int start, int length)
        {
            if (length <= 0) return string.Empty;
            if (text is StringTextSource s) return s.Text.Substring(start, length);
            var buffer = new char[length];
            text.CopyTo(start, buffer, 0, length);
            return new string(buffer);
        }

        // ---------------------------------------------------------------- qualifier (section 4)

        private static int SkipCommentsBack(TokenBuffer tokens, int i)
        {
            while (i >= 0)
            {
                TokenKind k = tokens[i].Kind;
                if (k != TokenKind.LineComment && k != TokenKind.BlockComment) break;
                i--;
            }

            return i;
        }

        private static MultiPartName? ReadQualifier(TokenBuffer tokens, ITextSource text, int dotIdx)
        {
            var buf = new string[3];
            int n = 0;
            int j = dotIdx;
            while (n < 3 && j >= 0 && tokens[j].Kind == TokenKind.Dot)
            {
                int k = SkipCommentsBack(tokens, j - 1);
                if (k < 0) break;
                TokenKind kk = tokens[k].Kind;
                if (kk == TokenKind.Word || kk == TokenKind.QuotedIdentifier)
                {
                    buf[n++] = TokenText.GetIdentifierName(text, tokens[k]);
                    j = SkipCommentsBack(tokens, k - 1);
                }
                else if (kk == TokenKind.Dot)
                {
                    buf[n++] = string.Empty;
                    j = k;
                }
                else
                {
                    break;
                }
            }

            if (n == 0) return null;
            var parts = new string[n];
            for (int i = 0; i < n; i++) parts[i] = buf[n - 1 - i];
            return new MultiPartName(parts);
        }

        // ---------------------------------------------------------------- fixed-form statements (BEGIN, END, ELSE ...)

        private static Keyword[]? FixedForm(TokenBuffer tokens, in StatementInfo stmt, int prevIdx)
        {
            if (prevIdx < 0) return null;
            if (!stmt.IsEmpty && prevIdx >= stmt.FirstToken)
            {
                int first = stmt.FirstToken;
                while (first < prevIdx && IsComment(tokens[first].Kind)) first++;
                switch (stmt.Kind)
                {
                    case StatementKind.Begin:
                        return first == prevIdx ? KeywordSets.AfterBegin : KeywordSets.StatementStart;
                    case StatementKind.End:
                        return first == prevIdx ? KeywordSets.AfterEnd : KeywordSets.StatementStart;
                    case StatementKind.BeginTry:
                    case StatementKind.BeginCatch:
                    case StatementKind.EndTry:
                    case StatementKind.EndCatch:
                    case StatementKind.Else:
                        return KeywordSets.StatementStart;
                    default:
                        return null;
                }
            }

            if (prevIdx < stmt.FirstToken)
            {
                ref readonly Token t = ref tokens[prevIdx];
                if (t.Kind == TokenKind.Word)
                {
                    if (t.Keyword == Keyword.BEGIN) return KeywordSets.AfterBegin;
                    if (t.Keyword == Keyword.END) return KeywordSets.AfterEnd;
                }
            }

            return null;
        }

        private static bool IsComment(TokenKind k) => k == TokenKind.LineComment || k == TokenKind.BlockComment;

        // ---------------------------------------------------------------- member / target / used names

        private static CandidateKinds MemberAllowed(in Pos pos)
        {
            switch (pos.Kind)
            {
                case ContextKind.ObjectRef:
                    return pos.Allowed & ~(CandidateKinds.Schemas | CandidateKinds.Databases | CandidateKinds.Keywords);
                case ContextKind.ColumnRef:
                case ContextKind.JoinOn:
                case ContextKind.GroupBy:
                    return CandidateKinds.Columns | CandidateKinds.ScalarFunctions | CandidateKinds.TableFunctions;
                case ContextKind.ExecTarget:
                    return CandidateKinds.Procedures;
                case ContextKind.DataType:
                    return CandidateKinds.DataTypes | CandidateKinds.TableTypes;
                case ContextKind.InsertColumns:
                    return CandidateKinds.Columns;
                default:
                    return CandidateKinds.None;
            }
        }

        private static MultiPartName? ReadName(TokenBuffer tokens, ITextSource text, int start, int end)
        {
            if (start < 0 || end < start || end >= tokens.Count) return null;
            if (start == end && tokens[start].Kind == TokenKind.Variable)
            {
                return new MultiPartName(new[] { TokenText.GetString(text, tokens[start]) });
            }

            var cursor = new TokenCursor(tokens, text, start, end + 1);
            return cursor.TryReadMultiPartName(out MultiPartName? name, out _) ? name : null;
        }

        private static IReadOnlyList<string> CollectInsertColumns(TokenBuffer tokens, ITextSource text, int from, int to)
        {
            List<string>? names = null;
            bool expect = true;
            for (int k = from; k <= to && k < tokens.Count; k++)
            {
                TokenKind kind = tokens[k].Kind;
                if (IsComment(kind)) continue;
                if (kind == TokenKind.Comma)
                {
                    expect = true;
                }
                else if (expect && (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier))
                {
                    if (names == null) names = new List<string>();
                    names.Add(TokenText.GetIdentifierName(text, tokens[k]));
                    expect = false;
                }
                else
                {
                    expect = false;
                }
            }

            return names ?? (IReadOnlyList<string>)Array.Empty<string>();
        }

        private static IReadOnlyList<string> CollectExecNames(TokenBuffer tokens, ITextSource text, int from, int to)
        {
            List<string>? names = null;
            int depth = 0;
            if (from < 0) from = 0;
            for (int k = from; k <= to && k < tokens.Count; k++)
            {
                TokenKind kind = tokens[k].Kind;
                if (IsComment(kind)) continue;
                if (kind == TokenKind.OpenParen)
                {
                    depth++;
                }
                else if (kind == TokenKind.CloseParen)
                {
                    if (depth > 0) depth--;
                }
                else if (kind == TokenKind.Variable && depth == 0)
                {
                    int n = k + 1;
                    while (n <= to && n < tokens.Count && IsComment(tokens[n].Kind)) n++;
                    if (n <= to && n < tokens.Count && tokens[n].Kind == TokenKind.Equals)
                    {
                        if (names == null) names = new List<string>();
                        names.Add(TokenText.GetString(text, tokens[k]));
                    }
                }
            }

            return names ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
    }
}
