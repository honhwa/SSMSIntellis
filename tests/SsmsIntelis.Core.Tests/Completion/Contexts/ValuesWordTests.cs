using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>PH4-FIX-F1: a word typed inside a VALUES row is an expression (no column sources); the empty caret stays closed.</summary>
    public class ValuesWordTests
    {
        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (GETD|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (G|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status) VALUES (1, G|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (G|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (2), (GETD|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (NU|", new[] { "NULL" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (DEFA|", new[] { "DEFAULT" })]
        [InlineData("INSERT dbo.Orders (CustomerId) VALUES (GETD|", new[] { "GETDATE" })]
        [InlineData("insert into dbo.Orders (CustomerId) values (getd|", new[] { "GETDATE" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId)\nVALUES\n  (GETD|", new[] { "GETDATE" })]
        [InlineData("DECLARE @x int; INSERT INTO dbo.Orders (CustomerId) VALUES (@|", new[] { "@x" })]
        [InlineData("MERGE dbo.Orders t USING (VALUES (GETD|", new[] { "GETDATE" })]
        [InlineData("SELECT * FROM (VALUES (GETD|", new[] { "GETDATE" })]
        [InlineData("SELECT * FROM (VALUES (1), (GETD|", new[] { "GETDATE" })]
        public void Word_in_values_row_offers_expression_items(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (Cust|", new[] { "CustomerId", "Customers", "Cust" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (Ord|", new[] { "OrderId", "Orders" })]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (G|", new[] { "SUM", "ROW_NUMBER" })]
        public void Word_in_values_row_has_no_columns_or_sources(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1G|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1 G|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES ('G|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES ('abc', 'G|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (o.G|")]
        public void Values_row_stays_closed(string text) => CompletionAssert.Empty(text);

        [Fact]
        public void Insert_select_keeps_column_context()
        {
            CompletionAssert.Contains("INSERT INTO dbo.Orders (CustomerId) SELECT Fir| FROM dbo.Customers", "FirstName");
        }

        [Fact]
        public void Context_clause_is_values_with_expression_kinds()
        {
            CompletionResult r = CompletionAssert.Run("INSERT INTO dbo.Orders (CustomerId) VALUES (G|");
            Assert.Equal(ContextKind.ColumnRef, r.Context.Kind);
            Assert.Equal(CandidateKinds.None, r.Context.Allowed & (CandidateKinds.Columns | CandidateKinds.Aliases));
        }

        [Fact]
        public void Empty_filter_object_order_matches_uncached_ranking()
        {
            foreach (ISchemaCatalog cat in new[] { Fixture.IntelisTest, Fixture.Large(300, 3, 7) })
            {
                ObjectKinds wanted = ObjectKinds.Table | ObjectKinds.View | ObjectKinds.Synonym;
                foreach (int cap in new[] { 5, 50, 500 })
                {
                    Candidate[] expected;
                    using (var rk = new Ranker(ContextKind.ObjectRef, string.Empty, true, cap))
                    {
                        CandidateProvider.AddCatalogObjectsTo(rk, cat.Objects, wanted, cat.DefaultSchema);
                        expected = rk.DrainCandidates();
                    }

                    for (int pass = 0; pass < 2; pass++)
                    {
                        Candidate[] actual = EmptyFilterCache.Get(cat.Objects, wanted, cat.DefaultSchema, ContextKind.ObjectRef, cap);
                        Assert.Equal(expected.Length, actual.Length);
                        for (int i = 0; i < expected.Length; i++)
                        {
                            Assert.Equal(expected[i].Name, actual[i].Name);
                            Assert.Equal(expected[i].Detail, actual[i].Detail);
                            Assert.Equal(expected[i].Score, actual[i].Score);
                            Assert.Equal(expected[i].Kind, actual[i].Kind);
                        }
                    }
                }
            }
        }

        [Fact]
        public void Empty_filter_results_are_identical_on_repeat_and_after_typing()
        {
            ISchemaCatalog cat = Fixture.Large(400, 2, 3);
            var first = Names(CompletionAssert.Run("SELECT * FROM |", cat));
            var second = Names(CompletionAssert.Run("SELECT * FROM |", cat));
            Assert.Equal(first, second);
            Assert.True(first.Count > 0);
            Assert.NotEmpty(CompletionAssert.Run("INSERT INTO |", cat).Items);
        }

        private static List<string> Names(CompletionResult r)
        {
            var l = new List<string>();
            foreach (var i in r.Items) l.Add(i.DisplayText);
            return l;
        }
    }
}
