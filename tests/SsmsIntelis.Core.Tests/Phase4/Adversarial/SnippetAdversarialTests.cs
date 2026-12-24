using System;
using System.Collections.Generic;
using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-27: SSMS template syntax is literal, "$$" is a dollar, every other "$" is literal; plus plan validity.</summary>
    public class SnippetAdversarialTests
    {
        private static InsertPlan Build(string body, string indent = "", Func<string, string> vars = null) =>
            SnippetExpander.Build(new Snippet("t", "d", body), indent, vars);

        private static string Stop(InsertPlan p, int i) => p.Text.Substring(p.Placeholders[i].Start, p.Placeholders[i].Length);

        // ---- SSMS <param, type, value> text is literal

        [Theory]
        [InlineData("SELECT <a, int, 1>")]
        [InlineData("SELECT <a, int, 1> FROM <t, sysname, dbo.T>")]
        [InlineData("WHERE x = <Value, varchar(10), 'abc'>")]
        [InlineData("<a,int,1>")]
        [InlineData("<>")]
        [InlineData("a < b AND c > d")]
        public void P27_template_parameters_are_literal_text_without_stops(string body)
        {
            InsertPlan p = Build(body);
            Assert.Equal(body, p.Text);
            Assert.Empty(p.Placeholders);
            Assert.Equal(body.Length, p.CaretOffset);
        }

        [Fact]
        public void P27_template_parameter_next_to_real_placeholder()
        {
            InsertPlan p = Build("SELECT <a, int, 1>, $x:5$");
            Assert.Equal("SELECT <a, int, 1>, 5", p.Text);
            Assert.Equal("5", Stop(p, 0));
            Assert.Single(p.Placeholders);
        }

        [Fact]
        public void P27_template_parameter_with_dollar_cursor()
        {
            InsertPlan p = Build("SELECT <a, int, 1> FROM $CURSOR$");
            Assert.Equal("SELECT <a, int, 1> FROM ", p.Text);
            Assert.Equal(p.Text.Length, p.CaretOffset);
        }

        [Fact]
        public void P27_template_parameter_is_unchanged_by_indentation()
        {
            InsertPlan p = Build("SELECT <a, int, 1>\nFROM <t, sysname, T>", "\t");
            Assert.Equal("SELECT <a, int, 1>\n\tFROM <t, sysname, T>", p.Text);
        }

        // ---- $$ escape

        [Theory]
        [InlineData("a $$ b", "a $ b")]
        [InlineData("$$", "$")]
        [InlineData("$$$$", "$$")]
        [InlineData("$$$$$$", "$$$")]
        [InlineData("$$name$$", "$name$")]
        [InlineData("$$CURSOR$$", "$CURSOR$")]
        [InlineData("'$$5'", "'$5'")]
        [InlineData("<a, int, 1> $$", "<a, int, 1> $")]
        public void P27_double_dollar_is_one_dollar_and_never_a_placeholder(string body, string expectedText)
        {
            InsertPlan p = Build(body);
            Assert.Equal(expectedText, p.Text);
            Assert.Empty(p.Placeholders);
            Assert.Equal(expectedText.Length, p.CaretOffset);
        }

        [Fact]
        public void P27_escaped_dollar_does_not_disturb_real_cursor()
        {
            InsertPlan p = Build("SELECT '$$' $CURSOR$ FROM t");
            Assert.Equal("SELECT '$'  FROM t", p.Text);
            Assert.Equal("SELECT '$' ".Length, p.CaretOffset);
        }

        [Fact]
        public void P27_escaped_dollar_before_real_placeholder_still_makes_a_stop()
        {
            InsertPlan p = Build("$$$x:y$");
            Assert.Equal("$y", p.Text);
            Assert.Equal("y", Stop(p, 0));
        }

        // ---- other "$" is literal

        [Theory]
        [InlineData("a $ b")]
        [InlineData("$")]
        [InlineData("price $5")]
        [InlineData("$1$")]
        [InlineData("$a b$")]
        [InlineData("$unterminated")]
        [InlineData("$name:default")]
        [InlineData("x$")]
        [InlineData("$ $")]
        public void P27_other_dollars_are_literal(string body)
        {
            InsertPlan p = Build(body);
            Assert.Equal(body, p.Text);
            Assert.Empty(p.Placeholders);
        }

        // ---- plan validity for every oddity

        [Theory]
        [InlineData("$a$ $b:2$ $a$ $CURSOR$ $$ <a, int, 1>")]
        [InlineData("$CURSOR$$CURSOR$")]
        [InlineData("$SELECTEDTEXT$$DATE$$TIME$")]
        [InlineData("\r\n$x$\r\n$y:1$\r\n")]
        [InlineData("")]
        [InlineData("$a:$")]
        [InlineData("$_:_$$_$")]
        public void P27_plan_is_always_valid(string body)
        {
            InsertPlan p = Build(body, "  ", n => "V");
            Assert.InRange(p.CaretOffset, 0, p.Text.Length);
            Assert.DoesNotContain("\r", p.Text);
            int prevEnd = 0;
            foreach (PlaceholderSpan s in p.Placeholders)
            {
                Assert.True(s.Start >= prevEnd);
                Assert.True(s.Length >= 0);
                Assert.True(s.End <= p.Text.Length);
                Assert.False(string.IsNullOrEmpty(s.Name));
                prevEnd = s.End;
            }
        }

        [Fact]
        public void P27_repeated_custom_name_is_one_stop_with_the_same_default()
        {
            InsertPlan p = Build("$n:abc$ and $n$");
            Assert.Equal("abc and abc", p.Text);
            Assert.Single(p.Placeholders);
        }

        // ---- through the engine

        private static CompletionOptions Opts(string json)
        {
            var errors = new List<string>();
            SnippetCatalog c = SnippetCatalog.Parse(json, errors.Add);
            Assert.Empty(errors);
            return new CompletionOptions { Snippets = c };
        }

        [Fact]
        public void P27_engine_item_keeps_template_text_literal()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"SELECT <a, int, 1> $$ x\"}]");
            InsertPlan p = Item("tpl|", "tpl", null, o, CompletionItemKind.Snippet).Plan;
            Assert.Equal("SELECT <a, int, 1> $ x", p.Text);
            Assert.Empty(p.Placeholders);
            Assert.Equal(p.Text.Length, p.CaretOffset);
        }

        [Fact]
        public void P27_engine_item_with_json_escaped_dollars()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"$$a\\n$x:<q, int, 2>$\"}]");
            InsertPlan p = Item("tpl|", "tpl", null, o, CompletionItemKind.Snippet).Plan;
            Assert.Equal("$a\n<q, int, 2>", p.Text);
            Assert.Equal("<q, int, 2>", Stop(p, 0));
        }

        [Fact]
        public void P27_engine_item_indents_following_lines_with_the_caret_line_indent()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"A $$\\nB <a, int, 1>\"}]");
            InsertPlan p = Item("  tpl|", "tpl", null, o, CompletionItemKind.Snippet).Plan;
            Assert.Equal("A $\n  B <a, int, 1>", p.Text);
        }

        [Fact]
        public void P27_engine_snippets_never_appear_inside_a_string_or_comment()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"x\"}]");
            Assert.Empty(CompletionAssert.Run("SELECT 'tpl|'", null, o).Items.Where(i => i.Kind == CompletionItemKind.Snippet));
            Assert.Empty(CompletionAssert.Run("-- tpl|", null, o).Items.Where(i => i.Kind == CompletionItemKind.Snippet));
            Assert.Empty(CompletionAssert.Run("/* tpl| */", null, o).Items.Where(i => i.Kind == CompletionItemKind.Snippet));
        }

        [Fact]
        public void P27_engine_snippets_not_offered_with_empty_filter()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"x\"}]");
            Assert.Empty(CompletionAssert.Run("|", null, o).Items.Where(i => i.Kind == CompletionItemKind.Snippet));
        }

        [Fact]
        public void P27_engine_snippets_not_offered_after_a_qualifier()
        {
            CompletionOptions o = Opts("[{\"name\":\"tpl\",\"description\":\"d\",\"body\":\"x\"}]");
            Assert.Empty(CompletionAssert.Run("SELECT * FROM dbo.tpl|", null, o).Items.Where(i => i.Kind == CompletionItemKind.Snippet));
        }

        [Fact]
        public void P27_exact_snippet_name_ranks_first()
        {
            CompletionOptions o = Opts("[{\"name\":\"sel\",\"description\":\"d\",\"body\":\"SELECT $CURSOR$\"}]");
            CompletionResult r = CompletionAssert.Run("sel|", null, o);
            Assert.Equal("sel", r.Items[0].DisplayText);
            Assert.Equal(CompletionItemKind.Snippet, r.Items[0].Kind);
        }

        [Fact]
        public void P27_snippet_does_not_rank_above_a_keyword_on_a_prefix_match()
        {
            CompletionOptions o = Opts("[{\"name\":\"SELECZ\",\"description\":\"d\",\"body\":\"x\"}]");
            CompletionResult r = CompletionAssert.Run("sel|", null, o);
            int kw = IndexOf(r, "SELECT");
            int sn = IndexOf(r, "SELECZ");
            Assert.True(kw >= 0 && sn >= 0 && kw < sn, "keyword at " + kw + ", snippet at " + sn);
        }

        private static int IndexOf(CompletionResult r, string display)
        {
            for (int i = 0; i < r.Items.Count; i++) if (r.Items[i].DisplayText == display) return i;
            return -1;
        }

        [Theory]
        [InlineData("[{\"name\":\"\",\"description\":\"\",\"body\":\"x\"}]")]
        [InlineData("[{\"name\":\"a-b\",\"description\":\"\",\"body\":\"x\"}]")]
        [InlineData("[{\"name\":\"a b\",\"description\":\"\",\"body\":\"x\"}]")]
        [InlineData("[{\"name\":\"abcdefghijklmnopqrstuvwxyz0123456789\",\"description\":\"\",\"body\":\"x\"}]")]
        [InlineData("[{\"name\":\"$$\",\"description\":\"\",\"body\":\"x\"}]")]
        [InlineData("[{\"name\":\"<a>\",\"description\":\"\",\"body\":\"x\"}]")]
        public void P27_invalid_snippet_names_are_skipped_with_one_message(string json)
        {
            var errors = new List<string>();
            SnippetCatalog c = SnippetCatalog.Parse(json, errors.Add);
            Assert.Empty(c.Items);
            Assert.Single(errors);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("[")]
        [InlineData("[{\"name\":\"a\",\"body\":")]
        [InlineData("[1,2,3]")]
        [InlineData("null")]
        public void P27_malformed_snippet_files_never_throw(string json)
        {
            SnippetCatalog c = SnippetCatalog.Parse(json, null);
            Assert.NotNull(c);
        }
    }
}
