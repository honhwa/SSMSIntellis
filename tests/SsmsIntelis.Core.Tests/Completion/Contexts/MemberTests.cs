using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Member resolution after a dot (scopes-symbols.md / matcher-ranker.md section 2), OUTPUT and MERGE.</summary>
    public class MemberTests
    {
        [Theory]
        [InlineData("SELECT o.| FROM dbo.Orders o", new[] { "OrderId", "CustomerId", "OrderDate", "RowVer" })]
        [InlineData("SELECT o.| FROM dbo.Orders AS o", new[] { "OrderId", "Status" })]
        [InlineData("SELECT c.| FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1", new[] { "FirstName", "LastName" })]
        [InlineData("SELECT f.| FROM dbo.fnOrdersByCustomer(1) f", new[] { "OrderId", "OrderDate" })]
        [InlineData("SELECT * FROM dbo.fnOrdersByCustomer(1) f WHERE f.|", new[] { "OrderDate" })]
        [InlineData("SELECT c.| FROM dbo.Cust c", new[] { "CustomerId", "Email" })]
        [InlineData("SELECT v.| FROM dbo.vCustomerOrders v", new[] { "OrderCount" })]
        [InlineData("WITH c AS (SELECT 1 x) SELECT c.| FROM c", new[] { "x" })]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT t.| FROM #t t", new[] { "a", "b" })]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT #t.| FROM #t", new[] { "a", "b" })]
        [InlineData("DECLARE @tv TABLE (a int); SELECT t.| FROM @tv t", new[] { "a" })]
        [InlineData("SELECT dbo.Orders.| FROM dbo.Orders", new[] { "OrderId", "Status" })]
        [InlineData("SELECT * FROM dbo.Orders o WHERE o.|", new[] { "Status" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.|", new[] { "CustomerId" })]
        [InlineData("SELECT d.| FROM (SELECT OrderId, Status AS St FROM dbo.Orders) d", new[] { "OrderId", "St" })]
        [InlineData("SELECT d.| FROM (SELECT * FROM dbo.Orders) d", new[] { "TotalDue" })]
        [InlineData("SELECT v.| FROM (VALUES (1, 'x')) v(Id, Name)", new[] { "Id", "Name" })]
        [InlineData("UPDATE o SET o.| FROM dbo.Orders o", new[] { "Status", "TotalDue" })]
        [InlineData("UPDATE dbo.Orders SET Status = 1 OUTPUT inserted.|", new[] { "OrderId", "Status" })]
        [InlineData("UPDATE dbo.Orders SET Status = 1 OUTPUT deleted.|", new[] { "OrderId", "Status" })]
        [InlineData("DELETE FROM dbo.Orders OUTPUT deleted.|", new[] { "OrderId", "TotalDue" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) OUTPUT inserted.| VALUES (1)", new[] { "OrderId", "CustomerId" })]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.| = s.CustomerId", new[] { "OrderId", "Status" })]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.CustomerId = s.|", new[] { "FirstName", "Email" })]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.CustomerId = s.CustomerId WHEN MATCHED THEN UPDATE SET t.Status = s.|", new[] { "FirstName" })]
        [InlineData("SELECT dbo.| ", new[] { "fnFullName", "fnOrdersByCustomer" })]
        [InlineData("SELECT * FROM sys.|", new[] { "objects", "tables", "columns" })]
        [InlineData("SELECT * FROM INFORMATION_SCHEMA.|", new[] { "COLUMNS" })]
        [InlineData("SELECT o.| FROM sys.objects o", new[] { "name", "object_id", "type" })]
        [InlineData("EXEC sys.|", new[] { "sp_executesql" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON o.| JOIN dbo.Products p ON 1 = 1", new[] { "OrderId" })]
        [InlineData("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = o.|)", new[] { "OrderDate" })]
        public void Member_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT o.| FROM dbo.Orders o", new[] { "FirstName", "Orders" })]
        [InlineData("SELECT c.| FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1", new[] { "Status", "OrderId" })]
        [InlineData("SELECT f.| FROM dbo.fnOrdersByCustomer(1) f", new[] { "Status", "TotalDue" })]
        [InlineData("SELECT d.| FROM (SELECT OrderId, Status AS St FROM dbo.Orders) d", new[] { "TotalDue" })]
        [InlineData("SELECT dbo.| ", new[] { "Orders", "Customers", "OrderId" })]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.| = s.CustomerId", new[] { "FirstName" })]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.CustomerId = s.|", new[] { "Status" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON o.| JOIN dbo.Products p ON 1 = 1", new[] { "ListPrice", "Qty" })]
        public void Member_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("SELECT zz.| FROM dbo.Orders o")]
        [InlineData("SELECT a.b.c.| FROM dbo.Orders o")]
        [InlineData("SELECT Northwind.| FROM dbo.Orders o")]
        public void Member_unknown_qualifier_gives_nothing(string text) => CompletionAssert.Empty(text);
    }
}
