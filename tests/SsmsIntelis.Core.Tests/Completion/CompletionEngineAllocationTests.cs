using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    /// <summary>CORE-007 acceptance: per-request allocation with a 10k-object catalog, plus ordering and options behavior.</summary>
    public class CompletionEngineAllocationTests
    {
        [Fact]
        public void GetCompletions_with_large_catalog_allocates_less_than_64KB_per_call()
        {
#if NET10_0_OR_GREATER
            var catalog = Fixture.Large(10000, 10, 1);
            const string sql = "SELECT * FROM Cus";
            using (var doc = new DocumentState(new StringTextSource(sql)))
            {
                var options = new CompletionOptions();
                for (int i = 0; i < 20; i++) CompletionEngine.GetCompletions(doc, sql.Length, catalog, options);

                const int calls = 50;
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < calls; i++) CompletionEngine.GetCompletions(doc, sql.Length, catalog, options);
                long perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / calls;
                Assert.True(perCall < 64 * 1024, "allocated " + perCall + " bytes per call");
            }
#endif
        }

        [Fact]
        public void Large_catalog_prefix_filter_returns_max_items_best_matches()
        {
            var catalog = Fixture.Large(10000, 10, 1);
            var r = CompletionAssert.Run("SELECT * FROM Cus|", catalog);
            Assert.Equal(500, r.Items.Count);
            Assert.StartsWith("Cus", r.Items[0].DisplayText, StringComparison.Ordinal);
        }

        [Fact]
        public void Non_ranked_mode_is_independent_of_catalog_order_and_capped_by_max_items()
        {
            var r = CompletionAssert.Run("SELECT * FROM |", options: new CompletionOptions { Ranked = false, MaxItems = 7 });
            Assert.Equal(7, r.Items.Count);
            for (int i = 1; i < r.Items.Count; i++)
                Assert.True(string.Compare(r.Items[i - 1].DisplayText, r.Items[i].DisplayText, StringComparison.OrdinalIgnoreCase) <= 0);
        }

        [Fact]
        public void Zero_max_items_gives_no_items() =>
            Assert.Empty(CompletionAssert.Run("SELECT * FROM |", options: new CompletionOptions { MaxItems = 0 }).Items);

        [Theory]
        [InlineData("DECLARE @t TABLE (a int); INSERT INTO @t (|", "a")]
        [InlineData("SELECT o.[Ord| FROM dbo.Orders o", "OrderId")]
        [InlineData("SELECT [Cust| FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1", "CustomerId")]
        public void Unterminated_bracket_and_table_variable_insert_target_resolve(string text, string expected) =>
            CompletionAssert.Contains(text, expected);
    }
}
