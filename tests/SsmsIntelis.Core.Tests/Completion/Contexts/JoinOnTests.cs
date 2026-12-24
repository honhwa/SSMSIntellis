using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>JOIN ... ON candidates: FK conditions (matcher-ranker.md section 4) and the ON-visibility rule.</summary>
    public class JoinOnTests
    {
        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", new[] { "o.CustomerId = c.CustomerId", "o", "c", "OrderId", "FirstName" })]
        [InlineData("SELECT * FROM dbo.Customers c JOIN dbo.Orders o ON |", new[] { "c.CustomerId = o.CustomerId" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON |", new[] { "o.OrderId = l.OrderId" })]
        [InlineData("SELECT * FROM dbo.OrderLines l JOIN dbo.Products p ON |", new[] { "l.ProductId = p.ProductId" })]
        [InlineData("SELECT * FROM dbo.Products p JOIN dbo.Categories c ON |", new[] { "p.CategoryId = c.CategoryId" })]
        [InlineData("SELECT * FROM Sales.SalesPeople sp JOIN Sales.Regions r ON |", new[] { "sp.RegionId = r.RegionId" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId JOIN dbo.Products p ON |", new[] { "l.ProductId = p.ProductId", "o", "l", "p" })]
        [InlineData("SELECT * FROM dbo.Customers c JOIN dbo.vCustomerOrders v ON |", new[] { "c.CustomerId = v.CustomerId" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId AND |", new[] { "Status", "o", "c" })]
        [InlineData("SELECT * FROM hr.Employees e JOIN hr.Employees m ON |", new[] { "e.ManagerId = m.EmployeeId", "e.EmployeeId = m.ManagerId" })]
        [InlineData("select * from dbo.orders as o inner join dbo.customers as c on |", new[] { "o.CustomerId = c.CustomerId" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON Cust|", new[] { "CustomerId" })]
        public void JoinOn_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON | JOIN dbo.OrderLines l ON 1 = 1", new[] { "l", "LineNo", "Qty" })]
        [InlineData("SELECT * FROM a JOIN dbo.Orders o ON | JOIN dbo.Customers c ON 1 = 1", new[] { "c", "FirstName" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", new[] { "COUNT", "ROW_NUMBER", "SUM" })]
        [InlineData("SELECT * FROM (SELECT 1 x) d JOIN dbo.Customers c ON |", new[] { "d.x = c.x" })]
        public void JoinOn_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON |", "o.OrderId = l.OrderId")]
        public void JoinOn_foreign_key_condition_ranks_first(string text, string expectedFirst) => CompletionAssert.First(text, expectedFirst);

        [Fact]
        public void JoinOn_self_join_fk_orientation_ranks_first() => CompletionAssert.First("SELECT * FROM hr.Employees e JOIN hr.Employees m ON |", "e.ManagerId = m.EmployeeId");

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId", "FK_Orders_Customers")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON |", "o.OrderId = l.OrderId", "FK_OrderLines_Orders")]
        [InlineData("SELECT * FROM dbo.Customers c JOIN dbo.vCustomerOrders v ON |", "c.CustomerId = v.CustomerId", "same name")]
        public void JoinOn_condition_detail(string text, string display, string detail) => CompletionAssert.ItemDetail(text, display, detail);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId")]
        public void JoinOn_condition_insert_text_equals_display(string text, string display) => CompletionAssert.ItemInsertText(text, display, display);

        [Fact]
        public void JoinOn_context_kind() => CompletionAssert.ContextIs("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", ContextKind.JoinOn);
    }
}
