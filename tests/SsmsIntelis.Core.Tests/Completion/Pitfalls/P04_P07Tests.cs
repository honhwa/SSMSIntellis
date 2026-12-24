using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    public class P04_P07Tests
    {
        private const string Exists = "SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE ";

        // ---- P-04: inner and outer scopes ----

        [Fact]
        public void P04_subquery_offers_inner_and_outer_columns() => CompletionAssert.Contains(Exists + "l.OrderId = |)", "LineNo", "CustomerId");

        [Fact]
        public void P04_inner_columns_rank_before_outer_columns() => CompletionAssert.Order(Exists + "l.OrderId = |)", "LineNo", "CustomerId");

        [Fact]
        public void P04_outer_alias_member_inside_subquery() => CompletionAssert.Contains(Exists + "l.OrderId = o.|)", "TotalDue");

        [Fact]
        public void P04_where_in_subquery_sees_both_scopes() => CompletionAssert.Contains(Exists + "|)", "LineNo", "TotalDue", "OrderId");

        [Fact]
        public void P04_inner_alias_member_offers_only_inner_columns()
        {
            CompletionAssert.Contains(Exists + "l.|)", "Qty", "LineNo");
            CompletionAssert.DoesNotContain(Exists + "l.|)", "TotalDue");
        }

        [Fact]
        public void P04_outer_and_inner_aliases_are_offered() => CompletionAssert.Contains(Exists + "|)", "o", "l");

        [Fact]
        public void P04_in_subquery_correlated_outer_member() =>
            CompletionAssert.Contains("SELECT * FROM dbo.Customers c WHERE c.CustomerId IN (SELECT o.CustomerId FROM dbo.Orders o WHERE o.CustomerId = c.|)", "Email");

        [Fact]
        public void P04_scalar_subquery_in_select_list_sees_outer_alias() =>
            CompletionAssert.Contains("SELECT (SELECT COUNT(*) FROM dbo.OrderLines l WHERE l.OrderId = o.|) FROM dbo.Orders o", "OrderDate");

        [Fact]
        public void P04_derived_table_select_list_sees_its_own_source() =>
            CompletionAssert.Contains("SELECT * FROM (SELECT | FROM dbo.Orders) d", "OrderId");

        // ---- P-05: UPDATE / DELETE targets ----

        [Theory]
        [InlineData("UPDATE a SET a.| FROM dbo.Orders a", "Status")]
        [InlineData("UPDATE Orders SET |", "Status")]
        [InlineData("DELETE o FROM dbo.Orders o WHERE o.|", "OrderDate")]
        [InlineData("UPDATE dbo.Orders SET Status = 1 WHERE |", "OrderId")]
        [InlineData("UPDATE o SET | FROM dbo.Orders o", "Status")]
        [InlineData("UPDATE o SET o.Status = 1 FROM dbo.Orders o WHERE o.|", "TotalDue")]
        [InlineData("DELETE FROM dbo.Orders WHERE |", "OrderId")]
        [InlineData("UPDATE Sales.Orders SET |", "Amount")]
        [InlineData("UPDATE Orders SET Status = 1 WHERE |", "OrderId")]
        [InlineData("DELETE o FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.|", "Status")]
        public void P05_dml_target_columns_resolve(string sqlWithCaret, string expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        // ---- P-06: VALUES / APPLY / OPENJSON scope columns ----

        [Theory]
        [InlineData("SELECT v.| FROM (VALUES (1, 'x')) v(c1, c2)", new[] { "c1", "c2" })]
        [InlineData("SELECT x.| FROM dbo.Orders o CROSS APPLY (VALUES (o.OrderId)) x(Id)", new[] { "Id" })]
        [InlineData("SELECT j.| FROM dbo.Customers c CROSS APPLY OPENJSON(c.Email) WITH (A int, B nvarchar(10)) j", new[] { "A", "B" })]
        [InlineData("SELECT v.| FROM (VALUES (1, 'x')) AS v(c1, c2)", new[] { "c1", "c2" })]
        [InlineData("SELECT v.| FROM (VALUES (1, 'x'), (2, 'y')) v(Id, Name)", new[] { "Id", "Name" })]
        [InlineData("SELECT | FROM (VALUES (1, 'x')) v(c1, c2)", new[] { "c1", "c2" })]
        [InlineData("SELECT x.| FROM dbo.Orders o CROSS APPLY (VALUES (o.OrderId)) AS x(Id)", new[] { "Id" })]
        [InlineData("SELECT j.| FROM dbo.Customers c CROSS APPLY OPENJSON(c.Email) WITH (A int, B nvarchar(10)) AS j", new[] { "A", "B" })]
        [InlineData("SELECT j.| FROM dbo.Customers c CROSS APPLY OPENJSON(c.Email) j", new[] { "key", "value", "type" })]
        [InlineData("SELECT s.| FROM dbo.Customers c CROSS APPLY STRING_SPLIT(c.Email, ',') s", new[] { "value" })]
        public void P06_values_apply_and_openjson_produce_columns(string sqlWithCaret, string[] expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        // ---- P-07: PIVOT opaque, derived-table star expansion ----

        [Fact]
        public void P07_join_on_first_is_fk_condition() =>
            CompletionAssert.First("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId");

        [Fact]
        public void P07_join_on_fk_condition_reverse_order() =>
            CompletionAssert.First("SELECT * FROM dbo.Customers c JOIN dbo.Orders o ON |", "c.CustomerId = o.CustomerId");

        [Fact]
        public void P07_join_on_fk_condition_for_order_lines() =>
            CompletionAssert.First("SELECT * FROM dbo.OrderLines l JOIN dbo.Orders o ON |", "l.OrderId = o.OrderId");

        [Fact]
        public void P07_join_on_fk_condition_detail_is_fk_name() =>
            CompletionAssert.ItemDetail("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId", "FK_Orders_Customers");

        [Fact]
        public void P07_pivot_output_gets_no_fk_join_suggestions() =>
            PitfallHelpers.NoItemStartsWith("SELECT * FROM dbo.Orders o PIVOT (SUM(TotalDue) FOR Status IN ([1], [2])) p JOIN dbo.Customers c ON |", "p.");

        [Fact]
        public void P07_unpivot_output_gets_no_fk_join_suggestions() =>
            PitfallHelpers.NoItemStartsWith("SELECT * FROM dbo.Orders o UNPIVOT (v FOR n IN (Status, TotalDue)) u JOIN dbo.Customers c ON |", "u.");

        [Fact]
        public void P07_derived_table_with_case_exposes_alias_and_columns() =>
            CompletionAssert.Contains("SELECT d.| FROM (SELECT CASE WHEN Status = 1 THEN 'a' END AS S, OrderId FROM dbo.Orders) d", "S", "OrderId");

        [Fact]
        public void P07_derived_table_plain_select_list() =>
            CompletionAssert.Contains("SELECT d.| FROM (SELECT OrderId, Status FROM dbo.Orders) d", "OrderId", "Status");

        [Fact]
        public void P07_derived_table_columns_in_unqualified_select() =>
            CompletionAssert.Contains("SELECT | FROM (SELECT CASE WHEN Status = 1 THEN 'a' END AS S, OrderId FROM dbo.Orders) d", "S", "OrderId");

        [Fact]
        public void P07_join_on_and_continues_with_columns() =>
            CompletionAssert.Contains("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId AND |", "OrderId");
    }
}
