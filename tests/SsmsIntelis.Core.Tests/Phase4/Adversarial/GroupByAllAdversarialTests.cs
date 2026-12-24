using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-10 under Phase 4 defaults (all expanders on): "All non-aggregated columns" detection per aggregate.</summary>
    public class GroupByAllAdversarialTests
    {
        private const string All = "All non-aggregated columns";

        private static InMemorySchemaCatalog WithUdfAggregate()
        {
            var c = new InMemorySchemaCatalog("Main");
            int o = c.AddObject("dbo", "Orders", ObjectKinds.Table);
            c.AddColumn(o, "Status", "tinyint");
            c.AddColumn(o, "TotalDue", "money");
            c.AddColumn(o, "CustomerId", "int");
            c.AddObject("dbo", "MyAgg", ObjectKinds.AggregateFunction);
            return c;
        }

        [Theory]
        [InlineData("SELECT Status, JSON_OBJECTAGG(Status:TotalDue) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, JSON_ARRAYAGG(OrderId) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, STRING_AGG(CustomerId, ',') FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, APPROX_COUNT_DISTINCT(CustomerId) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, GROUPING(Status) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, SUM(TotalDue) OVER () FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, (SELECT MAX(OrderId) FROM dbo.Orders) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, (SELECT MAX(o2.OrderId) FROM dbo.Orders o2 WHERE o2.Status = Status) AS m FROM dbo.Orders GROUP BY |", "Status")]
        public void P10_aggregate_kinds_are_not_grouped(string sqlWithCaret, string expected) =>
            Assert.Equal(expected, Insert(sqlWithCaret, All));

        [Fact]
        public void P10_udf_aggregate_is_not_grouped() =>
            Assert.Equal("Status", Insert("SELECT Status, dbo.MyAgg(TotalDue) FROM dbo.Orders GROUP BY |", All, WithUdfAggregate()));

        [Fact]
        public void P10_udf_aggregate_only_select_list_gives_no_item() =>
            CompletionAssert.DoesNotContain("SELECT dbo.MyAgg(TotalDue) FROM dbo.Orders GROUP BY |", WithUdfAggregate(), All);

        [Fact]
        public void P10_only_windowed_aggregate_gives_no_item() =>
            CompletionAssert.DoesNotContain("SELECT SUM(TotalDue) OVER () FROM dbo.Orders GROUP BY |", All);

        [Fact]
        public void P10_only_nested_subquery_gives_no_item() =>
            CompletionAssert.DoesNotContain("SELECT (SELECT MAX(OrderId) FROM dbo.Orders) FROM dbo.Orders GROUP BY |", All);

        [Fact]
        public void P10_all_kinds_together_keep_only_plain_columns() =>
            Assert.Equal("CustomerId, Status", Insert(
                "SELECT CustomerId, JSON_OBJECTAGG(Status:TotalDue), JSON_ARRAYAGG(OrderId), STRING_AGG(Status, ','), APPROX_COUNT_DISTINCT(OrderId), GROUPING(Status), SUM(TotalDue) OVER (), (SELECT MAX(OrderId) FROM dbo.Orders), Status FROM dbo.Orders GROUP BY |", All));

        [Fact]
        public void P10_item_is_first_and_has_no_plan()
        {
            CompletionItem item = Item("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", All);
            Assert.Null(item.Plan);
            CompletionAssert.First("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", All);
        }

        [Fact]
        public void P10_no_function_gets_parentheses_in_group_by_all()
        {
            // Function parentheses (E3) must never leak into the GroupByAll text.
            string t = Insert("SELECT Status, STRING_AGG(CustomerId, ',') FROM dbo.Orders GROUP BY |", All);
            Assert.DoesNotContain("(", t);
        }
    }
}
