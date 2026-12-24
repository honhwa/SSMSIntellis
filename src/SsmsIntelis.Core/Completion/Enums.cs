using System;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>What kind of completion the caret position calls for.</summary>
    public enum ContextKind : byte
    {
        /// <summary>No completion.</summary>
        None,
        /// <summary>Keyword position.</summary>
        Keyword,
        /// <summary>Object reference.</summary>
        ObjectRef,
        /// <summary>Column reference.</summary>
        ColumnRef,
        /// <summary>Member after a dot.</summary>
        Member,
        /// <summary>JOIN ... ON condition.</summary>
        JoinOn,
        /// <summary>GROUP BY list.</summary>
        GroupBy,
        /// <summary>EXEC target.</summary>
        ExecTarget,
        /// <summary>EXEC arguments.</summary>
        ExecArgs,
        /// <summary>INSERT column list.</summary>
        InsertColumns,
        /// <summary>Variable.</summary>
        Variable,
        /// <summary>Data type.</summary>
        DataType,
        /// <summary>Database name (USE).</summary>
        Database,
    }

    /// <summary>Categories of candidates a context allows.</summary>
    [Flags]
    public enum CandidateKinds : uint
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Keywords.</summary>
        Keywords = 1 << 0,
        /// <summary>Databases.</summary>
        Databases = 1 << 1,
        /// <summary>Schemas.</summary>
        Schemas = 1 << 2,
        /// <summary>Tables.</summary>
        Tables = 1 << 3,
        /// <summary>Views.</summary>
        Views = 1 << 4,
        /// <summary>Table functions.</summary>
        TableFunctions = 1 << 5,
        /// <summary>Scalar functions.</summary>
        ScalarFunctions = 1 << 6,
        /// <summary>Aggregate functions.</summary>
        AggregateFunctions = 1 << 7,
        /// <summary>Window functions.</summary>
        WindowFunctions = 1 << 8,
        /// <summary>Rowset functions.</summary>
        RowsetFunctions = 1 << 9,
        /// <summary>Procedures.</summary>
        Procedures = 1 << 10,
        /// <summary>Synonyms.</summary>
        Synonyms = 1 << 11,
        /// <summary>Columns.</summary>
        Columns = 1 << 12,
        /// <summary>Variables.</summary>
        Variables = 1 << 13,
        /// <summary>System variables.</summary>
        SystemVariables = 1 << 14,
        /// <summary>Data types.</summary>
        DataTypes = 1 << 15,
        /// <summary>Table types.</summary>
        TableTypes = 1 << 16,
        /// <summary>Temp tables.</summary>
        TempTables = 1 << 17,
        /// <summary>Table variables.</summary>
        TableVariables = 1 << 18,
        /// <summary>CTEs.</summary>
        Ctes = 1 << 19,
        /// <summary>Aliases.</summary>
        Aliases = 1 << 20,
        /// <summary>Parameters.</summary>
        Parameters = 1 << 21,
        /// <summary>Join conditions from foreign keys.</summary>
        JoinConditions = 1 << 22,
        /// <summary>GROUP BY ALL helper.</summary>
        GroupByAll = 1 << 23,
        /// <summary>Triggers.</summary>
        Triggers = 1 << 24,
        /// <summary>Snippets.</summary>
        Snippets = 1 << 25,
        /// <summary>Star expansion.</summary>
        StarExpansion = 1 << 26,
        /// <summary>Date parts (first argument of DATEADD, DATEDIFF, DATEPART, ...).</summary>
        DateParts = 1 << 27,
    }

    /// <summary>Statement clause the caret is in.</summary>
    public enum ClauseKind : byte
    {
        /// <summary>Unknown.</summary>
        None,
        /// <summary>Start of a statement.</summary>
        StatementStart,
        /// <summary>SELECT list.</summary>
        Select,
        /// <summary>INTO.</summary>
        Into,
        /// <summary>FROM.</summary>
        From,
        /// <summary>JOIN.</summary>
        Join,
        /// <summary>ON.</summary>
        On,
        /// <summary>WHERE.</summary>
        Where,
        /// <summary>GROUP BY.</summary>
        GroupBy,
        /// <summary>HAVING.</summary>
        Having,
        /// <summary>ORDER BY.</summary>
        OrderBy,
        /// <summary>WINDOW.</summary>
        Window,
        /// <summary>OPTION.</summary>
        Option,
        /// <summary>FOR.</summary>
        For,
        /// <summary>UPDATE target.</summary>
        UpdateTarget,
        /// <summary>SET.</summary>
        Set,
        /// <summary>OUTPUT.</summary>
        Output,
        /// <summary>INSERT target.</summary>
        InsertTarget,
        /// <summary>INSERT column list.</summary>
        InsertColumns,
        /// <summary>VALUES.</summary>
        Values,
        /// <summary>DELETE target.</summary>
        DeleteTarget,
        /// <summary>MERGE target.</summary>
        MergeTarget,
        /// <summary>USING.</summary>
        Using,
        /// <summary>MERGE WHEN.</summary>
        MergeWhen,
        /// <summary>MERGE action.</summary>
        MergeAction,
        /// <summary>DECLARE.</summary>
        Declare,
        /// <summary>EXEC.</summary>
        Exec,
        /// <summary>EXEC arguments.</summary>
        ExecArgs,
        /// <summary>USE.</summary>
        Use,
        /// <summary>SET statement.</summary>
        SetStatement,
        /// <summary>IF/WHILE condition.</summary>
        Condition,
        /// <summary>RETURN.</summary>
        Return,
        /// <summary>PRINT.</summary>
        Print,
        /// <summary>DDL.</summary>
        Ddl,
        /// <summary>OVER clause.</summary>
        Over,
        /// <summary>Generic expression.</summary>
        Expression,
    }

    /// <summary>Kind of a completion item.</summary>
    public enum CompletionItemKind : byte
    {
        /// <summary>Keyword.</summary>
        Keyword,
        /// <summary>Database.</summary>
        Database,
        /// <summary>Schema.</summary>
        Schema,
        /// <summary>Table.</summary>
        Table,
        /// <summary>View.</summary>
        View,
        /// <summary>Table function.</summary>
        TableFunction,
        /// <summary>Scalar function.</summary>
        ScalarFunction,
        /// <summary>Aggregate function.</summary>
        AggregateFunction,
        /// <summary>Window function.</summary>
        WindowFunction,
        /// <summary>Rowset function.</summary>
        RowsetFunction,
        /// <summary>Procedure.</summary>
        Procedure,
        /// <summary>Synonym.</summary>
        Synonym,
        /// <summary>Column.</summary>
        Column,
        /// <summary>Variable.</summary>
        Variable,
        /// <summary>System variable.</summary>
        SystemVariable,
        /// <summary>Parameter.</summary>
        Parameter,
        /// <summary>Data type.</summary>
        DataType,
        /// <summary>Table type.</summary>
        TableType,
        /// <summary>Temp table.</summary>
        TempTable,
        /// <summary>Table variable.</summary>
        TableVariable,
        /// <summary>CTE.</summary>
        Cte,
        /// <summary>Alias.</summary>
        Alias,
        /// <summary>Join condition.</summary>
        JoinCondition,
        /// <summary>GROUP BY ALL helper.</summary>
        GroupByAll,
        /// <summary>Trigger.</summary>
        Trigger,
        /// <summary>Snippet.</summary>
        Snippet,
        /// <summary>Star expansion.</summary>
        StarExpansion,
    }
}
