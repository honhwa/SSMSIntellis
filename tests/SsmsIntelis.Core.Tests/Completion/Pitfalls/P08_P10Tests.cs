using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    public class P08_P10Tests
    {
        // ---- P-08: clause-level filters ----

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", new[] { "ROW_NUMBER", "SUM", "COUNT" })]
        [InlineData("SELECT * FROM dbo.Orders WHERE |", new[] { "SUM", "RANK" })]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status, |", new[] { "ROW_NUMBER", "SUM", "RANK" })]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status = 1 AND |", new[] { "SUM", "ROW_NUMBER" })]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", new[] { "SUM", "ROW_NUMBER" })]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY Status HAVING |", new[] { "ROW_NUMBER", "RANK" })]
        [InlineData("SELECT ROW_NUMBER() OVER (PARTITION BY |", new[] { "ROW_NUMBER", "SUM" })]
        public void P08_clause_excludes_aggregate_and_window_functions(string sqlWithCaret, string[] unexpected) => CompletionAssert.DoesNotContain(sqlWithCaret, unexpected);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status) VALUES (1, 2, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (|")]
        [InlineData("INSERT dbo.Orders (CustomerId) VALUES (|")]
        public void P08_no_columns_inside_values_list(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret);

        [Fact]
        public void P08_having_offers_aggregates_but_not_windows()
        {
            CompletionAssert.Contains("SELECT Status FROM dbo.Orders GROUP BY Status HAVING |", "SUM");
        }

        [Fact]
        public void P08_group_by_still_offers_columns() => CompletionAssert.Contains("SELECT * FROM dbo.Orders GROUP BY |", "OrderId");

        // ---- P-09: duplicate columns ----

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId", "OrderId", "o, l")]
        [InlineData("SELECT | FROM hr.Employees e JOIN hr.Employees m ON m.EmployeeId = e.ManagerId", "FullName", "e, m")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.CustomerId", "CustomerId", "o, c")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId WHERE |", "OrderId", "o, l")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId ORDER BY |", "OrderId", "o, l")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.Orders o2 ON o2.OrderId = o.OrderId", "Status", "o, o2")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId JOIN dbo.Products p ON p.ProductId = l.ProductId", "ProductId", "l, p")]
        public void P09_ambiguous_column_collapses_to_one_item_with_source_detail(string sqlWithCaret, string column, string detail)
        {
            PitfallHelpers.ExactlyOnce(sqlWithCaret, column);
            CompletionAssert.ItemDetail(sqlWithCaret, column, detail);
        }

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", "OrderId")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId", "Status")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.OrderLines l ON l.OrderId = o.OrderId", "Qty")]
        public void P09_unambiguous_column_appears_once(string sqlWithCaret, string column) => PitfallHelpers.ExactlyOnce(sqlWithCaret, column);

        // ---- P-10: GROUP BY "All non-aggregated columns" ----

        [Fact]
        public void P10_first_item_is_all_non_aggregated_columns() =>
            CompletionAssert.First("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", "All non-aggregated columns");

        [Theory]
        [InlineData("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT CustomerId, Status, SUM(TotalDue), STRING_AGG(Status, ','), JSON_OBJECTAGG(Status:TotalDue) FROM dbo.Orders GROUP BY |", "CustomerId, Status")]
        [InlineData("SELECT CustomerId, COUNT(*) OVER () FROM dbo.Orders GROUP BY |", "CustomerId")]
        [InlineData("SELECT CustomerId, AVG(TotalDue) FROM dbo.Orders GROUP BY |", "CustomerId")]
        [InlineData("SELECT Status, MIN(TotalDue), MAX(TotalDue) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, COUNT_BIG(*) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, JSON_ARRAYAGG(OrderId) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT Status, STRING_AGG(CustomerId, ',') FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT 1, Status, COUNT(*) FROM dbo.Orders GROUP BY |", "Status")]
        [InlineData("SELECT o.Status, COUNT(*) FROM dbo.Orders o GROUP BY |", "o.Status")]
        public void P10_insert_text_lists_only_non_aggregates(string sqlWithCaret, string expectedInsertText) =>
            CompletionAssert.ItemInsertText(sqlWithCaret, "All non-aggregated columns", expectedInsertText);

        [Theory]
        [InlineData("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY Status, |")]
        [InlineData("SELECT CustomerId, Status, COUNT(*) FROM dbo.Orders GROUP BY CustomerId, |")]
        [InlineData("SELECT Status, COUNT(*) FROM dbo.Orders GROUP BY St|")]
        public void P10_item_not_offered_after_comma_or_with_filter(string sqlWithCaret) =>
            CompletionAssert.DoesNotContain(sqlWithCaret, "All non-aggregated columns");
    }
}
