using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Candidate content at column positions (IntelisTest fixture).</summary>
    public class ColumnRefTests
    {
        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", new[] { "OrderId", "CustomerId", "OrderDate", "Status", "TotalDue", "RowVer", "COUNT", "ROW_NUMBER", "GETDATE", "@@ROWCOUNT" })]
        [InlineData("select | from DBO.ORDERS", new[] { "OrderId", "TotalDue" })]
        [InlineData("SELECT | FROM [dbo].[Customers]", new[] { "FirstName", "Email", "CreatedAt" })]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1", new[] { "o", "c", "OrderId", "FirstName" })]
        [InlineData("WITH c AS (SELECT 1 x) SELECT | FROM c", new[] { "x" })]
        [InlineData("WITH c AS (SELECT OrderId AS Id FROM dbo.Orders) SELECT | FROM c", new[] { "Id" })]
        [InlineData("WITH c (p, q) AS (SELECT 1, 2) SELECT | FROM c", new[] { "p", "q" })]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT | FROM #t", new[] { "a", "b" })]
        [InlineData("DECLARE @tv TABLE (a int, b int); SELECT | FROM @tv", new[] { "a", "b" })]
        [InlineData("SELECT | FROM dbo.Cust", new[] { "CustomerId", "FirstName", "Email" })]
        [InlineData("SELECT | FROM dbo.vCustomerOrders", new[] { "CustomerId", "OrderCount" })]
        [InlineData("SELECT | FROM dbo.fnOrdersByCustomer(1) f", new[] { "OrderId", "OrderDate", "f" })]
        [InlineData("SELECT | FROM (SELECT OrderId, Status AS St FROM dbo.Orders) d", new[] { "OrderId", "St", "d" })]
        [InlineData("SELECT | FROM (SELECT * FROM dbo.Orders) d", new[] { "OrderDate", "TotalDue" })]
        [InlineData("SELECT | FROM (VALUES (1, 'x')) v(Id, Name)", new[] { "Id", "Name" })]
        [InlineData("SELECT | FROM STRING_SPLIT('a,b', ',') s", new[] { "value" })]
        [InlineData("SELECT | FROM dbo.Accounts", new[] { "AccountId", "ValidFrom" })]
        [InlineData("SELECT | FROM dbo.OrderLines", new[] { "LineTotal", "LineNo" })]
        [InlineData("SELECT CAST(1 AS bigint) AS A, o.OrderDate INTO #r FROM dbo.Orders o; SELECT | FROM #r", new[] { "A", "OrderDate" })]
        [InlineData("CREATE TABLE #t (Id int, Name nvarchar(50)); ALTER TABLE #t ADD Age int; SELECT | FROM #t", new[] { "Id", "Name", "Age" })]
        [InlineData("DECLARE @v int; SELECT | FROM dbo.Orders", new[] { "@v" })]
        [InlineData("SELECT * FROM dbo.Orders WHERE |", new[] { "Status", "GETDATE", "@@ROWCOUNT" })]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY Status HAVING |", new[] { "COUNT", "SUM", "Status" })]
        [InlineData("SELECT * FROM dbo.Orders o ORDER BY |", new[] { "o", "Status", "COUNT" })]
        [InlineData("DECLARE @n int; SELECT TOP (|) * FROM dbo.Orders", new[] { "@n" })]
        [InlineData("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE |)", new[] { "LineNo", "Qty", "OrderDate", "TotalDue", "l", "o" })]
        [InlineData("SELECT * FROM dbo.Orders o CROSS APPLY OPENJSON(o.Status) WITH (Id2 int, Nm nvarchar(50)) j WHERE |", new[] { "Id2", "Nm" })]
        [InlineData("UPDATE dbo.Orders SET Status = 1 WHERE |", new[] { "OrderId", "Status" })]
        [InlineData("UPDATE dbo.Orders SET |", new[] { "Status", "TotalDue" })]
        [InlineData("DELETE FROM dbo.Orders WHERE |", new[] { "OrderId" })]
        [InlineData("SELECT CAST(| AS int) FROM dbo.Orders", new[] { "OrderId" })]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status = 1 AND |", new[] { "OrderId" })]
        [InlineData("SELECT OrderId AS Oid, Status AS St FROM dbo.Orders ORDER BY |", new[] { "Oid", "St" })]
        public void ColumnRef_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", new[] { "Orders", "Customers", "FirstName" })]
        [InlineData("SELECT | FROM dbo.Accounts", new[] { "ValidTo" })]
        [InlineData("SELECT * FROM dbo.Orders WHERE |", new[] { "COUNT", "SUM", "ROW_NUMBER" })]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY Status HAVING |", new[] { "ROW_NUMBER" })]
        [InlineData("WITH c AS (SELECT OrderId AS Id FROM dbo.Orders) SELECT | FROM c", new[] { "Status", "OrderId" })]
        [InlineData("CREATE TABLE #t (Id int, Name nvarchar(50)); ALTER TABLE #t DROP COLUMN Name; SELECT | FROM #t", new[] { "Name" })]
        [InlineData("SELECT | FROM dbo.fnOrdersByCustomer(1) f", new[] { "Status", "TotalDue" })]
        [InlineData("SELECT | FROM (SELECT OrderId, Status AS St FROM dbo.Orders) d", new[] { "TotalDue" })]
        [InlineData("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE |)", new[] { "FirstName" })]
        [InlineData("SELECT * FROM (SELECT | FROM dbo.Orders) d", new[] { "FirstName" })]
        [InlineData("SELECT ROW_NUMBER() OVER (PARTITION BY |", new[] { "ROW_NUMBER" })]
        [InlineData("SELECT OrderId AS Oid FROM dbo.Orders WHERE |", new[] { "Oid" })]
        [InlineData("SELECT OrderId AS Oid, ROW_NUMBER() OVER (ORDER BY |) FROM dbo.Orders", new[] { "Oid" })]
        [InlineData("SELECT TOP (|) * FROM dbo.Orders", new[] { "OrderId", "COUNT" })]
        [InlineData("DECLARE @x int;\nGO\nSELECT | FROM dbo.Orders", new[] { "@x" })]
        public void ColumnRef_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("SELECT | FROM dbo.Customers", "FirstName", "nvarchar(50)")]
        [InlineData("SELECT | FROM dbo.Customers", "Email", "nvarchar(200)")]
        [InlineData("SELECT | FROM dbo.Orders", "OrderId", "int")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1", "CustomerId", "o, c")]
        public void ColumnRef_item_detail(string text, string display, string detail) => CompletionAssert.ItemDetail(text, display, detail);

        [Theory]
        [InlineData("SELECT TOP (|) * FROM dbo.Orders")]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status IN (|")]
        public void ColumnRef_context_kind(string text) => CompletionAssert.ContextIs(text, ContextKind.ColumnRef);

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", "ProductId", "OrderId")]
        public void ColumnRef_columns_of_inner_block_not_in_outer(string text, string unexpected, string expected)
        {
            CompletionAssert.DoesNotContain(text, unexpected);
            CompletionAssert.Contains(text, expected);
        }

        [Fact]
        public void ColumnRef_correlated_inner_block_ranks_before_parent()
            => CompletionAssert.Order("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE |)", "ProductId", "TotalDue");

        [Fact]
        public void ColumnRef_unknown_table_never_errors()
            => Assert.NotNull(CompletionAssert.Run("SELECT | FROM dbo.NoSuchTable"));
    }
}
