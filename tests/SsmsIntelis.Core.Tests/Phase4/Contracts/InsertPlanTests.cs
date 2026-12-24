using System;
using SsmsIntelis.Core.Completion;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Contracts
{
    public class InsertPlanTests
    {
        private static PlaceholderSpan[] P(params (int s, int l, string n)[] a)
        {
            var r = new PlaceholderSpan[a.Length];
            for (int i = 0; i < a.Length; i++) r[i] = new PlaceholderSpan(a[i].s, a[i].l, a[i].n);
            return r;
        }

        [Fact]
        public void Spec_example_crlf()
        {
            var plan = new InsertPlan("a\nb", P((2, 1, "x")), 3).NormalizeNewlines("\r\n");
            Assert.Equal("a\r\nb", plan.Text);
            Assert.Equal(3, plan.Placeholders[0].Start);
            Assert.Equal(1, plan.Placeholders[0].Length);
            Assert.Equal("x", plan.Placeholders[0].Name);
            Assert.Equal(4, plan.CaretOffset);
        }

        [Theory]
        [InlineData("abc", 0, 0, "\r\n", "abc", 0, 0)]
        [InlineData("a\nb", 0, 1, "\r\n", "a\r\nb", 0, 1)]
        [InlineData("a\nb", 1, 1, "\r\n", "a\r\nb", 1, 2)]
        [InlineData("a\nb", 2, 1, "\r\n", "a\r\nb", 3, 1)]
        [InlineData("a\n\nb", 3, 1, "\r\n", "a\r\n\r\nb", 5, 1)]
        [InlineData("a\nb\nc", 0, 5, "\r\n", "a\r\nb\r\nc", 0, 7)]
        [InlineData("a\nb\nc", 2, 3, "\r\n", "a\r\nb\r\nc", 3, 4)]
        [InlineData("a\nb", 2, 1, "\r", "a\rb", 2, 1)]
        [InlineData("a\nb", 2, 1, "\n", "a\nb", 2, 1)]
        [InlineData("a\nb", 2, 1, "\r\n\r\n", "a\r\n\r\nb", 5, 1)]
        public void Newline_table(string text, int start, int length, string nl, string expectText, int expectStart, int expectLength)
        {
            var plan = new InsertPlan(text, P((start, length, "p")), text.Length).NormalizeNewlines(nl);
            Assert.Equal(expectText, plan.Text);
            Assert.Equal(expectStart, plan.Placeholders[0].Start);
            Assert.Equal(expectLength, plan.Placeholders[0].Length);
            Assert.Equal(expectText.Length, plan.CaretOffset);
        }

        [Fact]
        public void Lf_returns_same_instance()
        {
            var plan = new InsertPlan("a\nb", null, 0);
            Assert.Same(plan, plan.NormalizeNewlines("\n"));
            Assert.Empty(plan.Placeholders);
        }

        [Fact]
        public void No_newline_in_text_returns_same_instance()
        {
            var plan = new InsertPlan("ab", null, 1);
            Assert.Same(plan, plan.NormalizeNewlines("\r\n"));
        }

        [Fact]
        public void Empty_newline_is_rejected()
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("a", null, 0).NormalizeNewlines(""));
        }

        [Fact]
        public void Overlap_is_rejected()
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("abcdef", P((0, 3, "a"), (2, 2, "b")), 0));
        }

        [Fact]
        public void Out_of_order_is_rejected()
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("abcdef", P((3, 1, "a"), (1, 1, "b")), 0));
        }

        [Theory]
        [InlineData(-1, 1)]
        [InlineData(0, -1)]
        [InlineData(5, 2)]
        [InlineData(7, 0)]
        public void Out_of_range_span_is_rejected(int start, int length)
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("abcdef", P((start, length, "a")), 0));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(7)]
        public void Caret_out_of_range_is_rejected(int caret)
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("abcdef", null, caret));
        }

        [Fact]
        public void Carriage_return_in_text_is_rejected()
        {
            Assert.Throws<ArgumentException>(() => new InsertPlan("a\r\nb", null, 0));
        }

        [Fact]
        public void Adjacent_and_boundary_spans_are_accepted()
        {
            var plan = new InsertPlan("abcdef", P((0, 3, "a"), (3, 3, "b"), (6, 0, "end")), 6);
            Assert.Equal(3, plan.Placeholders.Count);
        }

        [Fact]
        public void Item_with_plan_requires_matching_text()
        {
            var plan = new InsertPlan("a\nb", null, 0);
            var item = new CompletionItem("s", "a\nb", CompletionItemKind.Snippet, null, 1, plan, true);
            Assert.Same(plan, item.Plan);
            Assert.True(item.CommitTabOnly);
            Assert.Throws<ArgumentException>(() => new CompletionItem("s", "other", CompletionItemKind.Snippet, null, 1, plan, false));
            var plain = new CompletionItem("s", "x", CompletionItemKind.Keyword, null, 1);
            Assert.Null(plain.Plan);
            Assert.False(plain.CommitTabOnly);
        }
    }
}
