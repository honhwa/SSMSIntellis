using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Order rules from matcher-ranker.md section 6.</summary>
    public class RankingTests
    {
        [Fact]
        public void Rank_default_schema_Orders_before_Sales_Orders()
        {
            var r = CompletionAssert.Run("SELECT * FROM Ord|");
            Assert.Equal("Orders", r.Items[0].DisplayText);
            Assert.Equal("dbo", r.Items[0].Detail);
            Assert.Equal("Orders", r.Items[1].DisplayText);
            Assert.Equal("Sales", r.Items[1].Detail);
        }

        [Fact]
        public void Rank_default_schema_item_inserts_plain_name()
        {
            var r = CompletionAssert.Run("SELECT * FROM Ord|");
            Assert.Equal("Orders o", r.Items[0].InsertText);
        }

        [Fact]
        public void Rank_non_default_schema_item_inserts_qualified_name()
        {
            var r = CompletionAssert.Run("SELECT * FROM Ord|");
            Assert.Equal("Sales.Orders so", r.Items[1].InsertText);
        }

        [Fact]
        public void Rank_CTE_first_for_its_name() => CompletionAssert.First("WITH Ord AS (SELECT 1 x) SELECT * FROM Ord|", "Ord");

        [Fact]
        public void Rank_CTE_item_has_Cte_kind()
        {
            var r = CompletionAssert.Run("WITH Ord AS (SELECT 1 x) SELECT * FROM Ord|");
            Assert.Equal(CompletionItemKind.Cte, r.Items[0].Kind);
        }

        [Fact]
        public void Rank_CTE_before_table_with_same_match_kind() => CompletionAssert.Order("WITH Orders2 AS (SELECT 1 x) SELECT * FROM Order|", "Orders2", "Orders");

        [Fact]
        public void Rank_tables_before_views() => CompletionAssert.Order("SELECT * FROM |", "Categories", "vCustomerOrders");

        [Fact]
        public void Rank_tables_before_views_second() => CompletionAssert.Order("SELECT * FROM |", "Customers", "vCustomerOrders");

        [Fact]
        public void Rank_tables_before_table_functions() => CompletionAssert.Order("SELECT * FROM |", "Orders", "fnOrdersByCustomer");

        [Fact]
        public void Rank_tables_before_schemas() => CompletionAssert.Order("SELECT * FROM |", "Customers", "dbo");

        [Fact]
        public void Rank_schemas_before_databases() => CompletionAssert.Order("SELECT * FROM |", "hr", "master");

        [Fact]
        public void Rank_shorter_name_first_within_same_match_kind() => CompletionAssert.First("SELECT O| FROM dbo.Orders", "OrderId");

        [Fact]
        public void Rank_columns_before_OBJECT_ID() => CompletionAssert.Order("SELECT O| FROM dbo.Orders", "OrderId", "OBJECT_ID");

        [Fact]
        public void Rank_shorter_first_dbo_Ord() => CompletionAssert.Order("SELECT * FROM dbo.Ord|", "Orders", "OrderLines");

        [Fact]
        public void Rank_CamelHump_matches_TBL_Contact() => CompletionAssert.Contains("SELECT * FROM tc|", "TBL_Contact");

        [Fact]
        public void Rank_CamelHump_first_over_weaker_kinds() => CompletionAssert.First("SELECT * FROM ol|", "OrderLines");

        [Fact]
        public void Rank_exact_first() => CompletionAssert.First("SELECT * FROM Orders|", "Orders");

        [Fact]
        public void Rank_exact_ignore_case_before_longer_prefix() => CompletionAssert.First("SELECT * FROM orders|", "Orders");

        [Fact]
        public void Rank_exact_synonym_before_prefix_cte() => CompletionAssert.First("WITH Customers AS (SELECT 1 x) SELECT * FROM Cust|", "Cust");

        [Fact]
        public void Rank_exact_alias_first() => CompletionAssert.First("SELECT o| FROM dbo.Orders o", "o");

        [Fact]
        public void Rank_exec_shorter_procedure_first() => CompletionAssert.First("EXEC u|", "uspAddOrder");

        [Fact]
        public void Rank_exec_AddOrder_before_GetOrders() => CompletionAssert.Order("EXEC u|", "uspAddOrder", "uspGetOrders");

        [Fact]
        public void Rank_exec_procedures_before_schemas() => CompletionAssert.Order("EXEC |", "uspAddOrder", "dbo");

        [Fact]
        public void Rank_columns_before_functions()
        {
            var r = CompletionAssert.Run("SELECT | FROM dbo.Orders", options: new CompletionOptions { MaxItems = 5000 });
            Assert.True(IndexOf(r, "Status") < IndexOf(r, "ABS"));
        }

        [Fact]
        public void Rank_datatypes_before_keywords() => CompletionAssert.Order("DECLARE @x |", "int", "TABLE");

        [Fact]
        public void Rank_join_condition_first() => CompletionAssert.First("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", "o.CustomerId = c.CustomerId");

        [Fact]
        public void Rank_group_by_all_first() => CompletionAssert.First("SELECT Status FROM dbo.Orders GROUP BY |", "All non-aggregated columns");

        [Fact]
        public void Rank_exec_parameters_before_variables() => CompletionAssert.Order("DECLARE @zz int; EXEC dbo.uspGetOrders |", "@CustomerId", "@zz");

        [Theory]
        [InlineData("SELECT * FROM Ord|")]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT O| FROM dbo.Orders")]
        [InlineData("EXEC |")]
        public void Rank_scores_are_non_increasing(string text)
        {
            var r = CompletionAssert.Run(text);
            Assert.NotEmpty(r.Items);
            for (int i = 1; i < r.Items.Count; i++)
                Assert.True(r.Items[i - 1].Score >= r.Items[i].Score, "item " + i + " has a higher score than item " + (i - 1));
        }

        [Theory]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT * FROM Ord|")]
        [InlineData("SELECT | FROM dbo.Orders")]
        [InlineData("EXEC |")]
        [InlineData("DECLARE @x |")]
        public void Rank_non_ranked_mode_is_strictly_alphabetical(string text)
        {
            var r = CompletionAssert.Run(text, options: new CompletionOptions { Ranked = false });
            Assert.NotEmpty(r.Items);
            for (int i = 1; i < r.Items.Count; i++)
            {
                string a = r.Items[i - 1].DisplayText, b = r.Items[i].DisplayText;
                int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                if (c == 0) c = string.CompareOrdinal(a, b);
                Assert.True(c <= 0, "'" + a + "' must not come before '" + b + "'");
            }
        }

        [Fact]
        public void Rank_max_items_limits_result()
            => Assert.Equal(5, CompletionAssert.Run("SELECT * FROM |", options: new CompletionOptions { MaxItems = 5 }).Items.Count);

        private static int IndexOf(CompletionResult r, string name)
        {
            for (int i = 0; i < r.Items.Count; i++)
                if (r.Items[i].DisplayText == name) return i;
            Assert.Fail("item '" + name + "' missing");
            return -1;
        }
    }
}
