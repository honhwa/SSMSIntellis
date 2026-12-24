using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Snippets
{
    public class SnippetExpanderTests
    {
        private static InsertPlan Build(string body, string indent = "", Func<string, string> vars = null)
        {
            return SnippetExpander.Build(new Snippet("t", "d", body), indent, vars);
        }

        private static InsertPlan Default(string name, string indent = "")
        {
            Assert.True(SnippetCatalog.Default.TryGet(name, out Snippet s));
            return SnippetExpander.Build(s, indent, null);
        }

        [Fact]
        public void Ssf_is_select_star_from_with_caret_at_end_and_no_stops()
        {
            InsertPlan p = Default("ssf");
            Assert.Equal("SELECT * FROM ", p.Text);
            Assert.Equal(14, p.CaretOffset);
            Assert.Empty(p.Placeholders);
        }

        [Fact]
        public void Wl_has_condition_stop_and_caret_inside_block()
        {
            InsertPlan p = Default("wl");
            Assert.Equal("WHILE 1 = 1\nBEGIN\n\t\nEND", p.Text);
            PlaceholderSpan s = Assert.Single(p.Placeholders);
            Assert.Equal("condition", s.Name);
            Assert.Equal("1 = 1", p.Text.Substring(s.Start, s.Length));
            Assert.Equal(p.Text.IndexOf("\n\t\n", StringComparison.Ordinal) + 2, p.CaretOffset);
        }

        [Fact]
        public void Ct_indents_every_following_line()
        {
            InsertPlan p = Default("ct", "\t");
            string[] lines = p.Text.Split('\n');
            Assert.True(lines.Length > 3);
            for (int i = 1; i < lines.Length; i++) Assert.StartsWith("\t", lines[i]);
            Assert.StartsWith("CREATE TABLE dbo.NewTable", lines[0]);
            Assert.Equal(2, p.Placeholders.Count);
            Assert.Equal("dbo", p.Text.Substring(p.Placeholders[0].Start, p.Placeholders[0].Length));
            Assert.Equal("NewTable", p.Text.Substring(p.Placeholders[1].Start, p.Placeholders[1].Length));
        }

        [Fact]
        public void No_indent_keeps_lines_unprefixed()
        {
            InsertPlan p = Build("a\nb\nc");
            Assert.Equal("a\nb\nc", p.Text);
        }

        [Fact]
        public void Indent_uses_given_whitespace()
        {
            Assert.Equal("a\n  b", Build("a\nb", "  ").Text);
        }

        [Fact]
        public void Crlf_and_cr_in_body_become_lf()
        {
            Assert.Equal("a\nb\nc", Build("a\r\nb\rc").Text);
        }

        [Fact]
        public void Double_dollar_is_one_dollar()
        {
            InsertPlan p = Build("cost $$5");
            Assert.Equal("cost $5", p.Text);
            Assert.Empty(p.Placeholders);
        }

        [Fact]
        public void Double_dollar_does_not_start_a_token()
        {
            Assert.Equal("$name$", Build("$$name$$").Text);
        }

        [Fact]
        public void Same_name_placeholder_repeats_default_and_is_one_stop()
        {
            InsertPlan p = Build("$name:a$ ... $name$");
            Assert.Equal("a ... a", p.Text);
            PlaceholderSpan s = Assert.Single(p.Placeholders);
            Assert.Equal(0, s.Start);
            Assert.Equal(1, s.Length);
        }

        [Fact]
        public void Placeholder_without_default_is_a_zero_length_stop()
        {
            InsertPlan p = Build("f($parameters$)");
            Assert.Equal("f()", p.Text);
            PlaceholderSpan s = Assert.Single(p.Placeholders);
            Assert.Equal(2, s.Start);
            Assert.Equal(0, s.Length);
        }

        [Fact]
        public void Digit_start_and_lone_dollar_are_literal()
        {
            Assert.Equal("$9x$", Build("$9x$").Text);
            Assert.Equal("a $ b", Build("a $ b").Text);
            Assert.Equal("end$", Build("end$").Text);
            Assert.Equal("$name", Build("$name").Text);
            Assert.Equal("$a:b", Build("$a:b").Text);
        }

        [Fact]
        public void Ssms_param_syntax_is_literal()
        {
            InsertPlan p = Build("WHERE x = <p, int, 1>");
            Assert.Equal("WHERE x = <p, int, 1>", p.Text);
            Assert.Empty(p.Placeholders);
        }

        [Fact]
        public void Date_uses_variables_and_null_func_gives_empty()
        {
            Assert.Equal("-- 2026-12-22", Build("-- $DATE$", "", n => n == "DATE" ? "2026-12-22" : "x").Text);
            Assert.Equal("-- ", Build("-- $DATE$", "", null).Text);
        }

        [Fact]
        public void All_variables_are_resolved_by_name()
        {
            InsertPlan p = Build("$DATE$|$TIME$|$USER$|$MACHINE$|$DBNAME$", "", n => "<" + n + ">");
            Assert.Equal("<DATE>|<TIME>|<USER>|<MACHINE>|<DBNAME>", p.Text);
        }

        [Fact]
        public void Variable_provider_that_throws_or_returns_null_gives_empty()
        {
            Assert.Equal("[]", Build("[$USER$]", "", n => null).Text);
            Assert.Equal("[]", Build("[$USER$]", "", n => throw new InvalidOperationException()).Text);
        }

        [Fact]
        public void Variable_value_with_newline_is_indented()
        {
            Assert.Equal("a\n\tb", Build("$USER$", "\t", n => "a\r\nb").Text);
        }

        [Fact]
        public void Selectedtext_is_empty()
        {
            Assert.Equal("()", Build("($SELECTEDTEXT$)").Text);
        }

        [Fact]
        public void Cursor_first_occurrence_wins_and_default_is_end()
        {
            InsertPlan p = Build("a$CURSOR$b$CURSOR$c");
            Assert.Equal("abc", p.Text);
            Assert.Equal(1, p.CaretOffset);
            Assert.Equal(3, Build("abc").CaretOffset);
        }

        [Fact]
        public void Cursor_after_indented_newline_accounts_for_indent()
        {
            InsertPlan p = Build("a\n$CURSOR$", "  ");
            Assert.Equal("a\n  ", p.Text);
            Assert.Equal(4, p.CaretOffset);
        }

        [Fact]
        public void Stops_after_indent_have_shifted_offsets()
        {
            InsertPlan p = Build("a\n$x:v$", "\t\t");
            Assert.Equal("a\n\t\tv", p.Text);
            Assert.Equal(4, p.Placeholders[0].Start);
        }

        [Fact]
        public void Default_text_with_newline_is_normalized_and_indented()
        {
            InsertPlan p = Build("$x:a\nb$", "\t");
            Assert.Equal("a\n\tb", p.Text);
            Assert.Equal(4, p.Placeholders[0].Length);
        }

        [Fact]
        public void Name_matching_for_repeats_is_case_insensitive()
        {
            InsertPlan p = Build("$Name:a$-$name$");
            Assert.Equal("a-a", p.Text);
            Assert.Single(p.Placeholders);
        }

        [Fact]
        public void Reserved_name_with_default_form_is_a_custom_stop()
        {
            InsertPlan p = Build("$DATE:x$");
            Assert.Equal("x", p.Text);
            Assert.Single(p.Placeholders);
        }

        [Fact]
        public void Empty_body_gives_empty_plan()
        {
            InsertPlan p = Build("");
            Assert.Equal(string.Empty, p.Text);
            Assert.Equal(0, p.CaretOffset);
        }

        [Fact]
        public void Every_default_snippet_builds_a_valid_plan_with_any_indent()
        {
            foreach (Snippet s in SnippetCatalog.Default.Items)
            {
                InsertPlan p = SnippetExpander.Build(s, "\t", null);
                Assert.DoesNotContain('\r', p.Text);
                Assert.InRange(p.CaretOffset, 0, p.Text.Length);
                Assert.DoesNotContain("$CURSOR$", p.Text);
            }
        }

        [Fact]
        public void Plan_survives_newline_normalization()
        {
            InsertPlan p = Default("wl").NormalizeNewlines("\r\n");
            Assert.Contains("\r\n", p.Text);
            PlaceholderSpan s = p.Placeholders[0];
            Assert.Equal("1 = 1", p.Text.Substring(s.Start, s.Length));
        }
    }
}
