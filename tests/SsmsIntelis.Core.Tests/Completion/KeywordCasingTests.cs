using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    public class KeywordCasingTests
    {
        // The caret marker "|" sits right after the word; the typed character follows it in the text (here a space).
        private static bool Run(string marked, out int start, out string upper)
        {
            int at = marked.IndexOf('|');
            string text = marked.Remove(at, 1);
            if (at == text.Length) text += " ";
            return KeywordCasing.TryGetUppercase(new StringTextSource(text), at, out start, out upper);
        }

        [Theory]
        [InlineData("select|", 0, "SELECT")]
        [InlineData("from|", 0, "FROM")]
        [InlineData("inner| join", 0, "INNER")]
        [InlineData("inner join|", 6, "JOIN")]
        [InlineData("order| by", 0, "ORDER")]
        [InlineData("order by|", 6, "BY")]
        [InlineData("Select|", 0, "SELECT")]
        [InlineData("sELECT|", 0, "SELECT")]
        [InlineData("SELECT * from|", 9, "FROM")]
        [InlineData("select a, b from| dbo.Orders", 12, "FROM")]
        [InlineData("select 1\r\nfrom| t", 10, "FROM")]
        [InlineData("select 1\r\n  where| x = 1", 12, "WHERE")]
        [InlineData("select (1)\nfrom|", 11, "FROM")]
        [InlineData("select 'x' from|", 11, "FROM")]
        public void Reserved_keyword_is_upper_cased(string marked, int expectedStart, string expectedUpper)
        {
            Assert.True(Run(marked, out int start, out string upper));
            Assert.Equal(expectedStart, start);
            Assert.Equal(expectedUpper, upper);
        }

        [Theory]
        [InlineData("SELECT|")]
        [InlineData("dbo.select|")]
        [InlineData("dbo . select|")]
        [InlineData("[select]|")]
        [InlineData("\"select\"|")]
        [InlineData("'select|")]
        [InlineData("'a ' + 'select|")]
        [InlineData("-- select|")]
        [InlineData("/* select|")]
        [InlineData("@select|")]
        [InlineData("#select|")]
        [InlineData("name|")]
        [InlineData("type|")]
        [InlineData("int|")]
        [InlineData("getdate|")]
        [InlineData("selec|")]
        [InlineData("selectx|")]
        [InlineData("x_select|")]
        [InlineData("s|")]
        [InlineData("|")]
        [InlineData("select 1 -- from|")]
        [InlineData("select 'a from|")]
        public void Other_words_are_left_alone(string marked)
        {
            Assert.False(Run(marked, out _, out _));
        }

        [Fact]
        public void Word_followed_by_an_identifier_char_is_not_a_finished_word()
        {
            Assert.False(KeywordCasing.TryGetUppercase(new StringTextSource("selectx"), 6, out _, out _));
        }

        [Fact]
        public void Keyword_after_a_comment_on_the_previous_line_is_converted()
        {
            Assert.True(Run("-- note\nselect|", out int start, out string upper));
            Assert.Equal(8, start);
            Assert.Equal("SELECT", upper);
        }

        [Fact]
        public void Keyword_after_a_dot_comment_is_still_a_name_part()
        {
            Assert.False(Run("dbo./*c*/select|", out _, out _));
        }

        [Fact]
        public void Out_of_range_and_null_inputs_do_not_throw()
        {
            var src = new StringTextSource("select ");
            Assert.False(KeywordCasing.TryGetUppercase(src, 0, out _, out _));
            Assert.False(KeywordCasing.TryGetUppercase(src, 99, out _, out _));
            Assert.False(KeywordCasing.TryGetUppercase(null!, 3, out _, out _));
        }

        [Fact]
        public void Multi_line_string_and_comment_are_left_alone()
        {
            Assert.False(Run("SET @sql = N'\r\nselect|", out _, out _));
            Assert.False(Run("SET @sql = N'x\r\n  FROM t\r\n where|", out _, out _));
            Assert.False(Run("/* notes\r\nselect|", out _, out _));
        }

        [Fact]
        public void Keyword_after_closed_multi_line_string_is_converted()
        {
            Assert.True(Run("SET @sql = N'a\r\nb';\r\nselect|", out int start, out string upper));
            Assert.Equal("SELECT", upper);
            Assert.Equal(21, start);
        }

        [Fact]
        public void Keyword_far_into_a_large_document_is_converted()
        {
            string head = string.Concat(System.Linq.Enumerable.Repeat("SELECT 1;\r\n", 8000)); // ~88 KB, beyond the look-back
            Assert.True(Run(head + "from|", out int start, out _));
            Assert.Equal(head.Length, start);
        }

        [Fact]
        public void Very_long_word_is_rejected()
        {
            Assert.False(Run(new string('a', 40) + "|", out _, out _));
        }
    }
}
