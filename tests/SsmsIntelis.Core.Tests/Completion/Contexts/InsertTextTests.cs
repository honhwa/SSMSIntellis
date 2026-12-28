using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Insert text rules (matcher-ranker.md section 7).</summary>
    public class InsertTextTests
    {
        private const string Tmp = "CREATE TABLE #t ([a b] int, [x]]y] int, [order] int, [select] int); ";

        [Theory]
        [InlineData("SELECT | FROM #t", "a b", "[a b]")]
        [InlineData("SELECT | FROM #t", "x]y", "[x]]y]")]
        [InlineData("SELECT t.| FROM #t t", "a b", "[a b]")]
        [InlineData("SELECT t.| FROM #t t", "x]y", "[x]]y]")]
        [InlineData("SELECT | FROM #t", "order", "[order]")]
        [InlineData("SELECT t.| FROM #t t", "select", "[select]")]
        [InlineData("SELECT [a| FROM #t", "a b", "[a b]")]
        public void Insert_brackets_irregular_and_reserved_names(string tail, string display, string insert)
            => CompletionAssert.ItemInsertText(Tmp + tail, display, insert);

        [Theory]
        [InlineData("SELECT * FROM [Ord|", "Orders", "[Orders] o")]
        [InlineData("SELECT * FROM [dbo].[Ord|", "Orders", "[Orders] o")]
        [InlineData("SELECT o.[Ord| FROM dbo.Orders o", "OrderId", "[OrderId]")]
        public void Insert_always_brackets_when_filter_is_bracketed(string text, string display, string insert)
            => CompletionAssert.ItemInsertText(text, display, insert);

        [Theory]
        [InlineData("SELECT * FROM Ord|", "Orders", "Orders o")]
        [InlineData("SELECT * FROM tc|", "TBL_Contact", "TBL_Contact c")]
        [InlineData("SELECT * FROM Stra|", "Straße", "Straße s")]
        [InlineData("SELECT * FROM dbo.Ord|", "OrderLines", "OrderLines ol")]
        [InlineData("CREATE TABLE #t (a int); SELECT * FROM #t|", "#t", "#t t")]
        public void Insert_regular_names_are_not_bracketed(string text, string display, string insert)
            => CompletionAssert.ItemInsertText(text, display, insert);

        [Theory]
        [InlineData("select * from dbo.orders |", "WHERE", "WHERE")]
        [InlineData("sel|", "SELECT", "SELECT")]
        [InlineData("select * from dbo.orders wh|", "WHERE", "WHERE")]
        public void Insert_keywords_are_upper_case(string text, string display, string insert)
            => CompletionAssert.ItemInsertText(text, display, insert);

        [Theory]
        [InlineData("DECLARE @v int; SELECT @|", "@v", "@v")]
        [InlineData("DECLARE @Alpha int; SELECT @al|", "@Alpha", "@Alpha")]
        [InlineData("DECLARE @t TABLE (c int); SELECT * FROM |", "@t", "@t t")]
        [InlineData("EXEC dbo.uspGetOrders |", "@CustomerId", "@CustomerId")]
        public void Insert_variables_keep_at_sign(string text, string display, string insert)
            => CompletionAssert.ItemInsertText(text, display, insert);

        [Fact]
        public void Insert_non_default_schema_is_qualified()
        {
            var r = CompletionAssert.Run("SELECT * FROM Ord|");
            Assert.Equal("Sales.Orders so", r.Items[1].InsertText);
        }
    }
}
