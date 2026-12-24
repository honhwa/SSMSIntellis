using SsmsIntelis.Core.Catalog;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    public class P11_P12Tests
    {
        // ---- P-11: temp tables, ALTER TABLE, type inference ----

        [Theory]
        [InlineData("CREATE TABLE #t (Id int); ALTER TABLE #t ADD Name nvarchar(10); SELECT | FROM #t", new[] { "Id", "Name" })]
        [InlineData("CREATE TABLE #t (Id int); SELECT | FROM #t", new[] { "Id" })]
        [InlineData("CREATE TABLE #t (Id int PRIMARY KEY, Name nvarchar(50), CONSTRAINT ck CHECK (Id > 0)); SELECT | FROM #t", new[] { "Id", "Name" })]
        [InlineData("CREATE TABLE #t (Id int); ALTER TABLE #t ADD Age int; SELECT t.| FROM #t t", new[] { "Id", "Age" })]
        [InlineData("CREATE TABLE #t (Id int, Name nvarchar(10));\nGO\nSELECT | FROM #t", new[] { "Id", "Name" })]
        [InlineData("CREATE TABLE #t (Id int); SELECT * FROM |", new[] { "#t" })]
        public void P11_temp_table_columns_are_offered(string sqlWithCaret, string[] expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        [Theory]
        [InlineData("CREATE TABLE #t (Id int); ALTER TABLE #t ADD Name nvarchar(10); ALTER TABLE #t DROP COLUMN Name; SELECT | FROM #t", "Name")]
        [InlineData("CREATE TABLE #t (Id int, Name nvarchar(10)); ALTER TABLE #t DROP COLUMN Name; SELECT | FROM #t", "Name")]
        [InlineData("CREATE TABLE #t (Id int PRIMARY KEY, CONSTRAINT ck CHECK (Id > 0)); SELECT | FROM #t", "ck")]
        [InlineData("CREATE TABLE #t (Id int); DROP TABLE IF EXISTS #t; SELECT * FROM |", "#t")]
        [InlineData("CREATE TABLE #t (Id int); DROP TABLE #t; SELECT * FROM |", "#t")]
        public void P11_dropped_columns_and_tables_are_not_offered(string sqlWithCaret, string unexpected) => CompletionAssert.DoesNotContain(sqlWithCaret, unexpected);

        [Fact]
        public void P11_drop_column_keeps_remaining_columns() =>
            CompletionAssert.Contains("CREATE TABLE #t (Id int); ALTER TABLE #t ADD Name nvarchar(10); ALTER TABLE #t DROP COLUMN Name; SELECT | FROM #t", "Id");

        [Theory]
        [InlineData("SELECT CAST(1 AS bigint) AS A, CASE WHEN 1 = 1 THEN N'x' END AS B INTO #r; SELECT | FROM #r", "A", "bigint")]
        [InlineData("SELECT CAST(1 AS bigint) AS A, CASE WHEN 1 = 1 THEN N'x' END AS B INTO #r; SELECT | FROM #r", "B", "nvarchar(1)")]
        [InlineData("SELECT o.OrderDate INTO #d FROM dbo.Orders o; SELECT | FROM #d", "OrderDate", "date")]
        [InlineData("SELECT CAST(1 AS BIGINT) AS A INTO #r; SELECT | FROM #r", "A", "bigint")]
        [InlineData("CREATE TABLE #t (Id int); SELECT | FROM #t", "Id", "int")]
        [InlineData("CREATE TABLE #t (Id int); ALTER TABLE #t ALTER COLUMN Id bigint; SELECT | FROM #t", "Id", "bigint")]
        [InlineData("CREATE TABLE #t (Name nvarchar(50)); SELECT | FROM #t", "Name", "nvarchar(50)")]
        public void P11_temp_table_column_types(string sqlWithCaret, string column, string expectedType) =>
            CompletionAssert.ItemDetail(sqlWithCaret, column, expectedType);

        [Theory]
        [InlineData("CREATE TABLE #t (Id int); ALTER TABLE #t ADD Name nvarchar(10); SELECT | FROM #t", "Name")]
        [InlineData("SELECT CAST(1 AS bigint) AS A INTO #r; SELECT | FROM #r", "A")]
        public void P11_script_local_mode_temp_table_columns(string sqlWithCaret, string expected) =>
            CompletionAssert.Contains(sqlWithCaret, Fixture.ScriptLocal, expected);

        // ---- P-12: EXEC parameter and EXECUTE AS handling ----

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |", new[] { "@From", "@Count" })]
        [InlineData("EXEC @rc = dbo.uspGetOrders |", new[] { "@CustomerId" })]
        [InlineData("EXECUTE AS |", new[] { "USER", "LOGIN", "CALLER" })]
        [InlineData("EXECUTE AS USER = 'u'; SELECT * FROM |", new[] { "Orders" })]
        [InlineData("CREATE PROC p WITH EXECUTE AS OWNER AS SELECT * FROM |", new[] { "Orders" })]
        [InlineData("EXEC dbo.uspGetOrders |", new[] { "@CustomerId", "@From", "@Count" })]
        [InlineData("EXECUTE dbo.uspGetOrders |", new[] { "@CustomerId", "@From", "@Count" })]
        [InlineData("EXEC dbo.uspAddOrder @CustomerId = 1, |", new[] { "@Lines" })]
        [InlineData("EXEC dbo.uspGetOrders @From = '2020-01-01', |", new[] { "@CustomerId", "@Count" })]
        [InlineData("EXEC |", new[] { "uspGetOrders" })]
        [InlineData("EXEC @rc = |", new[] { "uspGetOrders" })]
        [InlineData("CREATE PROC p WITH EXECUTE AS CALLER AS SELECT * FROM |", new[] { "Orders" })]
        public void P12_exec_contexts_offer_expected_items(string sqlWithCaret, string[] expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |", "@CustomerId")]
        [InlineData("EXECUTE AS |", "uspGetOrders")]
        [InlineData("EXEC dbo.uspAddOrder @CustomerId = 1, |", "@CustomerId")]
        [InlineData("EXEC dbo.uspGetOrders @From = '2020-01-01', |", "@From")]
        public void P12_exec_contexts_exclude_unexpected_items(string sqlWithCaret, string unexpected) => CompletionAssert.DoesNotContain(sqlWithCaret, unexpected);
    }
}
