using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>INSERT target, column list and VALUES candidates.</summary>
    public class InsertTests
    {
        [Theory]
        [InlineData("INSERT INTO dbo.Orders (|", new[] { "OrderId", "CustomerId", "OrderDate", "Status", "TotalDue" })]
        [InlineData("insert into dbo.orders (|", new[] { "CustomerId", "Status" })]
        [InlineData("INSERT INTO Orders (|", new[] { "OrderDate" })]
        [InlineData("INSERT INTO Sales.Orders (|", new[] { "SalesOrderId", "SalesPersonId", "Amount" })]
        [InlineData("INSERT INTO dbo.OrderLines (|", new[] { "OrderId", "LineNo", "ProductId", "Qty", "UnitPrice" })]
        [InlineData("INSERT INTO dbo.Accounts (|", new[] { "AccountId", "Balance" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, |", new[] { "Status", "TotalDue", "OrderId" })]
        [InlineData("INSERT INTO dbo.Orders (customerid, |", new[] { "Status" })]
        [InlineData("INSERT INTO dbo.Cust (|", new[] { "FirstName", "Email" })]
        [InlineData("INSERT INTO dbo.vCustomerOrders (|", new[] { "OrderCount" })]
        [InlineData("CREATE TABLE #t (a int, b int); INSERT INTO #t (|", new[] { "a", "b" })]
        [InlineData("DECLARE @t TABLE (a int); INSERT INTO @t (|", new[] { "a" })]
        [InlineData("INSERT INTO dbo.Orders (Cust|", new[] { "CustomerId" })]
        [InlineData("INSERT INTO |", new[] { "Orders", "Customers", "Cust", "dbo", "Sales" })]
        [InlineData("INSERT INTO dbo.|", new[] { "Orders", "Customers", "vCustomerOrders" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) SELECT | FROM dbo.Customers", new[] { "FirstName", "Email" })]
        [InlineData("DECLARE @x int; INSERT INTO dbo.Orders (CustomerId) VALUES (@|", new[] { "@x" })]
        public void Insert_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (|", new[] { "RowVer", "Customers" })]
        [InlineData("INSERT INTO dbo.OrderLines (|", new[] { "LineTotal" })]
        [InlineData("INSERT INTO dbo.Accounts (|", new[] { "ValidFrom", "ValidTo" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, |", new[] { "CustomerId" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status, |", new[] { "CustomerId", "Status" })]
        [InlineData("INSERT INTO Sales.Orders (|", new[] { "OrderDate" })]
        [InlineData("INSERT INTO |", new[] { "fnOrdersByCustomer", "uspAddOrder" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) SELECT | FROM dbo.Customers", new[] { "TotalDue" })]
        public void Insert_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (|")]
        [InlineData("INSERT INTO dbo.Nope (|")]
        public void Insert_empty(string text) => CompletionAssert.Empty(text);
    }
}
