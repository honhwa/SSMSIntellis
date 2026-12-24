using System;
using System.Globalization;
using SsmsIntelis.Core.Lexing;
using Xunit;

namespace SsmsIntelis.Core.Tests.Lexing
{
    public class KeywordTableTests
    {
        [Theory]
        [InlineData("select", Keyword.SELECT)]
        [InlineData("SeLeCt", Keyword.SELECT)]
        [InlineData("SELECT", Keyword.SELECT)]
        [InlineData("apply", Keyword.APPLY)]
        [InlineData("current_timestamp", Keyword.CURRENT_TIMESTAMP)]
        [InlineData("SemanticSimilarityDetailsTable", Keyword.SEMANTICSIMILARITYDETAILSTABLE)]
        public void TryGet_finds_keywords_case_insensitively(string word, Keyword expected)
        {
            Assert.True(KeywordTable.TryGet(word.AsSpan(), out Keyword kw));
            Assert.Equal(expected, kw);
        }

        [Theory]
        [InlineData("go")]
        [InlineData("Straße")]
        [InlineData("")]
        [InlineData("selec")]
        [InlineData("selects")]
        [InlineData("sélect")]
        [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
        public void TryGet_rejects_non_keywords(string word)
        {
            Assert.False(KeywordTable.TryGet(word.AsSpan(), out Keyword kw));
            Assert.Equal(Keyword.None, kw);
        }

        [Fact]
        public void IsReserved_distinguishes_reserved_from_contextual()
        {
            Assert.True(KeywordTable.IsReserved(Keyword.SELECT));
            Assert.True(KeywordTable.IsReserved(Keyword.WITHIN));
            Assert.False(KeywordTable.IsReserved(Keyword.APPLY));
            Assert.False(KeywordTable.IsReserved(Keyword.None));
            Assert.False(KeywordTable.IsReserved((Keyword)60000));
        }

        [Fact]
        public void Every_keyword_round_trips_through_GetText_and_TryGet()
        {
            int count = 0;
            foreach (Keyword k in Enum.GetValues(typeof(Keyword)))
            {
                if (k == Keyword.None) continue;
                count++;
                string text = KeywordTable.GetText(k);
                Assert.Equal(k.ToString(), text);
                Assert.True(KeywordTable.TryGet(text.AsSpan(), out Keyword back));
                Assert.Equal(k, back);
            }

            Assert.Equal(300, count);
            Assert.Equal(string.Empty, KeywordTable.GetText(Keyword.None));
        }

        [Fact]
        public void Reserved_count_matches_design()
        {
            int reserved = 0;
            foreach (Keyword k in Enum.GetValues(typeof(Keyword)))
            {
                if (KeywordTable.IsReserved(k)) reserved++;
            }

            Assert.Equal(185, reserved);
        }

        [Fact]
        public void Enum_is_alphabetical()
        {
            string prev = null;
            foreach (Keyword k in Enum.GetValues(typeof(Keyword)))
            {
                if (k == Keyword.None) continue;
                string name = k.ToString();
                if (prev != null) Assert.True(string.CompareOrdinal(prev, name) < 0, prev + " before " + name);
                prev = name;
            }
        }

        [Fact]
        public void TryGet_is_culture_independent_under_tr_TR()
        {
            CultureInfo old = CultureInfo.CurrentCulture;
            CultureInfo oldUi = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                CultureInfo.CurrentUICulture = new CultureInfo("tr-TR");
                Assert.True(KeywordTable.TryGet("insert".AsSpan(), out Keyword a));
                Assert.Equal(Keyword.INSERT, a);
                Assert.True(KeywordTable.TryGet("INDEX".AsSpan(), out Keyword b));
                Assert.Equal(Keyword.INDEX, b);
                Assert.True(KeywordTable.TryGet("identity".AsSpan(), out Keyword c));
                Assert.Equal(Keyword.IDENTITY, c);
                Assert.False(KeywordTable.TryGet("\u0130NSERT".AsSpan(), out _));
                Assert.False(KeywordTable.TryGet("\u0131nsert".AsSpan(), out _));
            }
            finally
            {
                CultureInfo.CurrentCulture = old;
                CultureInfo.CurrentUICulture = oldUi;
            }
        }

#if NET10_0_OR_GREATER
        [Fact]
        public void TryGet_does_not_allocate()
        {
            string[] words = { "select", "SeLeCt", "go", "Straße", "insert", "foo_bar" };
            for (int i = 0; i < 100; i++) Run(words);

            // Best of 3: tiered-JIT/OSR recompilation can allocate on this thread during one pass (flaky in incremental runs).
            long best = long.MaxValue;
            for (int attempt = 0; attempt < 3 && best != 0; attempt++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 10000; i++)
                {
                    KeywordTable.TryGet(words[i % words.Length].AsSpan(), out _);
                }

                best = Math.Min(best, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            Assert.Equal(0, best);
        }

        private static void Run(string[] words)
        {
            foreach (string w in words) KeywordTable.TryGet(w.AsSpan(), out _);
        }
#endif
    }
}
