using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;

namespace SsmsIntelis.Core.Analysis
{
    /// <summary>Outcome of the position rules (R0b..R13) before the word and qualifier rules are applied.</summary>
    internal struct Pos
    {
        public ContextKind Kind;
        public CandidateKinds Allowed;
        public Keyword[]? Keywords;
        public bool VarOk;
        public bool ArgName;
        public ClauseKind ClauseOverride;
    }

    /// <summary>Maps the frame at the caret to a position (context-analyzer.md sections 6 to 8).</summary>
    internal static class PositionDecider
    {
        private const CandidateKinds Common = CandidateKinds.Columns | CandidateKinds.Aliases | CandidateKinds.Variables
            | CandidateKinds.SystemVariables | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords;

        private const CandidateKinds SelectSet = Common | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions;
        private const CandidateKinds WhereSet = Common;
        private const CandidateKinds HavingSet = Common | CandidateKinds.AggregateFunctions;
        private const CandidateKinds OverSet = CandidateKinds.Columns | CandidateKinds.Aliases | CandidateKinds.Variables
            | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords;

        private const CandidateKinds NoColsSet = CandidateKinds.Variables | CandidateKinds.SystemVariables
            | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords;

        private const CandidateKinds GroupBySet = CandidateKinds.Columns | CandidateKinds.Aliases | CandidateKinds.Variables
            | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords;

        private const CandidateKinds JoinOnSet = CandidateKinds.JoinConditions | CandidateKinds.Columns | CandidateKinds.Aliases
            | CandidateKinds.Variables | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords;

        private const CandidateKinds Tbl = CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Synonyms | CandidateKinds.TempTables
            | CandidateKinds.TableVariables | CandidateKinds.Ctes | CandidateKinds.Schemas | CandidateKinds.Databases;

        private const CandidateKinds FromSet = Tbl | CandidateKinds.TableFunctions | CandidateKinds.RowsetFunctions;
        private const CandidateKinds ApplySet = CandidateKinds.TableFunctions | CandidateKinds.RowsetFunctions | CandidateKinds.Schemas;
        private const CandidateKinds ExecTargetSet = CandidateKinds.Procedures | CandidateKinds.Synonyms | CandidateKinds.Schemas
            | CandidateKinds.Databases | CandidateKinds.Variables;

        private static Pos None => default;

        private static Pos Make(ContextKind kind, CandidateKinds allowed, Keyword[]? keywords)
        {
            Pos p = default;
            p.Kind = kind;
            p.Allowed = allowed;
            p.Keywords = keywords;
            return p;
        }

        private static Pos Kw(Keyword[] keywords) => Make(ContextKind.Keyword, CandidateKinds.Keywords, keywords);

        /// <summary>Computes the position for the innermost frame.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="f">Innermost frame at the caret.</param>
        public static Pos Compute(TokenBuffer tokens, in Frame f)
        {
            int p = f.Prev;
            TokenKind pt = p >= 0 ? tokens[p].Kind : TokenKind.None;
            Keyword pk = pt == TokenKind.Word ? tokens[p].Keyword : Keyword.None;

            switch (f.Kind)
            {
                case FrameKind.Opaque:
                    return None;
                case FrameKind.ValuesList:
                {
                    Pos v = default;
                    v.VarOk = true;
                    return v;
                }

                case FrameKind.InsertColumnList:
                    return p < 0 || pt == TokenKind.Comma ? Make(ContextKind.InsertColumns, CandidateKinds.Columns, null) : None;
                case FrameKind.DefList:
                    if (pk == Keyword.REFERENCES) return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Schemas, null);
                    if (f.Ds == 1)
                    {
                        CandidateKinds dt = CandidateKinds.DataTypes | (f.IsParams ? CandidateKinds.TableTypes : CandidateKinds.None);
                        return Make(ContextKind.DataType, dt, null);
                    }

                    return None;
                case FrameKind.IndexOptions:
                    return p < 0 || pt == TokenKind.Comma ? Kw(f.Ds == 1 ? KeywordSets.RebuildOptions : KeywordSets.ReorganizeOptions) : None;
                case FrameKind.Over:
                    return OverPos(tokens, in f, pk);
                case FrameKind.FunctionArgs:
                case FrameKind.Expression:
                    return Expr(tokens, in f, f.Clause, false);
            }

            if (pk == Keyword.REFERENCES) return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Schemas, null);
            if (pk == Keyword.GROUP || pk == Keyword.ORDER) return Kw(KeywordSets.By);

            switch (f.Clause)
            {
                case ClauseKind.StatementStart:
                    return StartPos(in f, pk);
                case ClauseKind.Select:
                    if (pk == Keyword.AS) return None;
                    if (f.TopState == 1) return Make(ContextKind.ColumnRef, NoColsSet, KeywordSets.ExprStart);
                    return Expr(tokens, in f, ClauseKind.Select, f.TopState == 2);
                case ClauseKind.Into:
                    return IntoPos(in f, pt);
                case ClauseKind.From:
                case ClauseKind.Join:
                case ClauseKind.Using:
                case ClauseKind.MergeTarget:
                case ClauseKind.UpdateTarget:
                case ClauseKind.DeleteTarget:
                case ClauseKind.InsertTarget:
                    return SourcePos(tokens, in f, pt, pk);
                case ClauseKind.On:
                    if (pk == Keyword.ON || pk == Keyword.AND) return Make(ContextKind.JoinOn, JoinOnSet, KeywordSets.ExprStart);
                    if (IsJoinWord(pk)) return JoinWordPos(tokens, in f, pk);
                    return Expr(tokens, in f, ClauseKind.On, false);
                case ClauseKind.GroupBy:
                    if (pk == Keyword.BY) return Make(ContextKind.GroupBy, GroupBySet | CandidateKinds.GroupByAll, KeywordSets.ExprStart);
                    if (pt == TokenKind.Comma) return Make(ContextKind.GroupBy, GroupBySet, KeywordSets.ExprStart);
                    return Expr(tokens, in f, ClauseKind.GroupBy, false);
                case ClauseKind.Where:
                case ClauseKind.Having:
                case ClauseKind.OrderBy:
                case ClauseKind.Output:
                case ClauseKind.Set:
                case ClauseKind.Condition:
                case ClauseKind.Return:
                case ClauseKind.Print:
                case ClauseKind.Expression:
                    return Expr(tokens, in f, f.Clause, false);
                case ClauseKind.SetStatement:
                    return SetStatementPos(tokens, in f, pk);
                case ClauseKind.MergeWhen:
                    if (pk == Keyword.WHEN) return Kw(KeywordSets.MergeWhenStart);
                    if (pk == Keyword.NOT) return Kw(KeywordSets.AfterNot);
                    if (pk == Keyword.MATCHED) return Kw(KeywordSets.AfterMatched);
                    if (pk == Keyword.BY) return Kw(KeywordSets.AfterMatchedBy);
                    if (pk == Keyword.TARGET || pk == Keyword.SOURCE) return Kw(KeywordSets.AfterMatchedByX);
                    return Expr(tokens, in f, ClauseKind.MergeWhen, false);
                case ClauseKind.MergeAction:
                    if (pk == Keyword.THEN) return Kw(KeywordSets.MergeAction);
                    if (f.Sub == 1 && pk == Keyword.UPDATE) return Kw(KeywordSets.AfterUpdateTarget);
                    if (f.Sub == 2 && pk == Keyword.INSERT) return Kw(KeywordSets.ThenInsert);
                    return None;
                case ClauseKind.Declare:
                    return DeclarePos(tokens, in f, pt);
                case ClauseKind.Exec:
                    return ExecPos(in f, pt);
                case ClauseKind.Use:
                    return pk == Keyword.USE ? Make(ContextKind.Database, CandidateKinds.Databases, null) : None;
                case ClauseKind.Ddl:
                    return DdlPos(in f, pt, pk);
                default:
                    return None;
            }
        }

        private static Pos StartPos(in Frame f, Keyword pk)
        {
            switch (f.Sub)
            {
                case SubState.CteName:
                case SubState.CteAfterAs:
                    return None;
                case SubState.CteAfterName:
                    return Kw(KeywordSets.CteAfterName);
                case SubState.CteDone:
                    return Kw(KeywordSets.CteDone);
            }

            if (pk == Keyword.UNION || pk == Keyword.EXCEPT || pk == Keyword.INTERSECT || pk == Keyword.ALL) return Kw(KeywordSets.UnionNext);
            if (f.Prev < 0) return Kw(f.Kind == FrameKind.Subquery ? KeywordSets.SubqueryStart : KeywordSets.StatementStart);
            if (f.Prev2 < 0 && f.Kind == FrameKind.Statement)
            {
                switch (pk)
                {
                    case Keyword.SEND: return Kw(KeywordSets.OnOnly);
                    case Keyword.GET:
                    case Keyword.MOVE: return Kw(KeywordSets.ConversationOnly);
                }
            }

            return None;
        }

        private static Pos IntoPos(in Frame f, TokenKind pt)
        {
            bool expecting = !f.SourceRead || pt == TokenKind.Dot;
            if (f.Sub == 1) return expecting ? None : Kw(KeywordSets.IntoDone);
            if (f.Sub == 2 && expecting)
            {
                return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.TempTables | CandidateKinds.TableVariables | CandidateKinds.Schemas | CandidateKinds.Databases, null);
            }

            return None;
        }

        private static bool IsJoinWord(Keyword pk)
        {
            return pk == Keyword.INNER || pk == Keyword.LEFT || pk == Keyword.RIGHT || pk == Keyword.FULL || pk == Keyword.CROSS || pk == Keyword.OUTER;
        }

        private static Pos JoinWordPos(TokenBuffer tokens, in Frame f, Keyword pk)
        {
            if (pk == Keyword.CROSS) return Kw(KeywordSets.ApplyJoin);
            if (pk == Keyword.OUTER)
            {
                Keyword p2 = f.Prev2 >= 0 && tokens[f.Prev2].Kind == TokenKind.Word ? tokens[f.Prev2].Keyword : Keyword.None;
                return p2 == Keyword.LEFT || p2 == Keyword.RIGHT || p2 == Keyword.FULL ? Kw(KeywordSets.JoinOnly) : Kw(KeywordSets.ApplyJoin);
            }

            return Kw(KeywordSets.JoinOuter);
        }

        private static Pos SourcePos(TokenBuffer tokens, in Frame f, TokenKind pt, Keyword pk)
        {
            ClauseKind c = f.Clause;
            bool expecting = !f.SourceRead || pt == TokenKind.Dot;
            if (expecting)
            {
                CandidateKinds a;
                switch (c)
                {
                    case ClauseKind.From:
                    case ClauseKind.Using:
                        a = FromSet;
                        break;
                    case ClauseKind.Join:
                        a = f.Apply ? ApplySet : FromSet;
                        break;
                    default:
                        a = Tbl;
                        break;
                }

                Keyword[]? kws = null;
                if (c == ClauseKind.DeleteTarget && pk == Keyword.DELETE) kws = KeywordSets.AfterDelete;
                else if (c == ClauseKind.InsertTarget && pk == Keyword.INSERT && f.Sub != SubState.BulkInsert) kws = KeywordSets.AfterInsert;
                else if (c == ClauseKind.UpdateTarget && pk == Keyword.UPDATE) kws = KeywordSets.StatisticsOnly;
                else if (c == ClauseKind.MergeTarget && pk == Keyword.MERGE) kws = KeywordSets.AfterInsert;
                if (kws != null) a |= CandidateKinds.Keywords;
                return Make(ContextKind.ObjectRef, a, kws);
            }

            if (pk == Keyword.AS) return None;
            if ((c == ClauseKind.From || c == ClauseKind.Join) && IsJoinWord(pk)) return JoinWordPos(tokens, in f, pk);
            switch (c)
            {
                case ClauseKind.From:
                    return Kw(KeywordSets.FromSource);
                case ClauseKind.Join:
                    return Kw(f.Apply ? KeywordSets.FromSource : KeywordSets.FromSourceJoin);
                case ClauseKind.Using:
                case ClauseKind.MergeTarget:
                    return Kw(KeywordSets.MergeSource);
                case ClauseKind.UpdateTarget:
                    return Kw(f.Sub == SubState.StatsUpdate ? KeywordSets.WithOnly : KeywordSets.AfterUpdateTarget);
                case ClauseKind.DeleteTarget:
                    return Kw(KeywordSets.DeleteDone);
                default:
                    return Kw(f.Sub == SubState.BulkInsert ? KeywordSets.FromOnly : KeywordSets.InsertTargetDone);
            }
        }

        private static Pos SetStatementPos(TokenBuffer tokens, in Frame f, Keyword pk)
        {
            if (pk == Keyword.SET) return Make(ContextKind.Keyword, CandidateKinds.Keywords | CandidateKinds.Variables, KeywordSets.SetOptions);
            if (f.Prev >= 0 && f.Prev2 >= 0 && tokens[f.Prev2].Kind == TokenKind.Word && tokens[f.Prev2].Keyword == Keyword.SET
                && tokens[f.Prev].Kind == TokenKind.Word)
            {
                return Kw(KeywordSets.OnOff);
            }

            return Expr(tokens, in f, ClauseKind.SetStatement, false);
        }

        private static Pos DeclarePos(TokenBuffer tokens, in Frame f, TokenKind pt)
        {
            if (f.Sub == 2 || (f.Sub == 3 && pt == TokenKind.Dot))
            {
                return Make(ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.TableTypes | CandidateKinds.Keywords, KeywordSets.DeclareTypes);
            }

            if (f.Sub == 4) return Expr(tokens, in f, ClauseKind.Declare, false);
            return None;
        }

        private static Pos ExecPos(in Frame f, TokenKind pt)
        {
            switch (f.Sub)
            {
                case 0:
                case 2:
                    return Make(ContextKind.ExecTarget, ExecTargetSet, null);
                case 3:
                    if (pt == TokenKind.Dot && f.ArgState == 0) return Make(ContextKind.ExecTarget, ExecTargetSet, null);
                    Pos r;
                    switch (f.ArgState)
                    {
                        case 0:
                            r = Make(ContextKind.ExecArgs, CandidateKinds.Parameters | CandidateKinds.Variables | CandidateKinds.Keywords, KeywordSets.DefaultNull);
                            r.ArgName = true;
                            break;
                        case 2:
                            r = Make(ContextKind.ExecArgs, CandidateKinds.Variables | CandidateKinds.Keywords, KeywordSets.DefaultNull);
                            break;
                        case 3:
                            r = Kw(KeywordSets.OutputOut);
                            break;
                        default:
                            return None;
                    }

                    r.ClauseOverride = ClauseKind.ExecArgs;
                    return r;
                case 5:
                    return Kw(KeywordSets.ExecAs);
                default:
                    return None;
            }
        }

        private static Pos TogglePos(in Frame f, TokenKind pt, Keyword pk)
        {
            if (f.DdlObj == 0) return pk == Keyword.ENABLE || pk == Keyword.DISABLE ? Kw(KeywordSets.TriggerOnly) : None;
            switch (f.Sub)
            {
                case 0:
                    if (pk == Keyword.TRIGGER) return Make(ContextKind.ObjectRef, CandidateKinds.Triggers | CandidateKinds.Keywords, KeywordSets.AllOnly);
                    return pt == TokenKind.Comma ? Make(ContextKind.ObjectRef, CandidateKinds.Triggers, null) : None;
                case 1:
                    return pt == TokenKind.Dot ? Make(ContextKind.ObjectRef, CandidateKinds.Triggers, null) : Kw(KeywordSets.OnOnly);
                case 2:
                    return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas
                        | CandidateKinds.Databases | CandidateKinds.Keywords, KeywordSets.ToggleOnTargets);
                case 3:
                    return pt == TokenKind.Dot
                        ? Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas | CandidateKinds.Databases, null)
                        : None;
                case 4:
                    return Kw(KeywordSets.ServerOnly);
                default:
                    return None;
            }
        }

        private static Pos DdlPos(in Frame f, TokenKind pt, Keyword pk)
        {
            byte verb = f.DdlVerb;
            if (verb == SubState.DdlToggle) return TogglePos(in f, pt, pk);
            if (verb == SubState.DdlAdmin) return AdminPos(in f, pt, pk);
            if (f.DdlObj == 0)
            {
                if (pk == Keyword.OR) return Kw(KeywordSets.AfterOr);
                if (verb == SubState.DdlCreate || verb == SubState.DdlAlter)
                {
                    if (pk == Keyword.UNIQUE || pk == Keyword.CLUSTERED || pk == Keyword.NONCLUSTERED) return Kw(KeywordSets.IndexWords);
                    if (pk == Keyword.CREATE || pk == Keyword.ALTER) return Kw(KeywordSets.CreateAlterObjects);
                    return None;
                }

                if (verb == SubState.DdlDrop) return pk == Keyword.DROP ? Kw(KeywordSets.DropObjects) : None;
                return pk == Keyword.TRUNCATE ? Kw(KeywordSets.TableOnly) : None;
            }

            if (f.DdlObj == SubState.ObjIndex && (f.Sub == 2 || (f.Sub == 3 && pt == TokenKind.Dot)))
            {
                return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas | CandidateKinds.Databases, null);
            }

            if (f.DdlObj == SubState.ObjIndex && verb == SubState.DdlAlter) return AlterIndexPos(in f, pt, pk);
            if (pk == Keyword.ON) return Make(ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas, null);
            bool expecting = !f.DdlName || pt == TokenKind.Dot;
            if (expecting)
            {
                if (verb == SubState.DdlCreate) return None;
                if (f.DdlObj == SubState.ObjDatabase) return Make(ContextKind.Database, CandidateKinds.Databases, null);
                CandidateKinds a;
                switch (f.DdlObj)
                {
                    case SubState.ObjTable:
                        a = CandidateKinds.Tables | CandidateKinds.TempTables | CandidateKinds.Schemas;
                        break;
                    case SubState.ObjView:
                        a = CandidateKinds.Views | CandidateKinds.Schemas;
                        break;
                    case SubState.ObjProc:
                        a = CandidateKinds.Procedures | CandidateKinds.Schemas;
                        break;
                    case SubState.ObjFunction:
                        a = CandidateKinds.ScalarFunctions | CandidateKinds.TableFunctions | CandidateKinds.Schemas;
                        break;
                    case SubState.ObjSynonym:
                        a = CandidateKinds.Synonyms | CandidateKinds.Schemas;
                        break;
                    case SubState.ObjTrigger:
                        a = CandidateKinds.Triggers;
                        break;
                    case SubState.ObjSequence:
                    case SubState.ObjType:
                        a = CandidateKinds.Schemas;
                        break;
                    default:
                        return None;
                }

                return Make(ContextKind.ObjectRef, a, null);
            }

            switch (f.DdlObj)
            {
                case SubState.ObjProc:
                case SubState.ObjFunction:
                    if (f.Ds == 1)
                    {
                        if (f.Sub == 7) return Make(ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.Keywords, KeywordSets.TableOnly);
                        return Make(ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.TableTypes, null);
                    }

                    if (f.Ds == 3) return Kw(KeywordSets.TableOnly);
                    if (f.Ds == 2) return Kw(KeywordSets.ParamAfter);
                    return Kw(f.DdlObj == SubState.ObjFunction ? KeywordSets.FunctionHeaderAfterName : KeywordSets.HeaderAfterName);
                case SubState.ObjView:
                    return Kw(KeywordSets.HeaderAfterName);
                case SubState.ObjTable:
                    if (verb != SubState.DdlAlter) return None;
                    if (pk == Keyword.ENABLE || pk == Keyword.DISABLE) return Kw(KeywordSets.TriggerOnly);
                    if (pk == Keyword.TRIGGER) return Make(ContextKind.ObjectRef, CandidateKinds.Triggers | CandidateKinds.Keywords, KeywordSets.AllOnly);
                    return Kw(KeywordSets.AlterTableAfter);
                default:
                    return None;
            }
        }

        // ALTER INDEX {name | ALL} ON table {REBUILD | REORGANIZE | DISABLE | SET | RESUME | PAUSE | ABORT} ...
        private static Pos AlterIndexPos(in Frame f, TokenKind pt, Keyword pk)
        {
            switch (f.Sub)
            {
                case 0:
                    if (pk == Keyword.INDEX) return Kw(KeywordSets.AllOnly);
                    return f.DdlName && pt != TokenKind.Dot ? Kw(KeywordSets.OnOnly) : None;
                case 3:
                    return Kw(KeywordSets.IndexActions);
                case SubState.IdxRebuild:
                case SubState.IdxReorganize:
                    if (pk == Keyword.REBUILD || pk == Keyword.REORGANIZE) return Kw(KeywordSets.RebuildStart);
                    if (pk == Keyword.WITH || pk == Keyword.PARTITION) return None;
                    if (pt == TokenKind.Equals) return Kw(KeywordSets.AllOnly);
                    return pt == TokenKind.Number || pk == Keyword.ALL ? Kw(KeywordSets.WithOnly) : None;
                default:
                    return None;
            }
        }

        // BACKUP / RESTORE / DBCC (stretch)
        private static Pos AdminPos(in Frame f, TokenKind pt, Keyword pk)
        {
            if (f.DdlObj == SubState.ObjDbcc) return f.Sub == 0 ? Kw(KeywordSets.DbccCommands) : None;
            bool backup = f.DdlObj == SubState.ObjBackup;
            switch (f.Sub)
            {
                case SubState.AdmVerb:
                    return Kw(backup ? KeywordSets.BackupVerbs : KeywordSets.RestoreVerbs);
                case SubState.AdmName:
                    return Make(ContextKind.Database, CandidateKinds.Databases, null);
                case SubState.AdmAfterName:
                    return Kw(backup ? KeywordSets.ToOnly : KeywordSets.FromOrWith);
                case SubState.AdmDevice:
                    return pk == Keyword.TO || pk == Keyword.FROM || pt == TokenKind.Comma ? Kw(KeywordSets.DeviceKinds) : None;
                case SubState.AdmDeviceDone:
                    return pt == TokenKind.String || pt == TokenKind.UnicodeString || pt == TokenKind.Variable ? Kw(KeywordSets.WithOnly) : None;
                case SubState.AdmOptions:
                    return pk == Keyword.WITH || pt == TokenKind.Comma ? Kw(backup ? KeywordSets.BackupOptions : KeywordSets.RestoreOptions) : None;
                default:
                    return None;
            }
        }

        private static Pos OverPos(TokenBuffer tokens, in Frame f, Keyword pk)
        {
            if (f.Prev < 0) return Kw(KeywordSets.OverStart);
            if (pk == Keyword.PARTITION || pk == Keyword.ORDER) return Kw(KeywordSets.By);
            if (f.Sub == 1) return Kw(KeywordSets.OverFrame);
            if (pk == Keyword.BY) return Make(ContextKind.ColumnRef, OverSet, KeywordSets.ExprStart);
            if (IsOperandEnd(tokens, in f)) return Kw(f.OrderSeen ? KeywordSets.OverAfterOrder : KeywordSets.OverAfterPartition);
            return Make(ContextKind.ColumnRef, OverSet, KeywordSets.ExprStart);
        }

        private static CandidateKinds ExprAllowed(ClauseKind clause)
        {
            switch (clause)
            {
                case ClauseKind.Select:
                case ClauseKind.OrderBy:
                    return SelectSet;
                case ClauseKind.Having:
                    return HavingSet;
                case ClauseKind.Over:
                    return OverSet;
                case ClauseKind.GroupBy:
                    return GroupBySet;
                case ClauseKind.Condition:
                case ClauseKind.Return:
                case ClauseKind.Print:
                case ClauseKind.SetStatement:
                case ClauseKind.Declare:
                    return NoColsSet;
                default:
                    return WhereSet;
            }
        }

        /// <summary>
        /// A word is being typed inside a VALUES row: expression start without column sources (no FROM there).
        /// Returns None after an operand (VALUES (1 G|).
        /// </summary>
        public static Pos ValuesWord(TokenBuffer tokens, in Frame f)
        {
            Pos p = Expr(tokens, in f, ClauseKind.Return, false);
            if (p.Kind != ContextKind.ColumnRef)
            {
                Pos v = default;
                v.VarOk = true;
                return v;
            }

            p.Keywords = KeywordSets.ValuesStart;
            return p;
        }

        private static Pos Expr(TokenBuffer tokens, in Frame f, ClauseKind clause, bool forceStart)
        {
            bool start = f.Prev < 0;
            Keyword pk = f.Prev >= 0 && tokens[f.Prev].Kind == TokenKind.Word ? tokens[f.Prev].Keyword : Keyword.None;

            if (f.IsConvert && start) return Make(ContextKind.DataType, CandidateKinds.DataTypes, null);
            if (f.IsCast && f.AsSeen)
            {
                return pk == Keyword.AS ? Make(ContextKind.DataType, CandidateKinds.DataTypes, null) : None;
            }

            if (f.IsTop) return start ? Make(ContextKind.ColumnRef, NoColsSet, KeywordSets.ExprStart) : None;

            bool operand = !start && !forceStart && IsOperandEnd(tokens, in f);
            if (!operand)
            {
                Keyword[] ks;
                if (clause == ClauseKind.Select && (pk == Keyword.SELECT || pk == Keyword.DISTINCT || pk == Keyword.ALL)) ks = KeywordSets.AfterSelect;
                else if (clause == ClauseKind.Condition) ks = KeywordSets.ConditionStart;
                else if (start && f.Kind == FrameKind.Expression) ks = KeywordSets.ExprStartSub;
                else ks = KeywordSets.ExprStart;
                return Make(ContextKind.ColumnRef, ExprAllowed(clause), ks);
            }

            Keyword[] set;
            if (!(f.Kind == FrameKind.Statement || f.Kind == FrameKind.Subquery))
            {
                set = f.IsCast && !f.AsSeen ? KeywordSets.CastOperand : KeywordSets.ParenOperand.Get(f.CaseDepth);
            }
            else
            {
                switch (clause)
                {
                    case ClauseKind.Select:
                        set = KeywordSets.SelectItemEnd.Get(f.CaseDepth);
                        break;
                    case ClauseKind.On:
                        set = KeywordSets.OnOperand.Get(f.CaseDepth);
                        break;
                    case ClauseKind.Having:
                        set = KeywordSets.HavingOperand.Get(f.CaseDepth);
                        break;
                    case ClauseKind.GroupBy:
                        set = KeywordSets.GroupByOperand.Get(f.CaseDepth);
                        break;
                    case ClauseKind.OrderBy:
                        set = KeywordSets.OrderByOperand.Get(f.CaseDepth);
                        break;
                    case ClauseKind.Set:
                        set = KeywordSets.SetOperand.Get(f.CaseDepth);
                        break;
                    case ClauseKind.Condition:
                    case ClauseKind.Return:
                    case ClauseKind.Print:
                    case ClauseKind.SetStatement:
                    case ClauseKind.Declare:
                        set = KeywordSets.ConditionOperand.Get(f.CaseDepth);
                        break;
                    default:
                        set = KeywordSets.WhereOperand.Get(f.CaseDepth);
                        break;
                }
            }

            return Kw(set);
        }

        private static bool IsValueKeyword(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.NULL:
                case Keyword.END:
                case Keyword.DEFAULT:
                case Keyword.CURRENT_DATE:
                case Keyword.CURRENT_TIME:
                case Keyword.CURRENT_TIMESTAMP:
                case Keyword.CURRENT_USER:
                case Keyword.SESSION_USER:
                case Keyword.SYSTEM_USER:
                case Keyword.USER:
                case Keyword.ASC:
                case Keyword.DESC:
                case Keyword.PERCENT:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsOperandEnd(TokenBuffer tokens, in Frame f)
        {
            int p = f.Prev;
            if (p < 0) return false;
            ref readonly Token t = ref tokens[p];
            switch (t.Kind)
            {
                case TokenKind.Word:
                {
                    Keyword kw = t.Keyword;
                    if (kw == Keyword.None || IsValueKeyword(kw)) return true;
                    if ((t.Flags & TokenFlags.Reserved) != 0) return false;
                    switch (kw)
                    {
                        case Keyword.PARTITION:
                        case Keyword.APPLY:
                        case Keyword.OFFSET:
                        case Keyword.WINDOW:
                        case Keyword.MATCHED:
                        case Keyword.RETURNS:
                            return false;
                        default:
                            return true;
                    }
                }

                case TokenKind.QuotedIdentifier:
                case TokenKind.Variable:
                case TokenKind.SystemVariable:
                case TokenKind.String:
                case TokenKind.UnicodeString:
                case TokenKind.Number:
                case TokenKind.Binary:
                case TokenKind.CloseParen:
                case TokenKind.SqlCmdVariable:
                    return true;
                case TokenKind.Star:
                {
                    int p2 = f.Prev2;
                    if (p2 < 0) return true;
                    ref readonly Token t2 = ref tokens[p2];
                    if (t2.Kind == TokenKind.Comma || t2.Kind == TokenKind.Dot || t2.Kind == TokenKind.OpenParen) return true;
                    return t2.Kind == TokenKind.Word
                        && (t2.Keyword == Keyword.SELECT || t2.Keyword == Keyword.DISTINCT || t2.Keyword == Keyword.ALL || t2.Keyword == Keyword.TOP);
                }

                default:
                    return false;
            }
        }
    }
}
