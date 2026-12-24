using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    public class P01_P03Tests
    {
        // ---- P-01: no suggestions inside strings, comments, sqlcmd variables ----

        [Theory]
        [InlineData("SELECT N'ab|c'")]
        [InlineData("SELECT 'it''s |'")]
        [InlineData("SELECT 'abc|")]
        [InlineData("-- SELECT |")]
        [InlineData("/* /* | */ */")]
        [InlineData("USE $(Db|)")]
        [InlineData(":setvar X |")]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status = 'a|b'")]
        [InlineData("SELECT * FROM dbo.Orders -- note |")]
        [InlineData("/* SELECT | */")]
        [InlineData("SELECT N'unterminated |")]
        [InlineData("SELECT 'a'|")]
        [InlineData("SELECT N'a'|")]
        [InlineData("SELECT 'x' + 'it''s a| test'")]
        public void P01_no_suggestions_inside_literal_comment_or_sqlcmd(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret);

        [Theory]
        [InlineData("SELECT 'a' |", "FROM")]
        [InlineData("SELECT N'a' |", "FROM")]
        [InlineData("SELECT 'it''s' |", "FROM")]
        public void P01_after_terminated_string_keywords_are_offered(string sqlWithCaret, string expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        [Fact]
        public void P01_string_does_not_leak_into_next_line()
        {
            CompletionAssert.Contains("SELECT 'a'\nSELECT * FROM |", "Orders");
        }

        // ---- P-02: nested block comments ----

        [Theory]
        [InlineData("/* a /* b */ c */ SELECT * FROM |", "Customers")]
        [InlineData("EXEC dbo.uspGetOrders /* /* x */ */ |", "@CustomerId")]
        [InlineData("/* a */ SELECT * FROM |", "Customers")]
        [InlineData("/* a /* b /* c */ */ */ SELECT * FROM |", "Customers")]
        [InlineData("SELECT * FROM /* /* x */ */ |", "Customers")]
        [InlineData("SELECT /* /* x */ */ | FROM dbo.Orders", "OrderId")]
        [InlineData("EXEC dbo.uspGetOrders /* x */ |", "@CustomerId")]
        [InlineData("-- c\nSELECT * FROM |", "Customers")]
        public void P02_nested_comments_do_not_block_suggestions(string sqlWithCaret, string expected) => CompletionAssert.Contains(sqlWithCaret, expected);

        [Theory]
        [InlineData("/* /* x */ |")]
        [InlineData("SELECT * FROM /* a /* b */ |")]
        public void P02_unterminated_nested_comment_is_still_a_comment(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret);

        // ---- P-03: unknown constructs never stop suggestions ----

        [Theory]
        [InlineData("SELECT CHAR(65), | FROM dbo.Orders", "OrderId")]
        [InlineData("THROW 50000, 'x', 1; SELECT * FROM |", "Orders")]
        [InlineData("SELECT * FROM dbo.Orders o WHERE o.Status IS DISTINCT FROM 1 AND o.|", "OrderDate")]
        [InlineData("SELECT TRIM(' ' FROM c.Email), c.| FROM dbo.Customers c", "LastName")]
        [InlineData("SELECT s.| FROM STRING_SPLIT('a,b', ',') s", "value")]
        [InlineData("SELECT 'a' + c.| FROM dbo.Customers c", "FirstName")]
        [InlineData("SELECT SOME_UNKNOWN_FN(1, (2), 'x'), | FROM dbo.Orders", "Status")]
        [InlineData("SELECT CHAR(65), | FROM dbo.Customers", "CustomerId")]
        [InlineData("SELECT SOME_UNKNOWN_FN(1, (2), 'x'), o.| FROM dbo.Orders o", "Status")]
        [InlineData("SELECT o.| FROM dbo.Orders o WHERE o.Status IS DISTINCT FROM 1", "OrderDate")]
        [InlineData("SELECT LEN('a' + 'b') + c.| FROM dbo.Customers c", "LastName")]
        [InlineData("SELECT TRIM(' ' FROM c.Email), | FROM dbo.Customers c", "LastName")]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status IS DISTINCT FROM 1 AND |", "OrderDate")]
        public void P03_unknown_or_new_constructs_still_complete(string sqlWithCaret, string expected) => CompletionAssert.Contains(sqlWithCaret, expected);
    }
}
