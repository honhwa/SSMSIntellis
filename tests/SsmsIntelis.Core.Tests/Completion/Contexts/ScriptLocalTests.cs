using SsmsIntelis.Core.Catalog;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Script-local mode (no catalog): script symbols and built-ins still work, catalog objects never appear.</summary>
    public class ScriptLocalTests
    {
        private static readonly ISchemaCatalog L = Fixture.ScriptLocal;

        [Theory]
        [InlineData("|", new[] { "SELECT", "INSERT", "DECLARE" })]
        [InlineData("SELECT |", new[] { "DISTINCT", "TOP", "CASE", "GETDATE", "COUNT", "@@ROWCOUNT" })]
        [InlineData("SELECT * FROM |", new[] { "STRING_SPLIT", "OPENJSON" })]
        [InlineData("CREATE TABLE #t (a int); SELECT * FROM |", new[] { "#t" })]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT | FROM #t", new[] { "a", "b", "GETDATE" })]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT t.| FROM #t t", new[] { "a", "b" })]
        [InlineData("WITH c AS (SELECT 1 AS x) SELECT * FROM |", new[] { "c" })]
        [InlineData("WITH c AS (SELECT 1 AS x) SELECT | FROM c", new[] { "x" })]
        [InlineData("SELECT | FROM (SELECT 1 AS x, 2 AS y) d", new[] { "x", "y", "d" })]
        [InlineData("SELECT d.| FROM (SELECT 1 AS x) d", new[] { "x" })]
        [InlineData("DECLARE @v int; SELECT @|", new[] { "@v", "@@ERROR" })]
        [InlineData("DECLARE @t TABLE (c1 int); SELECT | FROM @t", new[] { "c1" })]
        [InlineData("DECLARE @t TABLE (c1 int); SELECT * FROM |", new[] { "@t" })]
        [InlineData("DECLARE @x |", new[] { "int", "varchar", "TABLE" })]
        [InlineData("SELECT CAST(1 AS |", new[] { "int" })]
        [InlineData("CREATE TABLE #t (a int); INSERT INTO |", new[] { "#t" })]
        [InlineData("CREATE TABLE #t (a int, b int); INSERT INTO #t (|", new[] { "a", "b" })]
        [InlineData("SELECT * FROM a JOIN b ON |", new[] { "GETDATE" })]
        [InlineData("SELECT * FROM #a a JOIN #b b ON |", new[] { "a", "b" })]
        [InlineData("EXECUTE AS |", new[] { "USER", "LOGIN" })]
        [InlineData("SET NOCOUNT |", new[] { "ON", "OFF" })]
        public void ScriptLocal_contains(string text, string[] expected) => CompletionAssert.Contains(text, L, expected);

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", new[] { "OrderId", "Orders", "Customers" })]
        [InlineData("SELECT * FROM |", new[] { "Orders", "Customers", "dbo", "Sales", "IntelisTest", "master" })]
        [InlineData("EXEC |", new[] { "uspGetOrders", "uspAddOrder", "dbo" })]
        [InlineData("EXEC dbo.uspGetOrders |", new[] { "@CustomerId", "@From" })]
        [InlineData("INSERT INTO |", new[] { "Orders", "Customers" })]
        [InlineData("CREATE TABLE #t (a int); DROP TABLE #t; SELECT * FROM |", new[] { "#t" })]
        [InlineData("DECLARE @x int;\nGO\nSELECT @|", new[] { "@x" })]
        public void ScriptLocal_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, L, unexpected);

        [Theory]
        [InlineData("SELECT * FROM dbo.|")]
        [InlineData("SELECT o.| FROM dbo.Orders o")]
        [InlineData("USE |")]
        [InlineData("SELECT 'abc|'")]
        [InlineData("-- SELECT |")]
        public void ScriptLocal_empty(string text) => CompletionAssert.Empty(text, L);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |")]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |")]
        [InlineData("INSERT INTO dbo.Orders (|")]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = |")]
        [InlineData("UPDATE o SET o.| FROM dbo.Orders o")]
        [InlineData("SELECT * FROM IntelisTest.dbo.|")]
        [InlineData("SELECT * FROM [dbo].[Ord|")]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.| = s.CustomerId")]
        public void ScriptLocal_never_errors(string text) => Assert.NotNull(CompletionAssert.Run(text, L));
    }
}
