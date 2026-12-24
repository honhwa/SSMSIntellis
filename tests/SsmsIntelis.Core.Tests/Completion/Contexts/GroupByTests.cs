using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>GROUP BY candidates, including the "All non-aggregated columns" helper (P-10).</summary>
    public class GroupByTests
    {
        private const string AllItem = "All non-aggregated columns";

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", new[] { "OrderId", "Status" })]
        [InlineData("select * from dbo.orders group by |", new[] { "OrderId" })]
        [InlineData("SELECT * FROM dbo.Orders o GROUP BY |", new[] { "o", "Status" })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status, |", new[] { "OrderId", "TotalDue" })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY S|", new[] { "Status" })]
        [InlineData("SELECT * FROM dbo.Orders o GROUP BY o.|", new[] { "Status", "OrderId" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1 GROUP BY |", new[] { "FirstName", "OrderId", "CustomerId" })]
        [InlineData("SELECT * FROM (SELECT CustomerId FROM dbo.Orders GROUP BY |) d", new[] { "OrderId", "Status" })]
        [InlineData("DECLARE @v int; SELECT * FROM dbo.Orders GROUP BY |", new[] { "@v" })]
        [InlineData("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", new[] { AllItem, "Status" })]
        public void GroupBy_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", new[] { "COUNT", "SUM", "ROW_NUMBER", "Orders" })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", new[] { AllItem })]
        [InlineData("select * from dbo.orders group by |", new[] { AllItem })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status, |", new[] { AllItem, "COUNT" })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY S|", new[] { AllItem })]
        [InlineData("SELECT * FROM dbo.Orders o GROUP BY o.|", new[] { AllItem })]
        public void GroupBy_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Fact]
        public void GroupBy_all_item_ranks_first() => CompletionAssert.First("SELECT Status FROM dbo.Orders GROUP BY |", AllItem);

        [Theory]
        [InlineData("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, CustomerId, SUM(TotalDue) FROM dbo.Orders GROUP BY |", "Status,CustomerId")]
        [InlineData("SELECT 1, Status FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT o.Status, MAX(o.TotalDue) FROM dbo.Orders o GROUP BY |", "o.Status")]
        public void GroupBy_all_insert_text_lists_non_aggregates(string text, string expectedWithoutSpaces)
        {
            var result = CompletionAssert.Run(text);
            CompletionAssert.Contains(text, AllItem);
            foreach (var item in result.Items)
            {
                if (item.DisplayText == AllItem)
                {
                    Assert.Equal(expectedWithoutSpaces, item.InsertText.Replace(" ", string.Empty));
                    return;
                }
            }
            Assert.Fail("item not found");
        }

        [Fact]
        public void GroupBy_windowed_function_is_skipped()
        {
            var result = CompletionAssert.Run("SELECT Status, COUNT(*) OVER () FROM dbo.Orders GROUP BY |");
            foreach (var item in result.Items)
            {
                if (item.DisplayText == AllItem)
                {
                    Assert.Equal("Status", item.InsertText);
                    return;
                }
            }
            Assert.Fail("item not found");
        }

        [Fact]
        public void GroupBy_same_column_from_two_sources_is_one_item_with_joined_detail()
            => CompletionAssert.ItemDetail("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1 GROUP BY |", "CustomerId", "o, c");
    }
}
