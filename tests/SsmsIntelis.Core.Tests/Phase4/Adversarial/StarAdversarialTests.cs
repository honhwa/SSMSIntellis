using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-07 (PIVOT, derived tables with CASE) and P-08 (no "*" item in COUNT(*), no columns in VALUES) with expanders on.</summary>
    public class StarAdversarialTests
    {
        // ---- P-07

        [Fact]
        public void P07_star_over_derived_table_with_case_uses_derived_select_list() =>
            Assert.Equal("Flag, OrderId", Assert.Single(Stars("SELECT *| FROM (SELECT CASE WHEN Status = 1 THEN 'a' ELSE 'b' END AS Flag, OrderId FROM dbo.Orders) d")).InsertText);

        [Fact]
        public void P07_qualified_star_over_derived_table_with_case() =>
            Assert.Equal("d.Flag, d.OrderId", Assert.Single(Stars("SELECT d.*| FROM (SELECT CASE WHEN Status = 1 THEN 'a' ELSE 'b' END AS Flag, OrderId FROM dbo.Orders) d")).InsertText);

        [Fact]
        public void P07_star_over_derived_table_with_nested_case_and_alias_equals_form() =>
            Assert.Equal("Flag, OrderId", Assert.Single(Stars("SELECT *| FROM (SELECT Flag = CASE WHEN Status = 1 THEN CASE WHEN TotalDue > 0 THEN 1 ELSE 2 END ELSE 0 END, OrderId FROM dbo.Orders) d")).InsertText);

        [Fact]
        public void P07_star_over_cte_with_case() =>
            Assert.Equal("Big, ProductId", Assert.Single(Stars("WITH c AS (SELECT CASE WHEN Qty > 1 THEN 1 ELSE 0 END AS Big, ProductId FROM dbo.OrderLines) SELECT *| FROM c")).InsertText);

        [Fact]
        public void P07_star_over_cte_with_explicit_column_list_uses_the_list() =>
            Assert.Equal("x, y", Assert.Single(Stars("WITH c (x, y) AS (SELECT CASE WHEN Qty > 1 THEN 1 ELSE 0 END, ProductId FROM dbo.OrderLines) SELECT *| FROM c")).InsertText);

        [Fact]
        public void P07_star_over_derived_table_and_table_qualifies_both()
        {
            string t = Assert.Single(Stars("SELECT *| FROM (SELECT CASE WHEN Status = 1 THEN 1 ELSE 0 END AS Flag FROM dbo.Orders) d JOIN dbo.Customers c ON 1 = 1")).InsertText;
            Assert.StartsWith("d.Flag, c.CustomerId", t);
        }

        [Fact]
        public void P07_star_over_pivot_never_lists_the_underlying_columns()
        {
            CompletionItem[] s = Stars("SELECT *| FROM (SELECT Status, TotalDue FROM dbo.Orders) src PIVOT (SUM(TotalDue) FOR Status IN ([1], [2])) p");
            Assert.All(s, i => Assert.DoesNotContain("TotalDue", i.InsertText));
        }

        [Fact]
        public void P07_qualified_star_over_pivot_never_lists_the_underlying_columns()
        {
            CompletionItem[] s = Stars("SELECT p.*| FROM (SELECT Status, TotalDue FROM dbo.Orders) src PIVOT (SUM(TotalDue) FOR Status IN ([1], [2])) p");
            Assert.All(s, i => Assert.DoesNotContain("TotalDue", i.InsertText));
        }

        [Fact]
        public void P07_pivot_with_table_source_does_not_throw()
        {
            CompletionAssert.Run("SELECT *| FROM dbo.Orders o PIVOT (SUM(TotalDue) FOR Status IN ([1], [2])) p");
        }

        [Fact]
        public void P07_pivot_source_has_no_fk_join_conditions() =>
            Assert.DoesNotContain(JoinTexts("SELECT * FROM dbo.Orders o PIVOT (SUM(TotalDue) FOR Status IN ([1], [2])) p JOIN dbo.Customers c ON |"), t => t.StartsWith("p."));

        [Fact]
        public void P07_unpivot_source_has_no_fk_join_conditions() =>
            Assert.DoesNotContain(JoinTexts("SELECT * FROM dbo.Orders o UNPIVOT (v FOR n IN (Status, TotalDue)) u JOIN dbo.Customers c ON |"), t => t.StartsWith("u."));

        private static string[] JoinTexts(string text) =>
            CompletionAssert.Run(text).Items.Where(i => i.Kind == CompletionItemKind.JoinCondition).Select(i => i.InsertText).ToArray();

        // ---- P-08

        [Theory]
        [InlineData("SELECT COUNT(*|) FROM dbo.Orders")]
        [InlineData("SELECT COUNT(*|")]
        [InlineData("SELECT COUNT_BIG(*|) FROM dbo.Orders")]
        [InlineData("SELECT Status, COUNT(*|) FROM dbo.Orders GROUP BY Status")]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status HAVING COUNT(*|) > 1")]
        [InlineData("SELECT COUNT(DISTINCT *|) FROM dbo.Orders")]
        [InlineData("SELECT 2 *| FROM dbo.Orders")]
        [InlineData("SELECT Status *| FROM dbo.Orders")]
        [InlineData("SELECT (1 + 2) *| FROM dbo.Orders")]
        [InlineData("SELECT * FROM dbo.Orders WHERE OrderId *| 2 > 1")]
        [InlineData("SELECT *| FROM dbo.NoSuchTable")]
        [InlineData("SELECT *| FROM dbo.Orders o JOIN dbo.NoSuchTable n ON 1 = 1")]
        [InlineData("SELECT *|")]
        public void P08_no_star_expansion_item(string sqlWithCaret) => Assert.Empty(Stars(sqlWithCaret));

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status) VALUES (1, 2, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (|")]
        [InlineData("INSERT dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (*|")]
        public void P08_nothing_inside_values_list_with_expanders_on(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret);

        [Fact]
        public void P08_insert_expansion_values_are_defaults_not_column_names()
        {
            InsertPlan p = Item("INSERT INTO |", "Customers").Plan;
            Assert.NotNull(p);
            int v = p.Text.IndexOf("VALUES", System.StringComparison.Ordinal);
            Assert.True(v > 0);
            Assert.DoesNotContain("CustomerId", p.Text.Substring(v));
        }

        [Fact]
        public void P08_window_functions_are_not_offered_in_group_by_with_function_parens_on() =>
            CompletionAssert.DoesNotContain("SELECT * FROM dbo.Orders GROUP BY |", "ROW_NUMBER", "RANK");
    }
}
