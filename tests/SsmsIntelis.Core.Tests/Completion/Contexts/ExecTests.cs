using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>EXEC target and argument candidates.</summary>
    public class ExecTests
    {
        [Theory]
        [InlineData("EXEC |", new[] { "uspGetOrders", "uspAddOrder", "dbo", "Sales", "hr", "Cust" })]
        [InlineData("exec |", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("DECLARE @rc int; EXEC |", new[] { "@rc" })]
        [InlineData("EXEC usp|", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("EXEC dbo.|", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("EXEC @rc = |", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) EXEC |", new[] { "uspGetOrders" })]
        [InlineData("EXECUTE AS |", new[] { "USER", "LOGIN", "CALLER", "OWNER", "SELF" })]
        [InlineData("EXEC dbo.uspGetOrders |", new[] { "@CustomerId", "@From", "@Count" })]
        [InlineData("exec dbo.uspgetorders |", new[] { "@CustomerId", "@From", "@Count" })]
        [InlineData("EXEC dbo.uspAddOrder |", new[] { "@CustomerId", "@Lines" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 1, |", new[] { "@From", "@Count" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |", new[] { "@From", "@Count" })]
        [InlineData("EXEC dbo.uspGetOrders @Cus|", new[] { "@CustomerId" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = |", new[] { "DEFAULT", "NULL" })]
        [InlineData("DECLARE @v int; EXEC dbo.uspGetOrders @CustomerId = |", new[] { "@v" })]
        [InlineData("DECLARE @v int; EXEC dbo.uspGetOrders |", new[] { "@v", "DEFAULT", "NULL" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 1 |", new[] { "OUTPUT", "OUT" })]
        public void Exec_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("EXEC |", new[] { "Orders", "Customers", "fnFullName", "vCustomerOrders" })]
        [InlineData("EXEC dbo.|", new[] { "Orders", "fnFullName", "Customers" })]
        [InlineData("EXECUTE AS |", new[] { "uspGetOrders", "uspAddOrder" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 1, |", new[] { "@CustomerId" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = |", new[] { "@From", "@Count" })]
        [InlineData("EXEC dbo.uspAddOrder |", new[] { "@From", "@Count" })]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', @From = '2020-01-01', |", new[] { "@CustomerId", "@From" })]
        public void Exec_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders |", "@CustomerId", "int")]
        [InlineData("EXEC dbo.uspGetOrders |", "@From", "date")]
        [InlineData("EXEC dbo.uspGetOrders |", "@Count", "int OUTPUT")]
        public void Exec_parameter_detail(string text, string display, string detail) => CompletionAssert.ItemDetail(text, display, detail);

        [Fact]
        public void Exec_procedures_rank_before_schemas() => CompletionAssert.Order("EXEC |", "uspAddOrder", "dbo");

        [Fact]
        public void Exec_parameters_rank_before_variables() => CompletionAssert.Order("DECLARE @zz int; EXEC dbo.uspGetOrders |", "@CustomerId", "@zz");
    }
}
