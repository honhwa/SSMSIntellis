using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using Xunit;

namespace SsmsIntelis.Core.Tests.Analysis
{
    /// <summary>SSMS-002 F1: a word typed first on its line after a finished clause may start the next statement (no ';' needed).</summary>
    public class LineStartStatementTests
    {
        [Theory]
        [InlineData("SELECT * FROM t\nSEL|")]
        [InlineData("SELECT * FROM t\r\n  S|")]
        [InlineData("SELECT a FROM t WHERE a = 1\n\nSEL|")]
        [InlineData("SELECT * FROM t -- c\nSEL|")]
        [InlineData("SELECT * FROM t /* c\n */ SEL|")]
        public void Statement_starters_are_offered(string text)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.Keyword, ctx.Kind);
            Assert.Contains(Keyword.SELECT, ctx.AllowedKeywords);
        }

        [Fact]
        public void Clause_keywords_are_kept_and_not_duplicated()
        {
            var ctx = DirectAnalyze.Run("SELECT * FROM t\nW|");
            Assert.Contains(Keyword.WHERE, ctx.AllowedKeywords);
            Assert.Contains(Keyword.WHILE, ctx.AllowedKeywords);
            Assert.Equal(ctx.AllowedKeywords.Count, ctx.AllowedKeywords.Distinct().Count());
        }

        [Theory]
        [InlineData("SELECT * FROM t W|")]
        [InlineData("SELECT * FROM t\n|")]
        public void Same_line_or_no_word_is_unchanged(string text)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.DoesNotContain(Keyword.WHILE, ctx.AllowedKeywords);
        }
    }
}
