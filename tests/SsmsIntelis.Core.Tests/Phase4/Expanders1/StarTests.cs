using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders1.ExpandersKit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>E4 "*" expansion (CORE-011).</summary>
    public class StarTests
    {
        private const string Two = " FROM dbo.Customers c JOIN dbo.Orders o ON c.CustomerId = o.CustomerId";
        private const string CustomerCols = "CustomerId, FirstName, LastName, Email, CreatedAt";

        private static string Expand(string text, CompletionOptions options = null)
        {
            CompletionItem[] items = StarItems(text, options);
            Assert.Single(items);
            return items[0].InsertText;
        }

        [Fact]
        public void Two_sources_are_qualified_in_textual_order()
            => Assert.Equal("c.CustomerId, c.FirstName, c.LastName, c.Email, c.CreatedAt, o.OrderId, o.CustomerId, o.OrderDate, o.Status, o.TotalDue, o.RowVer", Expand("SELECT *|" + Two));

        [Fact] public void One_source_gives_bare_names() => Assert.Equal(CustomerCols, Expand("SELECT *| FROM dbo.Customers c"));
        [Fact] public void Qualified_star_uses_alias() => Assert.Equal("o.OrderId, o.CustomerId, o.OrderDate, o.Status, o.TotalDue, o.RowVer", Expand("SELECT o.*|" + Two));
        [Fact] public void Qualified_star_first_source() => Assert.Equal("c.CustomerId, c.FirstName, c.LastName, c.Email, c.CreatedAt", Expand("SELECT c.*|" + Two));
        [Fact] public void Qualified_star_single_source_still_qualifies() => Assert.Equal("c.CustomerId, c.FirstName, c.LastName, c.Email, c.CreatedAt", Expand("SELECT c.*| FROM dbo.Customers c"));
        [Fact] public void Display_counts_columns() => Assert.Equal("* (5 columns)", StarItems("SELECT *| FROM dbo.Customers c").Single().DisplayText);
        [Fact] public void Detail_lists_exposed_names() => Assert.Equal("c, o", StarItems("SELECT *|" + Two).Single().Detail);
        [Fact] public void Detail_for_qualified_star() => Assert.Equal("o", StarItems("SELECT o.*|" + Two).Single().Detail);
        [Fact] public void Item_is_tab_only() => Assert.True(StarItems("SELECT *| FROM dbo.Customers c").Single().CommitTabOnly);
        [Fact] public void Item_has_no_plan() => Assert.Null(StarItems("SELECT *| FROM dbo.Customers c").Single().Plan);

        [Fact]
        public void Context_replaces_the_star()
        {
            CompletionResult r = CompletionAssert.Run("SELECT *| FROM dbo.Customers c");
            Assert.Equal(ContextKind.ColumnRef, r.Context.Kind);
            Assert.Equal(CandidateKinds.StarExpansion, r.Context.Allowed);
            Assert.Equal(7, r.Context.ReplaceSpan.Start);
            Assert.Equal(1, r.Context.ReplaceSpan.Length);
        }

        [Fact]
        public void Context_replaces_qualified_star()
        {
            CompletionResult r = CompletionAssert.Run("SELECT c.*| FROM dbo.Customers c");
            Assert.Equal(7, r.Context.ReplaceSpan.Start);
            Assert.Equal(3, r.Context.ReplaceSpan.Length);
        }

        [Fact] public void Allows_star_expansion() => CompletionAssert.Allows("SELECT *| FROM dbo.Customers c", CandidateKinds.StarExpansion);
        [Fact] public void After_comma() => Assert.Equal("CustomerId, FirstName, LastName, Email, CreatedAt", Expand("SELECT 1 AS x, *| FROM dbo.Customers c"));
        [Fact] public void After_distinct() => Assert.Equal(CustomerCols, Expand("SELECT DISTINCT *| FROM dbo.Customers c"));
        [Fact] public void After_all() => Assert.Equal(CustomerCols, Expand("SELECT ALL *| FROM dbo.Customers c"));
        [Fact] public void After_top_number() => Assert.Equal(CustomerCols, Expand("SELECT TOP 5 *| FROM dbo.Customers c"));
        [Fact] public void After_top_parens() => Assert.Equal(CustomerCols, Expand("SELECT TOP (5) *| FROM dbo.Customers c"));
        [Fact] public void After_top_percent() => Assert.Equal(CustomerCols, Expand("SELECT TOP (5) PERCENT *| FROM dbo.Customers c"));
        [Fact] public void After_top_with_ties() => Assert.Equal(CustomerCols, Expand("SELECT TOP (5) WITH TIES *| FROM dbo.Customers c ORDER BY 1"));
        [Fact] public void In_subquery() => Assert.Equal("OrderId, CustomerId, OrderDate, Status, TotalDue, RowVer", Expand("SELECT 1 FROM dbo.Customers c WHERE c.CustomerId IN (SELECT *| FROM dbo.Orders)"));
        [Fact] public void In_insert_select() => Assert.Equal(CustomerCols, Expand("INSERT INTO dbo.Customers SELECT *| FROM dbo.Customers"));

        [Fact] public void Count_star_has_no_item() => Assert.Empty(StarItems("SELECT COUNT(*|) FROM dbo.Customers c"));
        [Fact] public void Multiplication_has_no_item() => Assert.Empty(StarItems("SELECT 2 *| FROM dbo.Customers c"));
        [Fact] public void Column_times_has_no_item() => Assert.Empty(StarItems("SELECT c.CustomerId *| FROM dbo.Customers c"));
        [Fact] public void Where_star_has_no_item() => Assert.Empty(StarItems("SELECT 1 FROM dbo.Customers c WHERE 2 *|"));
        [Fact] public void Unresolvable_source_has_no_item() => Assert.Empty(StarItems("SELECT *| FROM dbo.Nope n"));
        [Fact] public void One_unresolvable_source_has_no_item() => Assert.Empty(StarItems("SELECT *| FROM dbo.Customers c JOIN dbo.Nope n ON 1=1"));
        [Fact] public void Unknown_qualifier_has_no_item() => Assert.Empty(StarItems("SELECT zz.*| FROM dbo.Customers c"));
        [Fact] public void No_from_has_no_item() => Assert.Empty(StarItems("SELECT *|"));
        [Fact] public void Option_off_gives_no_item_and_old_context() => Assert.Empty(StarItems("SELECT *| FROM dbo.Customers c", Opts(o => o.ExpandStar = false)));

        [Fact]
        public void Option_off_context_has_no_star_expansion()
        {
            CompletionResult r = CompletionAssert.Run("SELECT *| FROM dbo.Customers c", null, Opts(o => o.ExpandStar = false));
            Assert.Equal(CandidateKinds.None, r.Context.Allowed & CandidateKinds.StarExpansion);
        }

        [Fact] public void Derived_table_with_case_uses_derived_columns() => Assert.Equal("k, CustomerId", Expand("SELECT *| FROM (SELECT CASE WHEN 1 = 1 THEN 1 ELSE 2 END AS k, CustomerId FROM dbo.Customers) d"));
        [Fact] public void Cte_source_uses_cte_columns() => Assert.Equal("CustomerId", Expand("WITH x AS (SELECT CustomerId FROM dbo.Customers) SELECT *| FROM x"));
        [Fact] public void Derived_star_is_expanded_through() => Assert.Equal(CustomerCols, Expand("SELECT *| FROM (SELECT * FROM dbo.Customers) d"));
        [Fact] public void Temp_table_source() => Assert.Equal("a, b", Expand("CREATE TABLE #t (a int, b int); SELECT *| FROM #t"));
        [Fact] public void Hidden_columns_are_excluded() => Assert.Equal("AccountId, Balance, ValidFrom", Expand("SELECT *| FROM dbo.Accounts"));
        [Fact] public void Unicode_names() => Assert.Equal("StraßeId, Größe", Expand("SELECT *| FROM dbo.Straße"));
        [Fact] public void Reserved_and_odd_names_are_bracketed() => Assert.Equal("[Order], [a b], Plain", StarItems("SELECT *| FROM dbo.T", null, Small()).Single().InsertText);
        [Fact] public void Two_derived_sources_are_qualified() => Assert.Equal("d1.CustomerId, d2.OrderId", Expand("SELECT *| FROM (SELECT CustomerId FROM dbo.Customers) d1, (SELECT OrderId FROM dbo.Orders) d2"));
        [Fact] public void Qualifier_with_space_is_bracketed() => Assert.StartsWith("[a b].CustomerId, [a b].FirstName", Expand("SELECT *| FROM dbo.Customers [a b] JOIN dbo.Orders o ON 1=1"));

        [Fact] public void Star_after_space_is_not_a_star_context() => CompletionAssert.Allows("SELECT * | FROM dbo.Customers c", CandidateKinds.None, CandidateKinds.StarExpansion);
    }
}
