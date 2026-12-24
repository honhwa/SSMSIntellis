using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Analysis
{
    /// <summary>context-analyzer.md section 8: each keyword-set row yields Contains of every listed keyword.</summary>
    public class KeywordSetTests
    {
        private static readonly string[] StatementStartKeywords = { "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "WITH", "DECLARE", "SET", "IF", "WHILE", "BEGIN", "EXEC", "EXECUTE", "CREATE", "ALTER", "DROP", "TRUNCATE", "USE", "PRINT", "RETURN", "THROW", "RAISERROR", "COMMIT", "ROLLBACK", "SAVE", "GRANT", "DENY", "REVOKE", "OPEN", "CLOSE", "FETCH", "DEALLOCATE", "WAITFOR", "GOTO", "BREAK", "CONTINUE" };

        [Theory]
        [InlineData("|")]
        [InlineData("SELECT 1; |")]
        [InlineData("select 1\nGO\n|")]
        public void Kw_StatementStart(string text) => CompletionAssert.Contains(text, StatementStartKeywords);

        [Theory]
        [InlineData("SELECT |", new[] { "DISTINCT", "TOP", "ALL", "CASE", "NULL", "CAST", "CONVERT" })]
        [InlineData("select |", new[] { "DISTINCT", "TOP", "ALL", "CASE", "NULL", "CAST", "CONVERT" })]
        public void Kw_AfterSelectNoItem(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT a |", new[] { "FROM", "AS", "INTO", "WHERE", "GROUP", "ORDER", "UNION", "EXCEPT", "INTERSECT" })]
        [InlineData("SELECT 'x' |", new[] { "FROM", "AS", "INTO", "WHERE", "GROUP", "ORDER", "UNION", "EXCEPT", "INTERSECT" })]
        [InlineData("select OrderId from dbo.Orders union select 1 |", new[] { "FROM", "AS", "INTO", "WHERE", "GROUP", "ORDER", "UNION", "EXCEPT", "INTERSECT" })]
        public void Kw_AfterSelectItem(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders |", new[] { "WHERE", "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "CROSS", "OUTER", "APPLY", "GROUP", "ORDER", "HAVING", "UNION", "EXCEPT", "INTERSECT", "AS", "WITH", "PIVOT", "UNPIVOT", "OPTION", "FOR" })]
        [InlineData("SELECT * FROM dbo.Orders o |", new[] { "WHERE", "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "CROSS", "OUTER", "APPLY", "GROUP", "ORDER", "HAVING", "UNION", "EXCEPT", "INTERSECT", "AS", "WITH", "PIVOT", "UNPIVOT", "OPTION", "FOR" })]
        [InlineData("select * from dbo.Orders o join dbo.Customers c |", new[] { "WHERE", "JOIN", "ON", "INNER", "LEFT", "RIGHT", "FULL", "CROSS", "OUTER", "APPLY", "GROUP", "ORDER", "HAVING", "UNION", "OPTION" })]
        public void Kw_AfterFromSource(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders |", "ON")]
        [InlineData("SELECT * FROM dbo.Orders o |", "ON")]
        public void Kw_ON_only_in_join_not_plain_from(string text, string unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status = 1 |")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId |")]
        [InlineData("SELECT a FROM t WHERE a = 1 |")]
        public void Kw_AfterConditionOperand(string text)
            => CompletionAssert.Contains(text, "AND", "OR", "NOT", "IS", "IN", "LIKE", "BETWEEN", "EXISTS", "GROUP", "ORDER", "HAVING", "UNION");

        [Theory]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY Status HAVING COUNT(*) > 1 |")]
        public void Kw_AfterHavingOperand(string text)
        {
            CompletionAssert.Contains(text, "AND", "OR", "NOT", "IS", "IN", "LIKE", "BETWEEN", "EXISTS", "ORDER", "UNION");
            CompletionAssert.DoesNotContain(text, "GROUP", "HAVING");
        }

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId |")]
        public void Kw_AfterOnOperand(string text)
            => CompletionAssert.Contains(text, "AND", "OR", "NOT", "IS", "IN", "LIKE", "BETWEEN", "EXISTS", "WHERE", "JOIN", "LEFT");

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP |")]
        [InlineData("SELECT * FROM dbo.Orders ORDER |")]
        [InlineData("SELECT ROW_NUMBER() OVER (PARTITION |")]
        [InlineData("select * from dbo.orders group |")]
        public void Kw_BY_after_GROUP_ORDER_PARTITION(string text) => CompletionAssert.Contains(text, "BY");

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o INNER |")]
        [InlineData("SELECT * FROM dbo.Orders o LEFT |")]
        [InlineData("SELECT * FROM dbo.Orders o RIGHT |")]
        [InlineData("SELECT * FROM dbo.Orders o FULL |")]
        public void Kw_JOIN_OUTER_after_join_side(string text) => CompletionAssert.Contains(text, "JOIN", "OUTER");

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o CROSS |")]
        [InlineData("SELECT * FROM dbo.Orders o OUTER |")]
        public void Kw_APPLY_JOIN_after_CROSS_OUTER(string text) => CompletionAssert.Contains(text, "APPLY", "JOIN");

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders ORDER BY Status |")]
        [InlineData("select * from dbo.orders order by status, orderid |")]
        public void Kw_AfterOrderByItem(string text) => CompletionAssert.Contains(text, "ASC", "DESC", "OFFSET");

        [Theory]
        [InlineData("UPDATE dbo.Orders |")]
        [InlineData("update o |")]
        public void Kw_SET_after_UPDATE_target(string text) => CompletionAssert.Contains(text, "SET");

        [Theory]
        [InlineData("INSERT |")]
        [InlineData("insert |")]
        public void Kw_INTO_after_INSERT(string text) => CompletionAssert.Contains(text, "INTO");

        [Theory]
        [InlineData("DELETE |")]
        [InlineData("delete |")]
        public void Kw_FROM_TOP_after_DELETE(string text) => CompletionAssert.Contains(text, "FROM", "TOP");

        [Theory]
        [InlineData("MERGE dbo.Orders |")]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers |")]
        public void Kw_USING_ON_AS_after_merge_source(string text) => CompletionAssert.Contains(text, "USING", "ON", "AS");

        [Theory]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.CustomerId = s.CustomerId WHEN |")]
        [InlineData("merge dbo.orders as t using dbo.customers as s on t.customerid = s.customerid when |")]
        public void Kw_MATCHED_NOT_after_WHEN(string text) => CompletionAssert.Contains(text, "MATCHED", "NOT");

        [Theory]
        [InlineData("BEGIN |")]
        [InlineData("begin |")]
        public void Kw_after_BEGIN(string text) => CompletionAssert.Contains(text, "TRY", "CATCH", "TRAN", "TRANSACTION", "DISTRIBUTED");

        [Theory]
        [InlineData("CREATE |")]
        [InlineData("ALTER |")]
        [InlineData("DROP |")]
        [InlineData("create |")]
        public void Kw_after_CREATE_ALTER_DROP(string text)
            => CompletionAssert.Contains(text, "TABLE", "VIEW", "PROCEDURE", "PROC", "FUNCTION", "TRIGGER", "INDEX", "SCHEMA", "SYNONYM", "TYPE", "SEQUENCE", "DATABASE");

        [Theory]
        [InlineData("CREATE |")]
        [InlineData("ALTER |")]
        public void Kw_OR_after_CREATE_ALTER(string text) => CompletionAssert.Contains(text, "OR");

        [Theory]
        [InlineData("SET |")]
        [InlineData("set |")]
        public void Kw_after_SET_statement(string text)
            => CompletionAssert.Contains(text, "NOCOUNT", "XACT_ABORT", "ANSI_NULLS", "QUOTED_IDENTIFIER", "TRANSACTION", "ROWCOUNT", "STATISTICS", "LANGUAGE", "DATEFIRST", "DATEFORMAT", "LOCK_TIMEOUT", "IDENTITY_INSERT");

        [Theory]
        [InlineData("DECLARE @v int; SET |", "@v")]
        public void Kw_after_SET_statement_also_variables(string text, string variable) => CompletionAssert.Contains(text, variable);
    }
}
