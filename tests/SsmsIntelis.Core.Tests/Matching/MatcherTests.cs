using System;
using System.Globalization;
using SsmsIntelis.Core.Matching;
using Xunit;

namespace SsmsIntelis.Core.Tests.Matching
{
    public class MatcherTests
    {
        [Theory]
        [InlineData("Orders", "Orders", MatchKind.Exact)]
        [InlineData("Orders", "orders", MatchKind.ExactIgnoreCase)]
        [InlineData("OrderLines", "Order", MatchKind.Prefix)]
        [InlineData("OrderLines", "order", MatchKind.PrefixIgnoreCase)]
        [InlineData("BusinessEntityAddress", "bea", MatchKind.CamelHump)]
        [InlineData("BusinessEntity", "BusEnt", MatchKind.CamelHump)]
        [InlineData("TBL_Contact", "tc", MatchKind.CamelHump)]
        [InlineData("SalesOrderHeader", "sohe", MatchKind.CamelHump)]
        [InlineData("SalesOrderHeader", "soh", MatchKind.CamelHump)]
        [InlineData("XMLParser", "xp", MatchKind.CamelHump)]
        [InlineData("BusinessEntity", "en", MatchKind.WordStart)]
        [InlineData("CustomerId", "Id", MatchKind.WordStart)]
        [InlineData("Customers", "stome", MatchKind.Substring)]
        [InlineData("Customers", "xyz", MatchKind.None)]
        [InlineData("Straße", "STRASSE", MatchKind.None)]
        [InlineData("Straße", "straße", MatchKind.ExactIgnoreCase)]
        [InlineData("Straße", "STRAßE", MatchKind.ExactIgnoreCase)]
        [InlineData("Orders", "", MatchKind.PrefixIgnoreCase)]
        [InlineData("", "", MatchKind.PrefixIgnoreCase)]
        [InlineData("", "a", MatchKind.None)]
        [InlineData("Ord", "Orders", MatchKind.None)]
        [InlineData("order_lines", "ol", MatchKind.CamelHump)]
        [InlineData("order_lines", "lines", MatchKind.WordStart)]
        [InlineData("order_lines", "order_", MatchKind.Prefix)]
        [InlineData("Address2Line", "2", MatchKind.WordStart)]
        [InlineData("Address2Line", "a2l", MatchKind.CamelHump)]
        [InlineData("a.b$c", "c", MatchKind.WordStart)]
        [InlineData("OrderLines", "rder", MatchKind.Substring)]
        [InlineData("OrderLines", "xl", MatchKind.None)]
        [InlineData("BusinessEntityAddress", "bea2", MatchKind.None)]
        [InlineData("BusinessEntityAddress", "ba", MatchKind.CamelHump)]
        [InlineData("BusinessEntityAddress", "ab", MatchKind.None)]
        [InlineData("XMLParser", "ml", MatchKind.Substring)]
        public void Match_Kinds(string candidate, string filter, MatchKind expected)
        {
            Assert.Equal(expected, Matcher.Match(candidate.AsSpan(), filter.AsSpan()));
        }

        [Fact]
        public void TurkishCulture_IStillMatchesI()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                Assert.Equal(MatchKind.PrefixIgnoreCase, Matcher.Match("Invoices".AsSpan(), "i".AsSpan()));
                Assert.Equal(MatchKind.ExactIgnoreCase, Matcher.Match("INVOICES".AsSpan(), "invoices".AsSpan()));
                Assert.Equal(MatchKind.PrefixIgnoreCase, Matcher.Match("invoices".AsSpan(), "I".AsSpan()));
            }
            finally
            {
                CultureInfo.CurrentCulture = old;
            }
        }

        [Fact]
        public void Score_NoMatch_IsZero()
        {
            Assert.Equal(0, Matcher.Score("Customers".AsSpan(), "xyz".AsSpan(), out var kind));
            Assert.Equal(MatchKind.None, kind);
        }

        [Fact]
        public void Score_ShorterWinsWithinKind()
        {
            int a = Matcher.Score("Orders".AsSpan(), "Ord".AsSpan(), out var ka);
            int b = Matcher.Score("OrderLines".AsSpan(), "Ord".AsSpan(), out var kb);
            Assert.Equal(MatchKind.Prefix, ka);
            Assert.Equal(MatchKind.Prefix, kb);
            Assert.True(a > b);
        }

        [Fact]
        public void Score_PrefixBeatsCamelHump()
        {
            int prefix = Matcher.Score("OliveWithAVeryLongNameIndeedYes".AsSpan(), "ol".AsSpan(), out var k1);
            Assert.Equal(MatchKind.PrefixIgnoreCase, k1);
            int hump = Matcher.Score("OL".AsSpan(), "oL".AsSpan(), out _);
            int hump2 = Matcher.Score("ObjLine".AsSpan(), "ol".AsSpan(), out var k2);
            Assert.Equal(MatchKind.CamelHump, k2);
            Assert.True(prefix > hump2);
            Assert.True(hump > 0);
        }

        [Fact]
        public void Score_KindOrderingDominates()
        {
            string longName = new string('x', 190) + "Order";
            int sub = Matcher.Score(longName.AsSpan(), "rder".AsSpan(), out var k);
            Assert.True(sub > 0);
            int exact = Matcher.Score("Order".AsSpan(), "Order".AsSpan(), out _);
            Assert.True(exact > sub);
            Assert.NotEqual(MatchKind.None, k);
        }

        [Fact]
        public void Score_WordStartEarlierWins()
        {
            int a = Matcher.Score("AbEn".AsSpan(), "en".AsSpan(), out var ka);
            int b = Matcher.Score("AbcdEn".AsSpan(), "en".AsSpan(), out var kb);
            Assert.Equal(MatchKind.WordStart, ka);
            Assert.Equal(MatchKind.WordStart, kb);
            Assert.True(a > b);
        }

        [Fact]
        public void Score_EmptyFilter_ShorterFirst()
        {
            int a = Matcher.Score("A".AsSpan(), ReadOnlySpan<char>.Empty, out var k);
            int b = Matcher.Score("Abc".AsSpan(), ReadOnlySpan<char>.Empty, out _);
            Assert.Equal(MatchKind.PrefixIgnoreCase, k);
            Assert.True(a > b);
        }

        [Fact]
        public void LongInputs_DoNotThrow()
        {
            string c = new string('a', 300) + "Bc";
            string f = new string('a', 70);
            Assert.Equal(MatchKind.Prefix, Matcher.Match(c.AsSpan(), f.AsSpan()));
            Assert.Equal(MatchKind.WordStart, Matcher.Match(c.AsSpan(), "Bc".AsSpan()));
            Assert.Equal(MatchKind.None, Matcher.Match(c.AsSpan(), "zzz".AsSpan()));
        }

        [Fact]
        public void PathologicalHump_IsBounded()
        {
            string c = string.Concat(System.Linq.Enumerable.Repeat("Aa", 60));
            string f = new string('a', 40) + "z";
            Assert.Equal(MatchKind.None, Matcher.Match(c.AsSpan(), f.AsSpan()));
        }

        [Fact]
        public void Score_Allocates_Nothing()
        {
#if NET10_0_OR_GREATER
            string[] names = { "BusinessEntityAddress", "Orders", "TBL_Contact", "Customers", "XMLParser" };
            string[] filters = { "bea", "ord", "tc", "stome", "xp", "" };
            long sink = 0;
            for (int i = 0; i < 100; i++)
            {
                sink += Matcher.Score(names[i % 5].AsSpan(), filters[i % 6].AsSpan(), out _);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++)
            {
                sink += Matcher.Score(names[i % 5].AsSpan(), filters[i % 6].AsSpan(), out _);
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.Equal(0, after - before);
            Assert.NotEqual(-1, sink);
#endif
        }
    }
}
