using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Candidate content at object-reference positions (IntelisTest fixture).</summary>
    public class ObjectRefTests
    {
        [Theory]
        [InlineData("SELECT * FROM |", new[] { "Customers", "Orders", "OrderLines", "vCustomerOrders", "Cust", "fnOrdersByCustomer", "dbo", "Sales", "hr", "IntelisTest", "Regions", "Employees" })]
        [InlineData("SELECT * FROM Sales.|", new[] { "Regions", "SalesPeople", "Orders" })]
        [InlineData("SELECT * FROM hr.|", new[] { "Employees" })]
        [InlineData("SELECT * FROM dbo.|", new[] { "Customers", "Cust", "vCustomerOrders", "fnOrdersByCustomer", "TBL_Contact", "Invoices" })]
        [InlineData("SELECT * FROM IntelisTest.|", new[] { "dbo", "Sales", "hr" })]
        [InlineData("SELECT * FROM IntelisTest.dbo.|", new[] { "Orders", "Customers" })]
        [InlineData("SELECT * FROM IntelisTest..|", new[] { "Orders", "Customers" })]
        [InlineData("SELECT * FROM [dbo].[Ord|", new[] { "Orders", "OrderLines" })]
        [InlineData("SELECT * FROM Stra|", new[] { "Straße" })]
        [InlineData("WITH c AS (SELECT 1 x) SELECT * FROM |", new[] { "c" })]
        [InlineData("CREATE TABLE #t (a int); SELECT * FROM |", new[] { "#t" })]
        [InlineData("DECLARE @tv TABLE (a int); SELECT * FROM |", new[] { "@tv" })]
        [InlineData("SELECT * FROM dbo.Orders CROSS APPLY |", new[] { "fnOrdersByCustomer", "dbo" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN |", new[] { "Customers", "vCustomerOrders" })]
        [InlineData("DROP PROCEDURE |", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("TRUNCATE TABLE |", new[] { "Orders", "Customers" })]
        [InlineData("MERGE |", new[] { "Orders", "Customers" })]
        [InlineData("MERGE dbo.Orders AS t USING |", new[] { "Customers", "vCustomerOrders" })]
        [InlineData("UPDATE |", new[] { "Orders", "Cust" })]
        [InlineData("DELETE FROM |", new[] { "Orders", "Cust" })]
        [InlineData("INSERT INTO |", new[] { "Orders", "Cust" })]
        public void ObjectRef_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT * FROM |", new[] { "uspGetOrders", "uspAddOrder", "fnFullName", "OrderIdList", "CustomerId" })]
        [InlineData("SELECT * FROM dbo.|", new[] { "Regions", "Sales", "hr", "uspGetOrders", "fnFullName" })]
        [InlineData("SELECT * FROM Sales.|", new[] { "Customers", "vCustomerOrders" })]
        [InlineData("SELECT * FROM IntelisTest.dbo.|", new[] { "Regions", "Employees" })]
        [InlineData("UPDATE |", new[] { "fnOrdersByCustomer", "uspGetOrders" })]
        [InlineData("DELETE FROM |", new[] { "fnOrdersByCustomer" })]
        [InlineData("INSERT INTO |", new[] { "fnOrdersByCustomer" })]
        [InlineData("SELECT * FROM dbo.Orders CROSS APPLY |", new[] { "Orders", "Customers" })]
        [InlineData("DROP PROCEDURE |", new[] { "Orders", "Customers", "fnFullName" })]
        [InlineData("TRUNCATE TABLE |", new[] { "vCustomerOrders" })]
        [InlineData("CREATE TABLE #t (a int); DROP TABLE #t; SELECT * FROM |", new[] { "#t" })]
        [InlineData("DECLARE @v int; SELECT * FROM |", new[] { "@v" })]
        [InlineData("SELECT * FROM Ord|", new[] { "Customers", "Regions" })]
        public void ObjectRef_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("SELECT * FROM Northwind.|")]
        [InlineData("SELECT * FROM NoSuchSchema.|")]
        public void ObjectRef_unknown_qualifier_gives_nothing(string text) => CompletionAssert.Empty(text);
    }
}
