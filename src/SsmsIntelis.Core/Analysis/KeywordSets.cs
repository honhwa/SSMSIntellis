using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Lexing;
using static SsmsIntelis.Core.Lexing.Keyword;

namespace SsmsIntelis.Core.Analysis
{
    /// <summary>A keyword set with a variant that adds the CASE continuation words.</summary>
    internal sealed class KSet
    {
        private readonly Keyword[] _plain;
        private readonly Keyword[] _withCase;

        public KSet(params Keyword[] keywords)
        {
            _plain = keywords;
            _withCase = KeywordSets.Concat(keywords, WHEN, THEN, ELSE, END);
        }

        public Keyword[] Get(int caseDepth) => caseDepth > 0 ? _withCase : _plain;
    }

    /// <summary>Static keyword sets of context-analyzer.md section 8. Built once; never allocated per call.</summary>
    internal static class KeywordSets
    {
        public static readonly Keyword[] StatementStart =
        {
            SELECT, INSERT, UPDATE, DELETE, MERGE, WITH, DECLARE, SET, IF, WHILE, BEGIN, EXEC, EXECUTE, CREATE, ALTER, DROP,
            TRUNCATE, USE, PRINT, RETURN, THROW, RAISERROR, COMMIT, ROLLBACK, SAVE, GRANT, DENY, REVOKE, OPEN, CLOSE, FETCH,
            DEALLOCATE, WAITFOR, GOTO, BREAK, CONTINUE, ENABLE, DISABLE, DBCC, BACKUP, RESTORE, CHECKPOINT, KILL,
            RECONFIGURE, BULK, READTEXT, WRITETEXT, UPDATETEXT, SETUSER, SHUTDOWN, REVERT, RECEIVE, SEND, GET, MOVE,
        };

        public static readonly Keyword[] SubqueryStart = { SELECT, WITH, VALUES };
        public static readonly Keyword[] UnionNext = { SELECT, ALL };
        public static readonly Keyword[] CteDone = { SELECT, INSERT, UPDATE, DELETE, MERGE };
        public static readonly Keyword[] CteAfterName = { AS };
        public static readonly Keyword[] AfterBegin = Concat(new[] { TRY, CATCH, TRAN, TRANSACTION, DISTRIBUTED }, StatementStart);
        public static readonly Keyword[] AfterEnd = Concat(new[] { TRY, CATCH, CONVERSATION }, StatementStart);

        public static readonly Keyword[] AfterSelect = { DISTINCT, TOP, ALL, CASE, NULL, CAST, CONVERT };
        public static readonly Keyword[] ExprStart = { CASE, NULL, CAST, CONVERT, NOT, EXISTS };
        public static readonly Keyword[] ValuesStart = { DEFAULT, NULL, CASE, CAST, CONVERT, NOT, EXISTS };
        public static readonly Keyword[] ExprStartSub = { SELECT, CASE, NULL, CAST, CONVERT, NOT, EXISTS };
        public static readonly Keyword[] ConditionStart = { EXISTS, NOT, NULL, CASE, CAST, CONVERT };

        public static readonly KSet SelectItemEnd = new KSet(FROM, AS, INTO, WHERE, GROUP, ORDER, UNION, EXCEPT, INTERSECT, FOR, OPTION);
        public static readonly KSet WhereOperand = new KSet(AND, OR, NOT, IS, IN, LIKE, BETWEEN, EXISTS, GROUP, ORDER, HAVING, UNION, EXCEPT, INTERSECT, FOR, OPTION);
        public static readonly KSet OnOperand = new KSet(AND, OR, NOT, IS, IN, LIKE, BETWEEN, EXISTS, GROUP, ORDER, HAVING, UNION, EXCEPT, INTERSECT, FOR, OPTION, WHERE, JOIN, INNER, LEFT, RIGHT, FULL, CROSS, OUTER, APPLY);
        public static readonly KSet HavingOperand = new KSet(AND, OR, NOT, IS, IN, LIKE, BETWEEN, EXISTS, ORDER, UNION, EXCEPT, INTERSECT, FOR, OPTION);
        public static readonly KSet GroupByOperand = new KSet(HAVING, ORDER, UNION, EXCEPT, INTERSECT, FOR, OPTION);
        public static readonly KSet OrderByOperand = new KSet(ASC, DESC, OFFSET, UNION, EXCEPT, INTERSECT, FOR, OPTION);
        public static readonly KSet SetOperand = new KSet(AND, OR, NOT, IS, IN, LIKE, BETWEEN, EXISTS, WHERE, FROM, OUTPUT, OPTION);
        public static readonly KSet ConditionOperand = new KSet(Concat(new[] { AND, OR, NOT, IS, IN, LIKE, BETWEEN, EXISTS }, StatementStart));
        public static readonly KSet ParenOperand = new KSet(AND, OR, NOT, IS, IN, LIKE, BETWEEN);
        public static readonly Keyword[] CastOperand = { AS, AND, OR, NOT, IS, IN, LIKE, BETWEEN };

        public static readonly Keyword[] FromSource = { WHERE, JOIN, INNER, LEFT, RIGHT, FULL, CROSS, OUTER, APPLY, GROUP, ORDER, HAVING, UNION, EXCEPT, INTERSECT, AS, WITH, PIVOT, UNPIVOT, OPTION, FOR };
        public static readonly Keyword[] FromSourceJoin = Concat(FromSource, ON);
        public static readonly Keyword[] MergeSource = { USING, ON, AS };
        public static readonly Keyword[] By = { BY };
        public static readonly Keyword[] JoinOuter = { JOIN, OUTER };
        public static readonly Keyword[] JoinOnly = { JOIN };
        public static readonly Keyword[] ApplyJoin = { APPLY, JOIN };
        public static readonly Keyword[] AfterUpdateTarget = { SET };
        public static readonly Keyword[] AfterInsert = { INTO };
        public static readonly Keyword[] InsertTargetDone = { VALUES, SELECT, EXEC, EXECUTE, DEFAULT, OUTPUT };
        public static readonly Keyword[] AfterDelete = { FROM, TOP };
        public static readonly Keyword[] DeleteDone = { WHERE, FROM, OUTPUT, OPTION };
        public static readonly Keyword[] IntoDone = { FROM };
        public static readonly Keyword[] MergeWhenStart = { MATCHED, NOT };
        public static readonly Keyword[] AfterNot = { MATCHED };
        public static readonly Keyword[] AfterMatched = { THEN, AND, BY };
        public static readonly Keyword[] AfterMatchedBy = { TARGET, SOURCE };
        public static readonly Keyword[] AfterMatchedByX = { THEN, AND };
        public static readonly Keyword[] MergeAction = { UPDATE, INSERT, DELETE };
        public static readonly Keyword[] ThenInsert = { VALUES, DEFAULT };
        public static readonly Keyword[] CreateAlterObjects = { TABLE, VIEW, PROCEDURE, PROC, FUNCTION, TRIGGER, INDEX, SCHEMA, SYNONYM, TYPE, SEQUENCE, DATABASE, OR };
        public static readonly Keyword[] DropObjects = { TABLE, VIEW, PROCEDURE, PROC, FUNCTION, TRIGGER, INDEX, SCHEMA, SYNONYM, TYPE, SEQUENCE, DATABASE };
        public static readonly Keyword[] TableOnly = { TABLE };
        public static readonly Keyword[] AfterOr = { ALTER };
        public static readonly Keyword[] IndexWords = { INDEX, CLUSTERED, NONCLUSTERED };
        public static readonly Keyword[] SetOptions = { TRANSACTION, ROWCOUNT, STATISTICS, IDENTITY_INSERT, TEXTSIZE };
        public static readonly Keyword[] OnOff = { ON, OFF };
        public static readonly Keyword[] ExecAs = { USER, LOGIN, CALLER, OWNER, SELF };
        public static readonly Keyword[] DefaultNull = { DEFAULT, NULL };
        public static readonly Keyword[] OutputOut = { OUTPUT, OUT };
        public static readonly Keyword[] DeclareTypes = { TABLE, CURSOR };
        public static readonly Keyword[] OverStart = { PARTITION, ORDER, ROWS, RANGE };
        public static readonly Keyword[] OverAfterPartition = { ORDER, ROWS, RANGE };
        public static readonly Keyword[] OverAfterOrder = { ASC, DESC, ROWS, RANGE };
        public static readonly Keyword[] OverFrame = { BETWEEN, UNBOUNDED, CURRENT, PRECEDING, FOLLOWING, AND, ROW };
        public static readonly Keyword[] HeaderAfterName = { AS, WITH };
        public static readonly Keyword[] FunctionHeaderAfterName = { AS, WITH, RETURNS };
        public static readonly Keyword[] ParamAfter = { AS, OUTPUT, OUT, READONLY };
        public static readonly Keyword[] AlterTableAfter = { ADD, ALTER, DROP, WITH, SET, ENABLE, DISABLE, NOCHECK, CHECK };
        public static readonly Keyword[] TriggerOnly = { TRIGGER };
        public static readonly Keyword[] AllOnly = { ALL };
        public static readonly Keyword[] OnOnly = { ON };
        public static readonly Keyword[] ServerOnly = { SERVER };
        public static readonly Keyword[] WithOnly = { WITH };
        public static readonly Keyword[] FromOnly = { FROM };
        public static readonly Keyword[] StatisticsOnly = { STATISTICS };
        public static readonly Keyword[] ConversationOnly = { CONVERSATION };
        public static readonly Keyword[] DatabaseOnly = { DATABASE };
        public static readonly Keyword[] ToggleOnTargets = { DATABASE, ALL };

        // ALTER INDEX (phase4.md section 3)
        public static readonly Keyword[] IndexActions = { REBUILD, REORGANIZE, DISABLE, SET, RESUME, PAUSE, ABORT };
        public static readonly Keyword[] RebuildStart = { PARTITION, WITH };
        public static readonly Keyword[] RebuildOptions =
        {
            ONLINE, MAXDOP, SORT_IN_TEMPDB, FILLFACTOR, PAD_INDEX, DATA_COMPRESSION, RESUMABLE, MAX_DURATION,
            STATISTICS_NORECOMPUTE, WAIT_AT_LOW_PRIORITY,
        };

        public static readonly Keyword[] ReorganizeOptions = { LOB_COMPACTION, COMPRESS_ALL_ROW_GROUPS };

        // BACKUP / RESTORE / DBCC (stretch)
        public static readonly Keyword[] BackupVerbs = { DATABASE, LOG };
        public static readonly Keyword[] RestoreVerbs = { DATABASE, LOG, FILELISTONLY, HEADERONLY, VERIFYONLY, LABELONLY };
        public static readonly Keyword[] ToOnly = { TO };
        public static readonly Keyword[] FromOrWith = { FROM, WITH };
        public static readonly Keyword[] DeviceKinds = { DISK, URL };
        public static readonly Keyword[] BackupOptions = { COMPRESSION, COPY_ONLY, INIT, NOINIT, FORMAT, NOFORMAT, STATS, CHECKSUM, DIFFERENTIAL, NAME, DESCRIPTION };
        public static readonly Keyword[] RestoreOptions = { MOVE, REPLACE, RECOVERY, NORECOVERY, STANDBY, STATS, FILE, CHECKSUM };
        public static readonly Keyword[] DbccCommands =
        {
            CHECKDB, CHECKTABLE, CHECKALLOC, CHECKCATALOG, CHECKCONSTRAINTS, CHECKIDENT, SHRINKDATABASE, SHRINKFILE, FREEPROCCACHE,
            DROPCLEANBUFFERS, SQLPERF, INPUTBUFFER, OPENTRAN, SHOW_STATISTICS, TRACEON, TRACEOFF, TRACESTATUS, UPDATEUSAGE, USEROPTIONS,
            FREESYSTEMCACHE,
        };

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Keyword[], Keyword[]> WithStart =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Keyword[], Keyword[]>();

        /// <summary><paramref name="a"/> plus the statement starters it lacks; cached per (static) input array.</summary>
        public static Keyword[] WithStatementStart(Keyword[]? a)
        {
            if (a == null || a.Length == 0) return StatementStart;
            return WithStart.GetValue(a, src =>
            {
                var r = new List<Keyword>(src.Length + StatementStart.Length);
                r.AddRange(src);
                foreach (Keyword k in StatementStart)
                {
                    if (Array.IndexOf(src, k) < 0) r.Add(k);
                }

                return r.ToArray();
            });
        }

        public static Keyword[] Concat(Keyword[] a, params Keyword[] b)
        {
            var r = new Keyword[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }
    }
}
