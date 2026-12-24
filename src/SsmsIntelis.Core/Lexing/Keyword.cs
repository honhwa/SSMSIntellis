namespace SsmsIntelis.Core.Lexing
{
    /// <summary>T-SQL keywords the engine recognizes (alphabetical; member name is the upper-case word). See lexer.md section 4.</summary>
    public enum Keyword : ushort
    {
        /// <summary>Not a keyword.</summary>
        None = 0,
        /// <summary>The ABORT keyword.</summary>
        ABORT,
        /// <summary>The ADD keyword.</summary>
        ADD,
        /// <summary>The AFTER keyword.</summary>
        AFTER,
        /// <summary>The ALL keyword.</summary>
        ALL,
        /// <summary>The ALTER keyword.</summary>
        ALTER,
        /// <summary>The AND keyword.</summary>
        AND,
        /// <summary>The ANY keyword.</summary>
        ANY,
        /// <summary>The APPLY keyword.</summary>
        APPLY,
        /// <summary>The AS keyword.</summary>
        AS,
        /// <summary>The ASC keyword.</summary>
        ASC,
        /// <summary>The AT keyword.</summary>
        AT,
        /// <summary>The AUTHORIZATION keyword.</summary>
        AUTHORIZATION,
        /// <summary>The BACKUP keyword.</summary>
        BACKUP,
        /// <summary>The BEGIN keyword.</summary>
        BEGIN,
        /// <summary>The BETWEEN keyword.</summary>
        BETWEEN,
        /// <summary>The BREAK keyword.</summary>
        BREAK,
        /// <summary>The BROWSE keyword.</summary>
        BROWSE,
        /// <summary>The BULK keyword.</summary>
        BULK,
        /// <summary>The BY keyword.</summary>
        BY,
        /// <summary>The CALLER keyword.</summary>
        CALLER,
        /// <summary>The CASCADE keyword.</summary>
        CASCADE,
        /// <summary>The CASE keyword.</summary>
        CASE,
        /// <summary>The CAST keyword.</summary>
        CAST,
        /// <summary>The CATCH keyword.</summary>
        CATCH,
        /// <summary>The CHECK keyword.</summary>
        CHECK,
        /// <summary>The CHECKALLOC keyword.</summary>
        CHECKALLOC,
        /// <summary>The CHECKCATALOG keyword.</summary>
        CHECKCATALOG,
        /// <summary>The CHECKCONSTRAINTS keyword.</summary>
        CHECKCONSTRAINTS,
        /// <summary>The CHECKDB keyword.</summary>
        CHECKDB,
        /// <summary>The CHECKIDENT keyword.</summary>
        CHECKIDENT,
        /// <summary>The CHECKPOINT keyword.</summary>
        CHECKPOINT,
        /// <summary>The CHECKSUM keyword.</summary>
        CHECKSUM,
        /// <summary>The CHECKTABLE keyword.</summary>
        CHECKTABLE,
        /// <summary>The CLOSE keyword.</summary>
        CLOSE,
        /// <summary>The CLUSTERED keyword.</summary>
        CLUSTERED,
        /// <summary>The COALESCE keyword.</summary>
        COALESCE,
        /// <summary>The COLLATE keyword.</summary>
        COLLATE,
        /// <summary>The COLUMN keyword.</summary>
        COLUMN,
        /// <summary>The COMMIT keyword.</summary>
        COMMIT,
        /// <summary>The COMPRESSION keyword.</summary>
        COMPRESSION,
        /// <summary>The COMPRESS_ALL_ROW_GROUPS keyword.</summary>
        COMPRESS_ALL_ROW_GROUPS,
        /// <summary>The COMPUTE keyword.</summary>
        COMPUTE,
        /// <summary>The CONSTRAINT keyword.</summary>
        CONSTRAINT,
        /// <summary>The CONTAINS keyword.</summary>
        CONTAINS,
        /// <summary>The CONTAINSTABLE keyword.</summary>
        CONTAINSTABLE,
        /// <summary>The CONTINUE keyword.</summary>
        CONTINUE,
        /// <summary>The CONVERSATION keyword.</summary>
        CONVERSATION,
        /// <summary>The CONVERT keyword.</summary>
        CONVERT,
        /// <summary>The COPY_ONLY keyword.</summary>
        COPY_ONLY,
        /// <summary>The CREATE keyword.</summary>
        CREATE,
        /// <summary>The CROSS keyword.</summary>
        CROSS,
        /// <summary>The CURRENT keyword.</summary>
        CURRENT,
        /// <summary>The CURRENT_DATE keyword.</summary>
        CURRENT_DATE,
        /// <summary>The CURRENT_TIME keyword.</summary>
        CURRENT_TIME,
        /// <summary>The CURRENT_TIMESTAMP keyword.</summary>
        CURRENT_TIMESTAMP,
        /// <summary>The CURRENT_USER keyword.</summary>
        CURRENT_USER,
        /// <summary>The CURSOR keyword.</summary>
        CURSOR,
        /// <summary>The DATABASE keyword.</summary>
        DATABASE,
        /// <summary>The DATA_COMPRESSION keyword.</summary>
        DATA_COMPRESSION,
        /// <summary>The DBCC keyword.</summary>
        DBCC,
        /// <summary>The DEALLOCATE keyword.</summary>
        DEALLOCATE,
        /// <summary>The DECLARE keyword.</summary>
        DECLARE,
        /// <summary>The DEFAULT keyword.</summary>
        DEFAULT,
        /// <summary>The DELETE keyword.</summary>
        DELETE,
        /// <summary>The DENY keyword.</summary>
        DENY,
        /// <summary>The DESC keyword.</summary>
        DESC,
        /// <summary>The DESCRIPTION keyword.</summary>
        DESCRIPTION,
        /// <summary>The DIFFERENTIAL keyword.</summary>
        DIFFERENTIAL,
        /// <summary>The DISABLE keyword.</summary>
        DISABLE,
        /// <summary>The DISK keyword.</summary>
        DISK,
        /// <summary>The DISTINCT keyword.</summary>
        DISTINCT,
        /// <summary>The DISTRIBUTED keyword.</summary>
        DISTRIBUTED,
        /// <summary>The DOUBLE keyword.</summary>
        DOUBLE,
        /// <summary>The DROP keyword.</summary>
        DROP,
        /// <summary>The DROPCLEANBUFFERS keyword.</summary>
        DROPCLEANBUFFERS,
        /// <summary>The DUMP keyword.</summary>
        DUMP,
        /// <summary>The ELSE keyword.</summary>
        ELSE,
        /// <summary>The ENABLE keyword.</summary>
        ENABLE,
        /// <summary>The END keyword.</summary>
        END,
        /// <summary>The ERRLVL keyword.</summary>
        ERRLVL,
        /// <summary>The ESCAPE keyword.</summary>
        ESCAPE,
        /// <summary>The EXCEPT keyword.</summary>
        EXCEPT,
        /// <summary>The EXEC keyword.</summary>
        EXEC,
        /// <summary>The EXECUTE keyword.</summary>
        EXECUTE,
        /// <summary>The EXISTS keyword.</summary>
        EXISTS,
        /// <summary>The EXIT keyword.</summary>
        EXIT,
        /// <summary>The EXTERNAL keyword.</summary>
        EXTERNAL,
        /// <summary>The FETCH keyword.</summary>
        FETCH,
        /// <summary>The FILE keyword.</summary>
        FILE,
        /// <summary>The FILELISTONLY keyword.</summary>
        FILELISTONLY,
        /// <summary>The FILLFACTOR keyword.</summary>
        FILLFACTOR,
        /// <summary>The FIRST keyword.</summary>
        FIRST,
        /// <summary>The FOLLOWING keyword.</summary>
        FOLLOWING,
        /// <summary>The FOR keyword.</summary>
        FOR,
        /// <summary>The FOREIGN keyword.</summary>
        FOREIGN,
        /// <summary>The FORMAT keyword.</summary>
        FORMAT,
        /// <summary>The FREEPROCCACHE keyword.</summary>
        FREEPROCCACHE,
        /// <summary>The FREESYSTEMCACHE keyword.</summary>
        FREESYSTEMCACHE,
        /// <summary>The FREETEXT keyword.</summary>
        FREETEXT,
        /// <summary>The FREETEXTTABLE keyword.</summary>
        FREETEXTTABLE,
        /// <summary>The FROM keyword.</summary>
        FROM,
        /// <summary>The FULL keyword.</summary>
        FULL,
        /// <summary>The FUNCTION keyword.</summary>
        FUNCTION,
        /// <summary>The GET keyword.</summary>
        GET,
        /// <summary>The GOTO keyword.</summary>
        GOTO,
        /// <summary>The GRANT keyword.</summary>
        GRANT,
        /// <summary>The GROUP keyword.</summary>
        GROUP,
        /// <summary>The HASH keyword.</summary>
        HASH,
        /// <summary>The HAVING keyword.</summary>
        HAVING,
        /// <summary>The HEADERONLY keyword.</summary>
        HEADERONLY,
        /// <summary>The HOLDLOCK keyword.</summary>
        HOLDLOCK,
        /// <summary>The IDENTITY keyword.</summary>
        IDENTITY,
        /// <summary>The IDENTITYCOL keyword.</summary>
        IDENTITYCOL,
        /// <summary>The IDENTITY_INSERT keyword.</summary>
        IDENTITY_INSERT,
        /// <summary>The IF keyword.</summary>
        IF,
        /// <summary>The IN keyword.</summary>
        IN,
        /// <summary>The INCLUDE keyword.</summary>
        INCLUDE,
        /// <summary>The INDEX keyword.</summary>
        INDEX,
        /// <summary>The INIT keyword.</summary>
        INIT,
        /// <summary>The INNER keyword.</summary>
        INNER,
        /// <summary>The INPUTBUFFER keyword.</summary>
        INPUTBUFFER,
        /// <summary>The INSERT keyword.</summary>
        INSERT,
        /// <summary>The INSTEAD keyword.</summary>
        INSTEAD,
        /// <summary>The INTERSECT keyword.</summary>
        INTERSECT,
        /// <summary>The INTO keyword.</summary>
        INTO,
        /// <summary>The IS keyword.</summary>
        IS,
        /// <summary>The JOIN keyword.</summary>
        JOIN,
        /// <summary>The KEY keyword.</summary>
        KEY,
        /// <summary>The KILL keyword.</summary>
        KILL,
        /// <summary>The LABELONLY keyword.</summary>
        LABELONLY,
        /// <summary>The LAST keyword.</summary>
        LAST,
        /// <summary>The LEFT keyword.</summary>
        LEFT,
        /// <summary>The LIKE keyword.</summary>
        LIKE,
        /// <summary>The LINENO keyword.</summary>
        LINENO,
        /// <summary>The LOAD keyword.</summary>
        LOAD,
        /// <summary>The LOB_COMPACTION keyword.</summary>
        LOB_COMPACTION,
        /// <summary>The LOG keyword.</summary>
        LOG,
        /// <summary>The LOGIN keyword.</summary>
        LOGIN,
        /// <summary>The LOOP keyword.</summary>
        LOOP,
        /// <summary>The MATCHED keyword.</summary>
        MATCHED,
        /// <summary>The MAX keyword.</summary>
        MAX,
        /// <summary>The MAXDOP keyword.</summary>
        MAXDOP,
        /// <summary>The MAX_DURATION keyword.</summary>
        MAX_DURATION,
        /// <summary>The MERGE keyword.</summary>
        MERGE,
        /// <summary>The MOVE keyword.</summary>
        MOVE,
        /// <summary>The NAME keyword.</summary>
        NAME,
        /// <summary>The NATIONAL keyword.</summary>
        NATIONAL,
        /// <summary>The NEXT keyword.</summary>
        NEXT,
        /// <summary>The NOCHECK keyword.</summary>
        NOCHECK,
        /// <summary>The NOFORMAT keyword.</summary>
        NOFORMAT,
        /// <summary>The NOINIT keyword.</summary>
        NOINIT,
        /// <summary>The NONCLUSTERED keyword.</summary>
        NONCLUSTERED,
        /// <summary>The NORECOVERY keyword.</summary>
        NORECOVERY,
        /// <summary>The NOT keyword.</summary>
        NOT,
        /// <summary>The NOWAIT keyword.</summary>
        NOWAIT,
        /// <summary>The NULL keyword.</summary>
        NULL,
        /// <summary>The NULLIF keyword.</summary>
        NULLIF,
        /// <summary>The OF keyword.</summary>
        OF,
        /// <summary>The OFF keyword.</summary>
        OFF,
        /// <summary>The OFFSET keyword.</summary>
        OFFSET,
        /// <summary>The OFFSETS keyword.</summary>
        OFFSETS,
        /// <summary>The ON keyword.</summary>
        ON,
        /// <summary>The ONLINE keyword.</summary>
        ONLINE,
        /// <summary>The ONLY keyword.</summary>
        ONLY,
        /// <summary>The OPEN keyword.</summary>
        OPEN,
        /// <summary>The OPENDATASOURCE keyword.</summary>
        OPENDATASOURCE,
        /// <summary>The OPENJSON keyword.</summary>
        OPENJSON,
        /// <summary>The OPENQUERY keyword.</summary>
        OPENQUERY,
        /// <summary>The OPENROWSET keyword.</summary>
        OPENROWSET,
        /// <summary>The OPENTRAN keyword.</summary>
        OPENTRAN,
        /// <summary>The OPENXML keyword.</summary>
        OPENXML,
        /// <summary>The OPTION keyword.</summary>
        OPTION,
        /// <summary>The OR keyword.</summary>
        OR,
        /// <summary>The ORDER keyword.</summary>
        ORDER,
        /// <summary>The OUT keyword.</summary>
        OUT,
        /// <summary>The OUTER keyword.</summary>
        OUTER,
        /// <summary>The OUTPUT keyword.</summary>
        OUTPUT,
        /// <summary>The OVER keyword.</summary>
        OVER,
        /// <summary>The OWNER keyword.</summary>
        OWNER,
        /// <summary>The PAD_INDEX keyword.</summary>
        PAD_INDEX,
        /// <summary>The PARTITION keyword.</summary>
        PARTITION,
        /// <summary>The PAUSE keyword.</summary>
        PAUSE,
        /// <summary>The PERCENT keyword.</summary>
        PERCENT,
        /// <summary>The PIVOT keyword.</summary>
        PIVOT,
        /// <summary>The PLAN keyword.</summary>
        PLAN,
        /// <summary>The PRECEDING keyword.</summary>
        PRECEDING,
        /// <summary>The PRECISION keyword.</summary>
        PRECISION,
        /// <summary>The PRIMARY keyword.</summary>
        PRIMARY,
        /// <summary>The PRINT keyword.</summary>
        PRINT,
        /// <summary>The PROC keyword.</summary>
        PROC,
        /// <summary>The PROCEDURE keyword.</summary>
        PROCEDURE,
        /// <summary>The PUBLIC keyword.</summary>
        PUBLIC,
        /// <summary>The RAISERROR keyword.</summary>
        RAISERROR,
        /// <summary>The RANGE keyword.</summary>
        RANGE,
        /// <summary>The READ keyword.</summary>
        READ,
        /// <summary>The READONLY keyword.</summary>
        READONLY,
        /// <summary>The READTEXT keyword.</summary>
        READTEXT,
        /// <summary>The REBUILD keyword.</summary>
        REBUILD,
        /// <summary>The RECEIVE keyword.</summary>
        RECEIVE,
        /// <summary>The RECOMPILE keyword.</summary>
        RECOMPILE,
        /// <summary>The RECONFIGURE keyword.</summary>
        RECONFIGURE,
        /// <summary>The RECOVERY keyword.</summary>
        RECOVERY,
        /// <summary>The REFERENCES keyword.</summary>
        REFERENCES,
        /// <summary>The REMOTE keyword.</summary>
        REMOTE,
        /// <summary>The REORGANIZE keyword.</summary>
        REORGANIZE,
        /// <summary>The REPLACE keyword.</summary>
        REPLACE,
        /// <summary>The REPLICATION keyword.</summary>
        REPLICATION,
        /// <summary>The RESTORE keyword.</summary>
        RESTORE,
        /// <summary>The RESTRICT keyword.</summary>
        RESTRICT,
        /// <summary>The RESUMABLE keyword.</summary>
        RESUMABLE,
        /// <summary>The RESUME keyword.</summary>
        RESUME,
        /// <summary>The RETURN keyword.</summary>
        RETURN,
        /// <summary>The RETURNS keyword.</summary>
        RETURNS,
        /// <summary>The REVERT keyword.</summary>
        REVERT,
        /// <summary>The REVOKE keyword.</summary>
        REVOKE,
        /// <summary>The RIGHT keyword.</summary>
        RIGHT,
        /// <summary>The ROLE keyword.</summary>
        ROLE,
        /// <summary>The ROLLBACK keyword.</summary>
        ROLLBACK,
        /// <summary>The ROW keyword.</summary>
        ROW,
        /// <summary>The ROWCOUNT keyword.</summary>
        ROWCOUNT,
        /// <summary>The ROWGUIDCOL keyword.</summary>
        ROWGUIDCOL,
        /// <summary>The ROWS keyword.</summary>
        ROWS,
        /// <summary>The RULE keyword.</summary>
        RULE,
        /// <summary>The SAVE keyword.</summary>
        SAVE,
        /// <summary>The SCHEMA keyword.</summary>
        SCHEMA,
        /// <summary>The SCHEMABINDING keyword.</summary>
        SCHEMABINDING,
        /// <summary>The SECURITYAUDIT keyword.</summary>
        SECURITYAUDIT,
        /// <summary>The SELECT keyword.</summary>
        SELECT,
        /// <summary>The SELF keyword.</summary>
        SELF,
        /// <summary>The SEMANTICKEYPHRASETABLE keyword.</summary>
        SEMANTICKEYPHRASETABLE,
        /// <summary>The SEMANTICSIMILARITYDETAILSTABLE keyword.</summary>
        SEMANTICSIMILARITYDETAILSTABLE,
        /// <summary>The SEMANTICSIMILARITYTABLE keyword.</summary>
        SEMANTICSIMILARITYTABLE,
        /// <summary>The SEND keyword.</summary>
        SEND,
        /// <summary>The SEQUENCE keyword.</summary>
        SEQUENCE,
        /// <summary>The SERVER keyword.</summary>
        SERVER,
        /// <summary>The SESSION_USER keyword.</summary>
        SESSION_USER,
        /// <summary>The SET keyword.</summary>
        SET,
        /// <summary>The SETUSER keyword.</summary>
        SETUSER,
        /// <summary>The SHOW_STATISTICS keyword.</summary>
        SHOW_STATISTICS,
        /// <summary>The SHRINKDATABASE keyword.</summary>
        SHRINKDATABASE,
        /// <summary>The SHRINKFILE keyword.</summary>
        SHRINKFILE,
        /// <summary>The SHUTDOWN keyword.</summary>
        SHUTDOWN,
        /// <summary>The SOME keyword.</summary>
        SOME,
        /// <summary>The SORT_IN_TEMPDB keyword.</summary>
        SORT_IN_TEMPDB,
        /// <summary>The SOURCE keyword.</summary>
        SOURCE,
        /// <summary>The SQLPERF keyword.</summary>
        SQLPERF,
        /// <summary>The STANDBY keyword.</summary>
        STANDBY,
        /// <summary>The STATISTICS keyword.</summary>
        STATISTICS,
        /// <summary>The STATISTICS_NORECOMPUTE keyword.</summary>
        STATISTICS_NORECOMPUTE,
        /// <summary>The STATS keyword.</summary>
        STATS,
        /// <summary>The SYNONYM keyword.</summary>
        SYNONYM,
        /// <summary>The SYSTEM_USER keyword.</summary>
        SYSTEM_USER,
        /// <summary>The TABLE keyword.</summary>
        TABLE,
        /// <summary>The TABLESAMPLE keyword.</summary>
        TABLESAMPLE,
        /// <summary>The TARGET keyword.</summary>
        TARGET,
        /// <summary>The TEXTSIZE keyword.</summary>
        TEXTSIZE,
        /// <summary>The THEN keyword.</summary>
        THEN,
        /// <summary>The THROW keyword.</summary>
        THROW,
        /// <summary>The TIES keyword.</summary>
        TIES,
        /// <summary>The TO keyword.</summary>
        TO,
        /// <summary>The TOP keyword.</summary>
        TOP,
        /// <summary>The TRACEOFF keyword.</summary>
        TRACEOFF,
        /// <summary>The TRACEON keyword.</summary>
        TRACEON,
        /// <summary>The TRACESTATUS keyword.</summary>
        TRACESTATUS,
        /// <summary>The TRAN keyword.</summary>
        TRAN,
        /// <summary>The TRANSACTION keyword.</summary>
        TRANSACTION,
        /// <summary>The TRIGGER keyword.</summary>
        TRIGGER,
        /// <summary>The TRUNCATE keyword.</summary>
        TRUNCATE,
        /// <summary>The TRY keyword.</summary>
        TRY,
        /// <summary>The TRY_CAST keyword.</summary>
        TRY_CAST,
        /// <summary>The TRY_CONVERT keyword.</summary>
        TRY_CONVERT,
        /// <summary>The TSEQUAL keyword.</summary>
        TSEQUAL,
        /// <summary>The TYPE keyword.</summary>
        TYPE,
        /// <summary>The UNBOUNDED keyword.</summary>
        UNBOUNDED,
        /// <summary>The UNION keyword.</summary>
        UNION,
        /// <summary>The UNIQUE keyword.</summary>
        UNIQUE,
        /// <summary>The UNPIVOT keyword.</summary>
        UNPIVOT,
        /// <summary>The UPDATE keyword.</summary>
        UPDATE,
        /// <summary>The UPDATETEXT keyword.</summary>
        UPDATETEXT,
        /// <summary>The UPDATEUSAGE keyword.</summary>
        UPDATEUSAGE,
        /// <summary>The URL keyword.</summary>
        URL,
        /// <summary>The USE keyword.</summary>
        USE,
        /// <summary>The USER keyword.</summary>
        USER,
        /// <summary>The USEROPTIONS keyword.</summary>
        USEROPTIONS,
        /// <summary>The USING keyword.</summary>
        USING,
        /// <summary>The VALUE keyword.</summary>
        VALUE,
        /// <summary>The VALUES keyword.</summary>
        VALUES,
        /// <summary>The VARYING keyword.</summary>
        VARYING,
        /// <summary>The VERIFYONLY keyword.</summary>
        VERIFYONLY,
        /// <summary>The VIEW keyword.</summary>
        VIEW,
        /// <summary>The WAITFOR keyword.</summary>
        WAITFOR,
        /// <summary>The WAIT_AT_LOW_PRIORITY keyword.</summary>
        WAIT_AT_LOW_PRIORITY,
        /// <summary>The WHEN keyword.</summary>
        WHEN,
        /// <summary>The WHERE keyword.</summary>
        WHERE,
        /// <summary>The WHILE keyword.</summary>
        WHILE,
        /// <summary>The WINDOW keyword.</summary>
        WINDOW,
        /// <summary>The WITH keyword.</summary>
        WITH,
        /// <summary>The WITHIN keyword.</summary>
        WITHIN,
        /// <summary>The WRITETEXT keyword.</summary>
        WRITETEXT,
        /// <summary>The XMLNAMESPACES keyword.</summary>
        XMLNAMESPACES,
    }
}
