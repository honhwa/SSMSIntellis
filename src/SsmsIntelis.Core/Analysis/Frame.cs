using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Analysis
{
    /// <summary>Kind of a parenthesis frame (context-analyzer.md section 5).</summary>
    internal enum FrameKind : byte
    {
        /// <summary>Root frame of the statement.</summary>
        Statement,
        /// <summary>A nested query block (subquery, derived table, CTE body).</summary>
        Subquery,
        /// <summary>Arguments of a function-like call.</summary>
        FunctionArgs,
        /// <summary>Grouping parentheses or the argument of IN / EXISTS and similar.</summary>
        Expression,
        /// <summary>INSERT column list.</summary>
        InsertColumnList,
        /// <summary>VALUES row.</summary>
        ValuesList,
        /// <summary>OVER (...) specification.</summary>
        Over,
        /// <summary>Column or parameter definitions.</summary>
        DefList,
        /// <summary>Anything we skip without completion (type arguments, hints, CTE column lists).</summary>
        Opaque,
        /// <summary>ALTER INDEX ... REBUILD|REORGANIZE WITH ( ... ) option list; Ds is 1 for REBUILD, 2 for REORGANIZE.</summary>
        IndexOptions,
    }

    /// <summary>One entry of the frame stack. A plain struct held in a pooled array.</summary>
    internal struct Frame
    {
        public FrameKind Kind;
        public ClauseKind Clause;
        public int Open;
        /// <summary>FunctionArgs: token index of the word before the "(" (-1 otherwise).</summary>
        public int FuncTok;
        public int Prev;
        public int Prev2;
        public int SrcStart;
        public int SrcEnd;
        public int OnStart;
        public int OnEnd;
        public int TgtStart;
        public int TgtEnd;
        public int CaseDepth;
        public bool SourceRead;
        public bool Apply;
        public bool IsMerge;
        public bool IsCast;
        public bool IsConvert;
        public bool IsTop;
        public bool IsParams;
        public bool AsSeen;
        public bool OrderSeen;
        public bool DdlName;
        public bool ResetPrev;
        public byte Sub;
        public byte Ds;
        public byte TopState;
        public byte ArgState;
        public byte DdlVerb;
        public byte DdlObj;

        public static Frame Create(FrameKind kind, ClauseKind clause, int open)
        {
            Frame f = default;
            f.Kind = kind;
            f.Clause = clause;
            f.Open = open;
            f.FuncTok = -1;
            f.Prev = -1;
            f.Prev2 = -1;
            f.SrcStart = -1;
            f.SrcEnd = -1;
            f.OnStart = -1;
            f.OnEnd = -1;
            f.TgtStart = -1;
            f.TgtEnd = -1;
            return f;
        }
    }

    /// <summary>Sub-state values shared by the scanner and the decider.</summary>
    internal static class SubState
    {
        public const byte CteName = 1;
        public const byte CteAfterName = 2;
        public const byte CteAfterAs = 3;
        public const byte CteDone = 4;

        public const byte DdlCreate = 1;
        public const byte DdlAlter = 2;
        public const byte DdlDrop = 3;
        public const byte DdlTruncate = 4;
        public const byte DdlToggle = 5;
        /// <summary>BACKUP, RESTORE and DBCC statements (DdlObj is ObjBackup, ObjRestore or ObjDbcc).</summary>
        public const byte DdlAdmin = 6;

        // ALTER INDEX x ON t: Sub after the table is read (3) and the action word.
        public const byte IdxRebuild = 6;
        public const byte IdxReorganize = 7;
        public const byte IdxOther = 10;

        // BACKUP / RESTORE Sub values.
        public const byte AdmVerb = 0;
        public const byte AdmName = 1;
        public const byte AdmAfterName = 2;
        public const byte AdmDevice = 3;
        public const byte AdmDeviceDone = 4;
        public const byte AdmOptions = 5;
        public const byte AdmDone = 6;

        public const byte ObjBackup = 20;
        public const byte ObjRestore = 21;
        public const byte ObjDbcc = 22;

        public const byte StatsUpdate = 8;
        public const byte BulkInsert = 9;

        public const byte ObjTable = 1;
        public const byte ObjView = 2;
        public const byte ObjProc = 3;
        public const byte ObjFunction = 4;
        public const byte ObjTrigger = 5;
        public const byte ObjSynonym = 6;
        public const byte ObjSequence = 7;
        public const byte ObjType = 8;
        public const byte ObjDatabase = 9;
        public const byte ObjIndex = 10;
        public const byte ObjSchema = 11;
    }
}
