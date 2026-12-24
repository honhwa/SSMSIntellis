using System;
using System.Buffers;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Analysis
{
    /// <summary>
    /// Forward clause scan of one statement (D-019.4). Maintains a frame stack in a pooled array and returns the
    /// innermost frame at the caret. Unknown constructs are skipped by balanced parentheses (P-03); never throws.
    /// </summary>
    internal struct ForwardScan
    {
        private const int Capacity = 48;

        private readonly TokenBuffer _tokens;
        private Frame[] _frames;
        private int _depth;
        private int _overflow;

        private ForwardScan(TokenBuffer tokens, Frame[] frames)
        {
            _tokens = tokens;
            _frames = frames;
            _depth = 0;
            _overflow = 0;
        }

        /// <summary>Scans tokens first..last (inclusive) and returns the frame the caret is in.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="first">First token index of the statement.</param>
        /// <param name="last">Last token index to consume.</param>
        public static Frame Run(TokenBuffer tokens, int first, int last)
        {
            Frame[] rented = ArrayPool<Frame>.Shared.Rent(Capacity);
            try
            {
                var scan = new ForwardScan(tokens, rented);
                scan.Execute(first, last);
                return scan._frames[scan._depth];
            }
            finally
            {
                ArrayPool<Frame>.Shared.Return(rented);
            }
        }

        private void Execute(int first, int last)
        {
            _frames[0] = Frame.Create(FrameKind.Statement, ClauseKind.StatementStart, -1);
            if (first < 0) first = 0;
            if (last >= _tokens.Count) last = _tokens.Count - 1;
            for (int k = first; k <= last; k++)
            {
                ref readonly Token t = ref _tokens[k];
                TokenKind kind = t.Kind;
                if (kind == TokenKind.LineComment || kind == TokenKind.BlockComment) continue;
                if (_overflow > 0)
                {
                    if (kind == TokenKind.OpenParen)
                    {
                        _overflow++;
                    }
                    else if (kind == TokenKind.CloseParen && --_overflow == 0)
                    {
                        ref Frame pf = ref _frames[_depth];
                        pf.Prev2 = pf.Prev;
                        pf.Prev = k;
                    }

                    continue;
                }

                if (kind == TokenKind.OpenParen) PushFrame(k);
                else if (kind == TokenKind.CloseParen) PopFrame(k);
                else ProcessToken(k, in t);
            }
        }

        // ---------------------------------------------------------------- tokens

        private void ProcessToken(int k, in Token t)
        {
            ref Frame f = ref _frames[_depth];
            TokenKind kind = t.Kind;
            Keyword kw = kind == TokenKind.Word ? t.Keyword : Keyword.None;

            if (f.TopState == 1)
            {
                f.TopState = (byte)(kind == TokenKind.Number || kind == TokenKind.Variable ? 2 : 0);
            }
            else if (f.TopState == 2 && kw != Keyword.PERCENT && kw != Keyword.TIES && kw != Keyword.WITH)
            {
                f.TopState = 0;
            }

            bool changed = false;
            if (kw != Keyword.None)
            {
                long before = Signature(in f);
                OnKeyword(ref f, k, kw);
                changed = Signature(in f) != before || f.ResetPrev;
            }

            if (!changed) OnToken(ref f, k, in t, kw);

            if (f.ResetPrev)
            {
                f.ResetPrev = false;
                f.Prev = -1;
                f.Prev2 = -1;
            }
            else
            {
                f.Prev2 = f.Prev;
                f.Prev = k;
            }
        }

        // A keyword that moved the state machine is not looked at again as an identifier or argument.
        private static long Signature(in Frame f)
        {
            return (long)f.Clause | ((long)f.Sub << 8) | ((long)f.Ds << 16) | ((long)f.TopState << 24)
                | ((long)f.DdlObj << 32) | ((long)f.Kind << 40) | ((long)f.ArgState << 48);
        }

        private static bool IsQuery(FrameKind kind) => kind == FrameKind.Statement || kind == FrameKind.Subquery;

        private static bool IsSourceClause(ClauseKind c)
        {
            return c == ClauseKind.From || c == ClauseKind.Join || c == ClauseKind.Using || c == ClauseKind.MergeTarget
                || c == ClauseKind.UpdateTarget || c == ClauseKind.DeleteTarget || c == ClauseKind.InsertTarget;
        }

        private static bool QueryTailOk(ClauseKind c)
        {
            switch (c)
            {
                case ClauseKind.None:
                case ClauseKind.StatementStart:
                case ClauseKind.Declare:
                case ClauseKind.Exec:
                case ClauseKind.ExecArgs:
                case ClauseKind.Use:
                case ClauseKind.Ddl:
                case ClauseKind.SetStatement:
                case ClauseKind.Condition:
                case ClauseKind.Return:
                case ClauseKind.Print:
                case ClauseKind.Over:
                case ClauseKind.Expression:
                    return false;
                default:
                    return true;
            }
        }

        private static void SetClause(ref Frame f, ClauseKind clause)
        {
            f.Clause = clause;
            f.Sub = 0;
            f.Ds = 0;
            f.ArgState = 0;
            f.SourceRead = false;
            f.Apply = false;
            f.TopState = 0;
            f.CaseDepth = 0;
            f.SrcStart = -1;
            f.SrcEnd = -1;
        }

        private Keyword PrevKeyword(in Frame f)
        {
            if (f.Prev < 0) return Keyword.None;
            ref readonly Token p = ref _tokens[f.Prev];
            return p.Kind == TokenKind.Word ? p.Keyword : Keyword.None;
        }

        private void OnKeyword(ref Frame f, int k, Keyword kw)
        {
            FrameKind fk = f.Kind;
            if (fk == FrameKind.Expression && f.Prev == -1 && (kw == Keyword.SELECT || kw == Keyword.WITH))
            {
                f.Kind = FrameKind.Subquery;
                f.Clause = ClauseKind.StatementStart;
                fk = FrameKind.Subquery;
            }

            if (fk == FrameKind.Over)
            {
                if (kw == Keyword.BY && PrevKeyword(in f) == Keyword.ORDER) f.OrderSeen = true;
                else if (kw == Keyword.ROWS || kw == Keyword.RANGE) f.Sub = 1;
                else if (kw == Keyword.CASE) f.CaseDepth++;
                else if (kw == Keyword.END && f.CaseDepth > 0) f.CaseDepth--;
                return;
            }

            if (kw == Keyword.CASE)
            {
                f.CaseDepth++;
                return;
            }

            if (kw == Keyword.END && f.CaseDepth > 0)
            {
                f.CaseDepth--;
                return;
            }

            if (fk == FrameKind.FunctionArgs)
            {
                if (f.IsCast && kw == Keyword.AS) f.AsSeen = true;
                return;
            }

            if (!IsQuery(fk)) return;

            ClauseKind c = f.Clause;
            bool atStart = c == ClauseKind.StatementStart && (f.Prev == -1 || f.Sub == SubState.CteDone);
            switch (kw)
            {
                case Keyword.SELECT:
                    SetClause(ref f, ClauseKind.Select);
                    break;
                case Keyword.INTO:
                    if (c == ClauseKind.Select)
                    {
                        SetClause(ref f, ClauseKind.Into);
                        f.Sub = 1;
                    }
                    else if (c == ClauseKind.Output)
                    {
                        SetClause(ref f, ClauseKind.Into);
                        f.Sub = 2;
                    }

                    break;
                case Keyword.FROM:
                    if (PrevKeyword(in f) == Keyword.DISTINCT) break;
                    if (c == ClauseKind.DeleteTarget && !f.SourceRead) break;
                    if (c == ClauseKind.Select || c == ClauseKind.Into || c == ClauseKind.Set || c == ClauseKind.UpdateTarget
                        || c == ClauseKind.DeleteTarget || c == ClauseKind.Output)
                    {
                        SetClause(ref f, ClauseKind.From);
                    }

                    break;
                case Keyword.JOIN:
                    if (c == ClauseKind.From || c == ClauseKind.Join || c == ClauseKind.On) SetClause(ref f, ClauseKind.Join);
                    break;
                case Keyword.APPLY:
                    if (c == ClauseKind.From || c == ClauseKind.Join || c == ClauseKind.On)
                    {
                        SetClause(ref f, ClauseKind.Join);
                        f.Apply = true;
                    }

                    break;
                case Keyword.ON:
                    if ((c == ClauseKind.Join && f.SourceRead && !f.Apply) || (c == ClauseKind.Using && f.SourceRead))
                    {
                        int s = f.SrcStart;
                        int e = f.SrcEnd;
                        SetClause(ref f, ClauseKind.On);
                        f.OnStart = s;
                        f.OnEnd = e;
                    }
                    else if (c == ClauseKind.Ddl && f.Sub == 0 && ((f.DdlVerb == SubState.DdlToggle && f.DdlObj == SubState.ObjTrigger)
                        || f.DdlObj == SubState.ObjIndex))
                    {
                        f.Sub = 2;
                        f.TgtStart = -1;
                        f.TgtEnd = -1;
                    }
                    else if (c == ClauseKind.Ddl && f.Sub == 1 && f.DdlVerb == SubState.DdlToggle && f.DdlObj == SubState.ObjTrigger)
                    {
                        f.Sub = 2;
                    }

                    break;
                case Keyword.WHERE:
                    if (QueryTailOk(c)) SetClause(ref f, ClauseKind.Where);
                    break;
                case Keyword.HAVING:
                    if (QueryTailOk(c)) SetClause(ref f, ClauseKind.Having);
                    break;
                case Keyword.WINDOW:
                    if (QueryTailOk(c)) SetClause(ref f, ClauseKind.Window);
                    break;
                case Keyword.OPTION:
                    if (QueryTailOk(c)) SetClause(ref f, ClauseKind.Option);
                    break;
                case Keyword.BY:
                {
                    Keyword pk = PrevKeyword(in f);
                    if (pk == Keyword.GROUP && QueryTailOk(c)) SetClause(ref f, ClauseKind.GroupBy);
                    else if (pk == Keyword.ORDER && QueryTailOk(c)) SetClause(ref f, ClauseKind.OrderBy);
                    break;
                }

                case Keyword.FOR:
                    if (c == ClauseKind.Select || c == ClauseKind.Into || c == ClauseKind.From || c == ClauseKind.Join || c == ClauseKind.On
                        || c == ClauseKind.Where || c == ClauseKind.GroupBy || c == ClauseKind.Having || c == ClauseKind.OrderBy)
                    {
                        SetClause(ref f, ClauseKind.For);
                    }

                    break;
                case Keyword.UNION:
                case Keyword.EXCEPT:
                case Keyword.INTERSECT:
                    if (QueryTailOk(c)) SetClause(ref f, ClauseKind.StatementStart);
                    break;
                case Keyword.UPDATE:
                    if (atStart) SetClause(ref f, ClauseKind.UpdateTarget);
                    else if (c == ClauseKind.MergeAction) f.Sub = 1;
                    break;
                case Keyword.INSERT:
                    if (atStart) SetClause(ref f, ClauseKind.InsertTarget);
                    else if (c == ClauseKind.MergeAction) f.Sub = 2;
                    break;
                case Keyword.DELETE:
                    if (atStart) SetClause(ref f, ClauseKind.DeleteTarget);
                    break;
                case Keyword.MERGE:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.MergeTarget);
                        f.IsMerge = true;
                    }

                    break;
                case Keyword.SET:
                    if (atStart) SetClause(ref f, ClauseKind.SetStatement);
                    else if (c == ClauseKind.UpdateTarget || c == ClauseKind.MergeAction) SetClause(ref f, ClauseKind.Set);
                    break;
                case Keyword.OUTPUT:
                    if (c == ClauseKind.UpdateTarget || c == ClauseKind.Set || c == ClauseKind.InsertTarget || c == ClauseKind.Values
                        || c == ClauseKind.DeleteTarget || c == ClauseKind.From || c == ClauseKind.Join || c == ClauseKind.On
                        || c == ClauseKind.Where || c == ClauseKind.MergeAction)
                    {
                        SetClause(ref f, ClauseKind.Output);
                    }

                    break;
                case Keyword.VALUES:
                    if (c == ClauseKind.InsertTarget || c == ClauseKind.MergeAction)
                    {
                        SetClause(ref f, ClauseKind.Values);
                    }
                    else if (c == ClauseKind.StatementStart && f.Prev == -1 && f.Kind == FrameKind.Subquery)
                    {
                        SetClause(ref f, ClauseKind.Values);
                    }

                    break;
                case Keyword.USING:
                    if (f.IsMerge && c == ClauseKind.MergeTarget)
                    {
                        int s = f.SrcStart;
                        int e = f.SrcEnd;
                        SetClause(ref f, ClauseKind.Using);
                        f.TgtStart = s;
                        f.TgtEnd = e;
                    }

                    break;
                case Keyword.WHEN:
                    if (f.IsMerge && f.CaseDepth == 0) SetClause(ref f, ClauseKind.MergeWhen);
                    break;
                case Keyword.THEN:
                    if (f.IsMerge && c == ClauseKind.MergeWhen && f.CaseDepth == 0) SetClause(ref f, ClauseKind.MergeAction);
                    break;
                case Keyword.DECLARE:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.Declare);
                        f.Sub = 1;
                    }

                    break;
                case Keyword.EXEC:
                case Keyword.EXECUTE:
                    if (atStart || c == ClauseKind.InsertTarget)
                    {
                        SetClause(ref f, ClauseKind.Exec);
                        f.TgtStart = -1;
                        f.TgtEnd = -1;
                    }

                    break;
                case Keyword.USE:
                    if (atStart) SetClause(ref f, ClauseKind.Use);
                    break;
                case Keyword.IF:
                case Keyword.WHILE:
                    if (atStart) SetClause(ref f, ClauseKind.Condition);
                    break;
                case Keyword.RETURN:
                    if (atStart) SetClause(ref f, ClauseKind.Return);
                    break;
                case Keyword.PRINT:
                case Keyword.THROW:
                case Keyword.RAISERROR:
                    if (atStart) SetClause(ref f, ClauseKind.Print);
                    break;
                case Keyword.CREATE:
                case Keyword.ALTER:
                case Keyword.DROP:
                case Keyword.TRUNCATE:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.Ddl);
                        f.DdlVerb = kw == Keyword.CREATE ? SubState.DdlCreate
                            : kw == Keyword.ALTER ? SubState.DdlAlter
                            : kw == Keyword.DROP ? SubState.DdlDrop : SubState.DdlTruncate;
                        f.DdlObj = 0;
                        f.DdlName = false;
                    }

                    break;
                case Keyword.ENABLE:
                case Keyword.DISABLE:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.Ddl);
                        f.DdlVerb = SubState.DdlToggle;
                        f.DdlObj = 0;
                        f.DdlName = false;
                    }

                    break;
                case Keyword.BACKUP:
                case Keyword.RESTORE:
                case Keyword.DBCC:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.Ddl);
                        f.DdlVerb = SubState.DdlAdmin;
                        f.DdlObj = kw == Keyword.BACKUP ? SubState.ObjBackup : kw == Keyword.RESTORE ? SubState.ObjRestore : SubState.ObjDbcc;
                        f.DdlName = false;
                    }

                    break;
                case Keyword.BULK:
                    if (atStart)
                    {
                        SetClause(ref f, ClauseKind.InsertTarget);
                        f.Sub = SubState.BulkInsert;
                    }

                    break;
                case Keyword.STATISTICS:
                    if (c == ClauseKind.UpdateTarget && !f.SourceRead && PrevKeyword(in f) == Keyword.UPDATE) f.Sub = SubState.StatsUpdate;
                    break;
                case Keyword.TOP:
                    if (c == ClauseKind.Select) f.TopState = 1;
                    break;
                case Keyword.RETURNS:
                    if (c == ClauseKind.Ddl && f.DdlObj == SubState.ObjFunction)
                    {
                        f.Ds = 1;
                        f.Sub = 7;
                    }

                    break;
                case Keyword.AS:
                    if (c == ClauseKind.Ddl && f.DdlName && (f.DdlObj == SubState.ObjView || f.DdlObj == SubState.ObjProc
                        || f.DdlObj == SubState.ObjFunction || f.DdlObj == SubState.ObjTrigger))
                    {
                        bool afterVariable = f.Prev >= 0 && _tokens[f.Prev].Kind == TokenKind.Variable;
                        if (!afterVariable)
                        {
                            SetClause(ref f, ClauseKind.StatementStart);
                            f.ResetPrev = true;
                        }
                    }
                    else if (c == ClauseKind.StatementStart && f.Sub == SubState.CteAfterName)
                    {
                        f.Sub = SubState.CteAfterAs;
                    }
                    else if (c == ClauseKind.Exec && f.Sub == 0)
                    {
                        f.Sub = 5;
                    }

                    break;
                case Keyword.WITH:
                    if (atStart && f.Sub != SubState.CteDone) f.Sub = SubState.CteName;
                    break;
                case Keyword.TABLE:
                case Keyword.VIEW:
                case Keyword.PROC:
                case Keyword.PROCEDURE:
                case Keyword.FUNCTION:
                case Keyword.TRIGGER:
                case Keyword.SYNONYM:
                case Keyword.SEQUENCE:
                case Keyword.TYPE:
                case Keyword.DATABASE:
                case Keyword.INDEX:
                case Keyword.SCHEMA:
                    if (c == ClauseKind.Ddl && f.DdlObj == 0) f.DdlObj = ObjectCode(kw);
                    break;
            }
        }

        private static byte ObjectCode(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.TABLE: return SubState.ObjTable;
                case Keyword.VIEW: return SubState.ObjView;
                case Keyword.PROC:
                case Keyword.PROCEDURE: return SubState.ObjProc;
                case Keyword.FUNCTION: return SubState.ObjFunction;
                case Keyword.TRIGGER: return SubState.ObjTrigger;
                case Keyword.SYNONYM: return SubState.ObjSynonym;
                case Keyword.SEQUENCE: return SubState.ObjSequence;
                case Keyword.TYPE: return SubState.ObjType;
                case Keyword.DATABASE: return SubState.ObjDatabase;
                case Keyword.INDEX: return SubState.ObjIndex;
                default: return SubState.ObjSchema;
            }
        }

        private static bool IsRoleKeyword(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.APPLY:
                case Keyword.PARTITION:
                case Keyword.OFFSET:
                case Keyword.WINDOW:
                case Keyword.MATCHED:
                case Keyword.READONLY:
                case Keyword.OUT:
                case Keyword.PERCENT:
                case Keyword.TIES:
                case Keyword.RETURNS:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsRowsetFunction(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.OPENQUERY:
                case Keyword.OPENROWSET:
                case Keyword.OPENDATASOURCE:
                case Keyword.OPENXML:
                case Keyword.CONTAINSTABLE:
                case Keyword.FREETEXTTABLE:
                case Keyword.SEMANTICKEYPHRASETABLE:
                case Keyword.SEMANTICSIMILARITYDETAILSTABLE:
                case Keyword.SEMANTICSIMILARITYTABLE:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsNameWord(in Token t, Keyword kw)
        {
            if (kw == Keyword.None) return true;
            if (IsRowsetFunction(kw)) return true;
            return (t.Flags & TokenFlags.Reserved) == 0 && !IsRoleKeyword(kw);
        }

        private static bool IsNameToken(in Token t, Keyword kw)
        {
            return t.Kind == TokenKind.QuotedIdentifier || (t.Kind == TokenKind.Word && IsNameWord(in t, kw));
        }

        private void OnToken(ref Frame f, int k, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            if (f.Kind == FrameKind.DefList)
            {
                DefToken(ref f, in t, kw);
                return;
            }

            if (!IsQuery(f.Kind)) return;

            switch (f.Clause)
            {
                case ClauseKind.StatementStart:
                    if (f.Sub == SubState.CteName && IsNameToken(in t, kw)) f.Sub = SubState.CteAfterName;
                    else if (f.Sub == SubState.CteDone && kind == TokenKind.Comma) f.Sub = SubState.CteName;
                    break;
                case ClauseKind.From:
                case ClauseKind.Join:
                    if (kind == TokenKind.Comma)
                    {
                        SetClause(ref f, ClauseKind.From);
                    }
                    else
                    {
                        SourceName(ref f, k, in t, kw);
                    }

                    break;
                case ClauseKind.On:
                    if (kind == TokenKind.Comma) SetClause(ref f, ClauseKind.From);
                    break;
                case ClauseKind.Using:
                case ClauseKind.MergeTarget:
                case ClauseKind.UpdateTarget:
                case ClauseKind.DeleteTarget:
                case ClauseKind.InsertTarget:
                    SourceName(ref f, k, in t, kw);
                    break;
                case ClauseKind.Into:
                    SourceName(ref f, k, in t, kw);
                    break;
                case ClauseKind.Declare:
                    DeclareToken(ref f, in t, kw);
                    break;
                case ClauseKind.Exec:
                    ExecToken(ref f, k, in t, kw);
                    break;
                case ClauseKind.Ddl:
                    DdlToken(ref f, k, in t, kw);
                    break;
            }
        }

        private void SourceName(ref Frame f, int k, in Token t, Keyword kw)
        {
            bool name = t.Kind == TokenKind.Variable || IsNameToken(in t, kw);
            if (!name) return;
            if (!f.SourceRead)
            {
                f.SourceRead = true;
                f.SrcStart = k;
                f.SrcEnd = k;
            }
            else if (f.Prev >= 0 && _tokens[f.Prev].Kind == TokenKind.Dot)
            {
                f.SrcEnd = k;
            }
        }

        private static void DeclareToken(ref Frame f, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            switch (f.Sub)
            {
                case 1:
                    if (kind == TokenKind.Variable || kind == TokenKind.QuotedIdentifier || kind == TokenKind.Word) f.Sub = 2;
                    break;
                case 2:
                    if (kw == Keyword.AS) break;
                    if (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier) f.Sub = 3;
                    break;
                case 3:
                    if (kind == TokenKind.Comma) f.Sub = 1;
                    else if (kind == TokenKind.Equals) f.Sub = 4;
                    break;
                case 4:
                    if (kind == TokenKind.Comma) f.Sub = 1;
                    break;
            }
        }

        private void ExecToken(ref Frame f, int k, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            switch (f.Sub)
            {
                case 0:
                    if (kind == TokenKind.Variable)
                    {
                        f.Sub = 1;
                    }
                    else if (IsNameToken(in t, kw))
                    {
                        f.Sub = 3;
                        f.TgtStart = k;
                        f.TgtEnd = k;
                        f.ArgState = 0;
                    }

                    break;
                case 1:
                    if (kind == TokenKind.Equals) f.Sub = 2;
                    break;
                case 2:
                    if (kind == TokenKind.Variable)
                    {
                        f.Sub = 3;
                        f.TgtStart = -1;
                        f.TgtEnd = -1;
                        f.ArgState = 0;
                    }
                    else if (IsNameToken(in t, kw))
                    {
                        f.Sub = 3;
                        f.TgtStart = k;
                        f.TgtEnd = k;
                        f.ArgState = 0;
                    }

                    break;
                case 3:
                    ExecArgToken(ref f, k, in t, kw);
                    break;
                case 5:
                    f.Sub = 6;
                    break;
            }
        }

        private void ExecArgToken(ref Frame f, int k, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            if (f.ArgState == 0 && f.TgtStart >= 0)
            {
                bool prevDot = f.Prev >= 0 && _tokens[f.Prev].Kind == TokenKind.Dot;
                if (kind == TokenKind.Dot) return;
                if (prevDot && (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier))
                {
                    f.TgtEnd = k;
                    return;
                }
            }

            switch (f.ArgState)
            {
                case 0:
                    if (kind == TokenKind.Comma) break;
                    f.ArgState = (byte)(kind == TokenKind.Variable ? 1 : 3);
                    break;
                case 1:
                    if (kind == TokenKind.Equals) f.ArgState = 2;
                    else if (kind == TokenKind.Comma) f.ArgState = 0;
                    else f.ArgState = 3;
                    break;
                case 2:
                    f.ArgState = (byte)(kind == TokenKind.Comma ? 0 : 3);
                    break;
                case 3:
                    if (kind == TokenKind.Comma) f.ArgState = 0;
                    else if (kw == Keyword.OUTPUT || kw == Keyword.OUT) f.ArgState = 4;
                    break;
                case 4:
                    if (kind == TokenKind.Comma) f.ArgState = 0;
                    break;
            }
        }

        private void DdlToken(ref Frame f, int k, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            if (f.DdlObj == 0) return;
            if (f.DdlVerb == SubState.DdlToggle)
            {
                ToggleToken(ref f, in t, kw);
                return;
            }

            if (f.DdlVerb == SubState.DdlAdmin)
            {
                AdminToken(ref f, in t, kw);
                return;
            }

            if (f.DdlObj == SubState.ObjIndex && f.Sub >= 2)
            {
                if (f.DdlVerb == SubState.DdlAlter && f.Sub == 3 && !(f.Prev >= 0 && _tokens[f.Prev].Kind == TokenKind.Dot))
                {
                    // ALTER INDEX x ON t <action>
                    switch (kw)
                    {
                        case Keyword.REBUILD:
                            f.Sub = SubState.IdxRebuild;
                            return;
                        case Keyword.REORGANIZE:
                            f.Sub = SubState.IdxReorganize;
                            return;
                        case Keyword.DISABLE:
                        case Keyword.SET:
                        case Keyword.RESUME:
                        case Keyword.PAUSE:
                        case Keyword.ABORT:
                            f.Sub = SubState.IdxOther;
                            return;
                    }
                }

                if (f.Sub > 3) return;

                // CREATE/ALTER INDEX x ON <table>: remember the table for the column list.
                if (IsNameToken(in t, kw) || t.Kind == TokenKind.Variable)
                {
                    if (f.Sub == 2)
                    {
                        f.Sub = 3;
                        f.TgtStart = k;
                        f.TgtEnd = k;
                    }
                    else if (f.Prev >= 0 && _tokens[f.Prev].Kind == TokenKind.Dot)
                    {
                        f.TgtEnd = k;
                    }
                }

                return;
            }

            if (kind == TokenKind.Comma && f.DdlVerb == SubState.DdlDrop)
            {
                f.DdlName = false;
                return;
            }

            if (!f.DdlName)
            {
                if (IsNameToken(in t, kw) || (kw == Keyword.ALL && f.DdlObj == SubState.ObjIndex && f.DdlVerb == SubState.DdlAlter)) f.DdlName = true;
                return;
            }

            if (f.DdlObj != SubState.ObjProc && f.DdlObj != SubState.ObjFunction) return;
            if (kw == Keyword.AS || kw == Keyword.RETURNS) return;
            if (kind == TokenKind.Comma)
            {
                f.Ds = 0;
            }
            else if (kind == TokenKind.Variable)
            {
                if (f.Ds == 0) f.Ds = 1;
                else if (f.Ds == 1 && f.Sub == 7) f.Ds = 3;
            }
            else if ((kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier) && f.Ds == 1)
            {
                f.Ds = 2;
            }
        }

        // ENABLE|DISABLE TRIGGER {ALL | name [, ...]} ON {object | DATABASE | ALL SERVER}
        // Sub: 0 name expected, 1 name read, 2 after ON, 3 object read, 4 after ON ALL, 5 done.
        private static void ToggleToken(ref Frame f, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            switch (f.Sub)
            {
                case 0:
                case 1:
                    if (kind == TokenKind.Comma) f.Sub = 0;
                    else if (kw == Keyword.ALL || IsNameToken(in t, kw)) f.Sub = 1;
                    break;
                case 2:
                    if (kw == Keyword.DATABASE) f.Sub = 5;
                    else if (kw == Keyword.ALL) f.Sub = 4;
                    else if (kind == TokenKind.Variable || IsNameToken(in t, kw)) f.Sub = 3;
                    break;
                case 4:
                    if (kw == Keyword.SERVER) f.Sub = 5;
                    break;
            }
        }

        // BACKUP|RESTORE {DATABASE|LOG} name {TO|FROM} {DISK|URL} = 'x' [, ...] WITH opt [, ...]; DBCC command (...)
        private static void AdminToken(ref Frame f, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            if (f.DdlObj == SubState.ObjDbcc)
            {
                if (f.Sub == 0 && (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier)) f.Sub = 1;
                return;
            }

            if (f.Sub < SubState.AdmOptions && kw == Keyword.WITH)
            {
                f.Sub = SubState.AdmOptions;
                return;
            }

            switch (f.Sub)
            {
                case SubState.AdmVerb:
                    if (kw == Keyword.DATABASE || kw == Keyword.LOG) f.Sub = SubState.AdmName;
                    else if (f.DdlObj == SubState.ObjRestore
                        && (kw == Keyword.FILELISTONLY || kw == Keyword.HEADERONLY || kw == Keyword.VERIFYONLY || kw == Keyword.LABELONLY))
                    {
                        f.Sub = SubState.AdmAfterName;
                    }

                    break;
                case SubState.AdmName:
                    if (kind == TokenKind.Variable || IsNameToken(in t, kw)) f.Sub = SubState.AdmAfterName;
                    break;
                case SubState.AdmAfterName:
                    if (kw == Keyword.TO || kw == Keyword.FROM) f.Sub = SubState.AdmDevice;
                    break;
                case SubState.AdmDevice:
                    if (kind != TokenKind.Comma) f.Sub = SubState.AdmDeviceDone;
                    break;
                case SubState.AdmDeviceDone:
                    if (kind == TokenKind.Comma || kw == Keyword.TO || kw == Keyword.FROM) f.Sub = SubState.AdmDevice;
                    break;
            }
        }

        private static void DefToken(ref Frame f, in Token t, Keyword kw)
        {
            TokenKind kind = t.Kind;
            if (kind == TokenKind.Comma)
            {
                f.Ds = 0;
                return;
            }

            if (f.Ds == 0)
            {
                if (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier || kind == TokenKind.Variable)
                {
                    bool constraint = kw == Keyword.CONSTRAINT || kw == Keyword.PRIMARY || kw == Keyword.UNIQUE
                        || kw == Keyword.FOREIGN || kw == Keyword.CHECK || kw == Keyword.INDEX;
                    f.Ds = (byte)(constraint ? 2 : 1);
                }
            }
            else if (f.Ds == 1)
            {
                if (kind == TokenKind.Word || kind == TokenKind.QuotedIdentifier) f.Ds = 2;
            }
        }

        // ---------------------------------------------------------------- frames

        private static bool IsFunctionLike(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.CAST:
                case Keyword.CONVERT:
                case Keyword.TRY_CAST:
                case Keyword.TRY_CONVERT:
                case Keyword.COALESCE:
                case Keyword.NULLIF:
                case Keyword.LEFT:
                case Keyword.RIGHT:
                    return true;
                default:
                    return false;
            }
        }

        private void PushFrame(int k)
        {
            ref Frame f = ref _frames[_depth];
            if (_depth + 1 >= _frames.Length || _depth + 1 >= Capacity)
            {
                _overflow = 1;
                f.Prev2 = f.Prev;
                f.Prev = k;
                return;
            }

            Frame child = ChooseChild(ref f, k);
            f.Prev2 = f.Prev;
            f.Prev = k;
            _depth++;
            _frames[_depth] = child;
        }

        private ClauseKind ExprClause(in Frame f)
        {
            if (IsQuery(f.Kind))
            {
                switch (f.Clause)
                {
                    case ClauseKind.Select:
                    case ClauseKind.Where:
                    case ClauseKind.Having:
                    case ClauseKind.OrderBy:
                    case ClauseKind.On:
                    case ClauseKind.Set:
                    case ClauseKind.Output:
                    case ClauseKind.MergeWhen:
                    case ClauseKind.Condition:
                    case ClauseKind.Return:
                    case ClauseKind.Print:
                    case ClauseKind.SetStatement:
                    case ClauseKind.GroupBy:
                    case ClauseKind.Declare:
                        return f.Clause;
                    default:
                        return ClauseKind.Expression;
                }
            }

            return f.Clause == ClauseKind.Values || f.Clause == ClauseKind.InsertColumns ? ClauseKind.Expression : f.Clause;
        }

        private Frame ChooseChild(ref Frame f, int k)
        {
            int p = f.Prev;
            TokenKind pt = p >= 0 ? _tokens[p].Kind : TokenKind.None;
            Keyword pk = pt == TokenKind.Word ? _tokens[p].Keyword : Keyword.None;
            ClauseKind c = f.Clause;

            if (pk == Keyword.OVER) return Frame.Create(FrameKind.Over, ClauseKind.Over, k);
            if (f.Kind == FrameKind.DefList || f.Kind == FrameKind.Opaque || f.Kind == FrameKind.InsertColumnList || f.Kind == FrameKind.IndexOptions)
            {
                return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
            }

            if (IsQuery(f.Kind))
            {
                if (f.TopState == 1)
                {
                    f.TopState = 3;
                    Frame top = Frame.Create(FrameKind.FunctionArgs, c, k);
                    top.IsTop = true;
                    return top;
                }

                if (c == ClauseKind.Values && (pk == Keyword.VALUES || pt == TokenKind.Comma))
                {
                    return Frame.Create(FrameKind.ValuesList, ClauseKind.Values, k);
                }

                if (c == ClauseKind.Ddl)
                {
                    if (f.DdlObj == SubState.ObjIndex && f.DdlVerb == SubState.DdlAlter && pk == Keyword.WITH
                        && (f.Sub == SubState.IdxRebuild || f.Sub == SubState.IdxReorganize))
                    {
                        Frame opts = Frame.Create(FrameKind.IndexOptions, ClauseKind.Expression, k);
                        opts.Ds = f.Sub == SubState.IdxRebuild ? (byte)1 : (byte)2;
                        return opts;
                    }

                    if (f.DdlObj == SubState.ObjIndex && f.Sub == 3 && IsNamePart(p))
                    {
                        Frame ic = Frame.Create(FrameKind.InsertColumnList, ClauseKind.InsertColumns, k);
                        ic.TgtStart = f.TgtStart;
                        ic.TgtEnd = f.TgtEnd;
                        return ic;
                    }

                    if (f.DdlName && (f.DdlObj == SubState.ObjTable || f.DdlObj == SubState.ObjType))
                    {
                        return Frame.Create(FrameKind.DefList, c, k);
                    }

                    if (f.DdlName && f.DdlObj == SubState.ObjFunction && (f.Ds == 3 || pk == Keyword.TABLE))
                    {
                        return Frame.Create(FrameKind.DefList, c, k);
                    }

                    if (f.DdlName && (f.DdlObj == SubState.ObjFunction || f.DdlObj == SubState.ObjProc) && f.Ds == 0 && IsNamePart(p))
                    {
                        Frame ps = Frame.Create(FrameKind.DefList, c, k);
                        ps.IsParams = true;
                        return ps;
                    }

                    return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
                }

                if (c == ClauseKind.Declare)
                {
                    if (f.Sub == 3 && pk == Keyword.TABLE) return Frame.Create(FrameKind.DefList, c, k);
                    if (f.Sub == 2 || f.Sub == 3) return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
                }

                if ((c == ClauseKind.InsertTarget && f.SourceRead && (IsNamePart(p) || (p >= 0 && _tokens[p].Kind == TokenKind.Variable))) || (c == ClauseKind.MergeAction && pk == Keyword.INSERT))
                {
                    Frame ic = Frame.Create(FrameKind.InsertColumnList, ClauseKind.InsertColumns, k);
                    if (c == ClauseKind.InsertTarget)
                    {
                        ic.TgtStart = f.SrcStart;
                        ic.TgtEnd = f.SrcEnd;
                    }
                    else
                    {
                        ic.TgtStart = f.TgtStart;
                        ic.TgtEnd = f.TgtEnd;
                    }

                    return ic;
                }

                if (IsSourceClause(c) && !f.SourceRead) return Frame.Create(FrameKind.Subquery, ClauseKind.StatementStart, k);
                if ((c == ClauseKind.From || c == ClauseKind.Join) && pk == Keyword.WITH)
                {
                    bool afterCall = f.Prev2 >= 0 && _tokens[f.Prev2].Kind == TokenKind.CloseParen;
                    return afterCall ? Frame.Create(FrameKind.DefList, c, k) : Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
                }

                if (c == ClauseKind.StatementStart && f.Sub == SubState.CteAfterName)
                {
                    return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
                }

                if (c == ClauseKind.StatementStart && f.Sub == SubState.CteAfterAs)
                {
                    return Frame.Create(FrameKind.Subquery, ClauseKind.StatementStart, k);
                }

                if (pk == Keyword.PIVOT || pk == Keyword.UNPIVOT || pk == Keyword.OPTION || pk == Keyword.FOR
                    || pk == Keyword.TABLESAMPLE || c == ClauseKind.Option || c == ClauseKind.For)
                {
                    return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
                }
            }

            if ((f.IsCast && f.AsSeen) || (f.IsConvert && f.Prev2 < 0 && pt == TokenKind.Word))
            {
                return Frame.Create(FrameKind.Opaque, ClauseKind.Expression, k);
            }

            ClauseKind inner = ExprClause(in f);
            if (pt == TokenKind.Word)
            {
                bool reserved = (_tokens[p].Flags & TokenFlags.Reserved) != 0;
                if (pk == Keyword.None || IsFunctionLike(pk) || !reserved || IsRowsetFunction(pk))
                {
                    Frame fa = Frame.Create(FrameKind.FunctionArgs, inner, k);
                    fa.IsCast = pk == Keyword.CAST || pk == Keyword.TRY_CAST;
                    fa.IsConvert = pk == Keyword.CONVERT || pk == Keyword.TRY_CONVERT;
                    fa.FuncTok = p;
                    return fa;
                }
            }
            else if (pt == TokenKind.QuotedIdentifier)
            {
                return Frame.Create(FrameKind.FunctionArgs, inner, k);
            }

            return Frame.Create(FrameKind.Expression, inner, k);
        }

        private bool IsNamePart(int p)
        {
            if (p < 0) return false;
            ref readonly Token t = ref _tokens[p];
            if (t.Kind == TokenKind.QuotedIdentifier) return true;
            return t.Kind == TokenKind.Word && IsNameWord(in t, t.Keyword);
        }

        private void PopFrame(int k)
        {
            if (_depth == 0)
            {
                ref Frame r = ref _frames[0];
                r.Prev2 = r.Prev;
                r.Prev = k;
                return;
            }

            FrameKind poppedKind = _frames[_depth].Kind;
            _depth--;
            ref Frame f = ref _frames[_depth];
            if (f.TopState == 3) f.TopState = 2;
            if (IsQuery(f.Kind))
            {
                ClauseKind c = f.Clause;
                if (c == ClauseKind.StatementStart && f.Sub == SubState.CteAfterAs)
                {
                    f.Sub = SubState.CteDone;
                }
                else if (IsSourceClause(c) && !f.SourceRead && poppedKind == FrameKind.Subquery)
                {
                    f.SourceRead = true;
                    f.SrcStart = -1;
                    f.SrcEnd = -1;
                }
                else if (c == ClauseKind.Exec)
                {
                    if (f.Sub == 3 && (f.ArgState == 0 || f.ArgState == 2)) f.ArgState = 3;
                    else if (f.Sub == 0) f.Sub = 6;
                }
            }

            f.Prev2 = f.Prev;
            f.Prev = k;
        }
    }
}
