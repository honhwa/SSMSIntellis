using System;
using SsmsIntelis.Core.Matching;
using Xunit;

namespace SsmsIntelis.Core.Tests.Matching
{
    /// <summary>SSMS-002 F3/F4: list scoring drops plain substring matches of filters shorter than 3 characters.</summary>
    public class RankScoreTests
    {
        [Theory]
        [InlineData("EdgeTypes", "Pe")]
        [InlineData("OPENXML", "pe")]
        [InlineData("SmrLab_Open_1", "pe")]
        [InlineData("XMLParser", "ml")]
        [InlineData("Customers", "s")]
        public void Short_substring_is_no_match(string candidate, string filter)
        {
            Assert.Equal(MatchKind.Substring, Matcher.Match(candidate.AsSpan(), filter.AsSpan()));
            Assert.Equal(0, Matcher.RankScore(candidate.AsSpan(), filter.AsSpan(), out MatchKind kind));
            Assert.Equal(MatchKind.None, kind);
        }

        [Theory]
        [InlineData("Customers", "sto")]
        [InlineData("EdgeTypes", "dge")]
        [InlineData("Person", "Pe")]
        [InlineData("PersonPhone", "pp")]
        [InlineData("SalesOrderHeader", "Or")]
        [InlineData("x", "")]
        public void Other_matches_score_as_before(string candidate, string filter)
        {
            int s = Matcher.Score(candidate.AsSpan(), filter.AsSpan(), out MatchKind k1);
            Assert.True(s > 0);
            Assert.Equal(s, Matcher.RankScore(candidate.AsSpan(), filter.AsSpan(), out MatchKind k2));
            Assert.Equal(k1, k2);
        }
    }
}
