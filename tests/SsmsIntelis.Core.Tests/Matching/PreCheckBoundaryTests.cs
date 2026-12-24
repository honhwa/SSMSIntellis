using System;
using System.Reflection;
using SsmsIntelis.Core.Matching;
using Xunit;

namespace SsmsIntelis.Core.Tests.Matching
{
    // GATE-003 C4: Matcher.PreCheck (private) result codes: 0 ordinal prefix, 1 ignore-case prefix, 2 subsequence only, 3 no match.
    public class PreCheckBoundaryTests
    {
        private delegate int PreCheckFn(ReadOnlySpan<char> text, ReadOnlySpan<char> filter);

        private static readonly PreCheckFn Fn = (PreCheckFn)Delegate.CreateDelegate(
            typeof(PreCheckFn),
            typeof(Matcher).GetMethod("PreCheck", BindingFlags.NonPublic | BindingFlags.Static));

        private static int Run(string text, string filter) => Fn(text.AsSpan(), filter.AsSpan());

        [Fact] public void Empty_text_and_empty_pattern() => Assert.Equal(0, Run("", ""));
        [Fact] public void Empty_pattern_is_prefix_of_any_text() => Assert.Equal(0, Run("abc", ""));
        [Fact] public void Empty_text_non_empty_pattern() => Assert.Equal(3, Run("", "a"));
        [Fact] public void Pattern_longer_than_text() => Assert.Equal(3, Run("ab", "abc"));
        [Fact] public void Pattern_ending_exactly_at_text_end_ordinal() => Assert.Equal(0, Run("customer", "customer"));
        [Fact] public void Pattern_ending_exactly_at_text_end_ignore_case() => Assert.Equal(1, Run("CUSTOMER", "customer"));
        [Fact] public void Subsequence_ending_at_last_char() => Assert.Equal(2, Run("abcdef", "adf"));
        [Fact] public void Subsequence_missing_last_char() => Assert.Equal(3, Run("abcde", "adf"));

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(15)]
        [InlineData(16)]
        [InlineData(17)]
        public void Lengths_around_vector_boundaries(int n)
        {
            string text = new string('a', n);
            Assert.Equal(0, Run(text, text));                          // full length ordinal
            Assert.Equal(1, Run(text, new string('A', n)));            // full length ignore-case
            Assert.Equal(0, Run(text, new string('a', n - 1)));        // one shorter
            Assert.Equal(3, Run(text, new string('a', n + 1)));        // one longer
            Assert.Equal(0, Run(text + "b", text));                    // pattern ends one before text end

            // mismatch only in the last char: still a subsequence only if the char exists earlier
            string mismatchLast = new string('a', n - 1) + "b";
            Assert.Equal(3, Run(text, mismatchLast));
            Assert.Equal(2, Run(mismatchLast + "a", new string('a', n)));
        }

        [Fact] public void Mismatch_in_first_char_of_long_text() => Assert.Equal(2, Run("xabcdefghijklmnopq", "abq"));
        [Fact] public void Mismatch_in_last_char_of_long_text_ignore_case() => Assert.Equal(1, Run("abcdefghijklmnopQ", "abcdefghijklmnopq"));

        [Fact] public void Sharp_s_is_ordinal_prefix() => Assert.Equal(0, Run("straße", "straß"));
        [Fact] public void Sharp_s_does_not_fold_to_ss() => Assert.Equal(3, Run("strasse", "straß"));
        [Fact] public void Turkish_dotted_I_ordinal() => Assert.Equal(0, Run("İstanbul", "İst"));
        [Fact] public void Turkish_dotless_i_ordinal() => Assert.Equal(0, Run("ısı", "ıs"));
        [Fact] public void Turkish_dotted_I_is_not_ascii_I() => Assert.NotEqual(0, Run("Istanbul", "İst"));
        [Fact] public void Turkish_dotless_i_is_not_ascii_i() => Assert.NotEqual(1, Run("isi", "ıs"));

        [Fact]
        public void Surrogate_pair_at_end()
        {
            string text = "a\U0001F600"; // a + U+1F600 (2 UTF-16 units)
            Assert.Equal(0, Run(text, text));
            Assert.Equal(0, Run(text, "a\uD83D"));   // pattern ends in the middle of the pair
            Assert.Equal(3, Run("a\uD83D", text));   // pattern longer than text
            Assert.Equal(2, Run("xa\U0001F600", text));
        }
    }
}
