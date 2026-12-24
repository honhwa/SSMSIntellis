using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Snippets
{
    public class SnippetParserTests
    {
        private static SnippetCatalog Parse(string json, out List<string> messages)
        {
            var list = new List<string>();
            SnippetCatalog c = SnippetCatalog.Parse(json, list.Add);
            messages = list;
            return c;
        }

        [Fact]
        public void Default_has_21_snippets()
        {
            Assert.Equal(21, SnippetCatalog.Default.Items.Count);
        }

        [Fact]
        public void Default_is_sorted_and_unique()
        {
            IReadOnlyList<Snippet> items = SnippetCatalog.Default.Items;
            for (int i = 1; i < items.Count; i++)
            {
                Assert.True(string.Compare(items[i - 1].Name, items[i].Name, StringComparison.OrdinalIgnoreCase) < 0, items[i].Name);
            }
        }

        [Fact]
        public void Default_is_a_singleton()
        {
            Assert.Same(SnippetCatalog.Default, SnippetCatalog.Default);
        }

        [Fact]
        public void Default_contains_ssf_with_owner_body()
        {
            Assert.True(SnippetCatalog.Default.TryGet("SSF", out Snippet s));
            Assert.Equal("SELECT * FROM $CURSOR$", s.Body);
            Assert.Equal("SELECT * FROM", s.Description);
        }

        [Fact]
        public void Default_bodies_use_lf_and_valid_names()
        {
            foreach (Snippet s in SnippetCatalog.Default.Items)
            {
                Assert.True(s.Name.Length >= 1 && s.Name.Length <= 32, s.Name);
                Assert.DoesNotContain('\r', s.Body);
            }
        }

        [Fact]
        public void Simple_file()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"description\":\"d\",\"body\":\"b\"}]", out var m);
            Snippet s = Assert.Single(c.Items);
            Assert.Equal("a", s.Name);
            Assert.Equal("d", s.Description);
            Assert.Equal("b", s.Body);
            Assert.Empty(m);
        }

        [Fact]
        public void Empty_array_is_empty_catalog_without_message()
        {
            SnippetCatalog c = Parse("  [ ]  ", out var m);
            Assert.Empty(c.Items);
            Assert.Empty(m);
        }

        [Fact]
        public void Null_json_is_empty()
        {
            Assert.Empty(SnippetCatalog.Parse(null!, null).Items);
        }

        [Fact]
        public void Null_sink_is_allowed()
        {
            Assert.Empty(SnippetCatalog.Parse("{", null).Items);
        }

        [Fact]
        public void Standard_escapes()
        {
            SnippetCatalog c = Parse("[{\"name\":\"e\",\"body\":\"a\\nb\\tc\\\"d\\\\e\\/f\\r\\ng\\b\\f\"}]", out _);
            Assert.Equal("a\nb\tc\"d\\e/f\r\ng\b\f", c.Items[0].Body);
        }

        [Fact]
        public void Unicode_escapes_including_surrogate_pair()
        {
            SnippetCatalog c = Parse("[{\"name\":\"u\",\"body\":\"\\u0024x\\u00E4\\uD83D\\uDE00\"}]", out var m);
            Assert.Equal("$x\u00E4\uD83D\uDE00", c.Items[0].Body);
            Assert.Empty(m);
        }

        [Fact]
        public void Bad_unicode_escape_is_fatal_with_one_message()
        {
            SnippetCatalog c = Parse("[{\"name\":\"u\",\"body\":\"\\u00G1\"},{\"name\":\"v\",\"body\":\"x\"}]", out var m);
            Assert.Empty(c.Items);
            Assert.Single(m);
        }

        [Fact]
        public void Unknown_fields_are_skipped()
        {
            string json = "[{\"id\":7,\"name\":\"a\",\"tags\":[1,2,{\"x\":[true,null]}],\"meta\":{\"k\":\"v\",\"n\":-1.5e3},\"body\":\"b\",\"flag\":false}]";
            SnippetCatalog c = Parse(json, out var m);
            Assert.Equal("b", Assert.Single(c.Items).Body);
            Assert.Empty(m);
        }

        [Fact]
        public void Bom_and_crlf_file()
        {
            string json = "\uFEFF[\r\n  {\r\n    \"name\": \"a\",\r\n    \"body\": \"b\"\r\n  }\r\n]\r\n";
            SnippetCatalog c = Parse(json, out var m);
            Assert.Single(c.Items);
            Assert.Empty(m);
        }

        [Fact]
        public void Trailing_comma_in_array_gives_message_and_keeps_entries()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"body\":\"1\"},{\"name\":\"b\",\"body\":\"2\"},]", out var m);
            Assert.Equal(2, c.Items.Count);
            Assert.Single(m);
        }

        [Fact]
        public void Trailing_comma_in_object_gives_message_and_keeps_entry()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"body\":\"1\",}]", out var m);
            Assert.Single(c.Items);
            Assert.Single(m);
        }

        [Fact]
        public void Not_an_array_is_empty_with_one_message()
        {
            SnippetCatalog c = Parse("{\"name\":\"a\",\"body\":\"b\"}", out var m);
            Assert.Empty(c.Items);
            Assert.Single(m);
        }

        [Fact]
        public void Empty_file_is_empty_with_one_message()
        {
            SnippetCatalog c = Parse("", out var m);
            Assert.Empty(c.Items);
            Assert.Single(m);
        }

        [Fact]
        public void Truncated_file_is_empty_with_one_message()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"body\":\"b", out var m);
            Assert.Empty(c.Items);
            Assert.Single(m);
        }

        [Fact]
        public void Garbage_is_empty_with_one_message()
        {
            SnippetCatalog c = Parse("[{\"name\" \"a\"}]", out var m);
            Assert.Empty(c.Items);
            Assert.Single(m);
        }

        [Theory]
        [InlineData("")]
        [InlineData("has space")]
        [InlineData("a-b")]
        [InlineData("\u0130x")]
        [InlineData("stra\u00DFe")]
        [InlineData("012345678901234567890123456789012")]
        public void Invalid_name_is_skipped_with_one_message(string name)
        {
            string json = "[{\"name\":\"" + name + "\",\"body\":\"b\"},{\"name\":\"ok\",\"body\":\"c\"}]";
            SnippetCatalog c = Parse(json, out var m);
            Assert.Equal("ok", Assert.Single(c.Items).Name);
            Assert.Single(m);
        }

        [Fact]
        public void Name_of_32_chars_is_valid()
        {
            string name = new string('a', 32);
            SnippetCatalog c = Parse("[{\"name\":\"" + name + "\",\"body\":\"b\"}]", out var m);
            Assert.Single(c.Items);
            Assert.Empty(m);
        }

        [Fact]
        public void Missing_body_or_name_is_skipped()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\"},{\"body\":\"b\"},{\"name\":\"c\",\"body\":\"d\"}]", out var m);
            Assert.Equal("c", Assert.Single(c.Items).Name);
            Assert.Equal(2, m.Count);
        }

        [Fact]
        public void Non_string_body_is_skipped()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"body\":5},{\"name\":\"c\",\"body\":\"d\"}]", out var m);
            Assert.Equal("c", Assert.Single(c.Items).Name);
            Assert.Single(m);
        }

        [Fact]
        public void Non_object_element_is_skipped()
        {
            SnippetCatalog c = Parse("[1, \"x\", [2], {\"name\":\"c\",\"body\":\"d\"}]", out var m);
            Assert.Equal("c", Assert.Single(c.Items).Name);
            Assert.Equal(3, m.Count);
        }

        [Fact]
        public void Missing_description_is_empty()
        {
            SnippetCatalog c = Parse("[{\"name\":\"a\",\"body\":\"b\"}]", out _);
            Assert.Equal(string.Empty, c.Items[0].Description);
        }

        [Fact]
        public void Duplicate_name_in_one_file_last_wins_case_insensitive()
        {
            SnippetCatalog c = Parse("[{\"name\":\"Ab\",\"body\":\"1\"},{\"name\":\"aB\",\"body\":\"2\"}]", out _);
            Assert.Equal("2", Assert.Single(c.Items).Body);
        }

        [Fact]
        public void Items_are_sorted_ordinal_ignore_case()
        {
            SnippetCatalog c = Parse("[{\"name\":\"b\",\"body\":\"1\"},{\"name\":\"A\",\"body\":\"1\"},{\"name\":\"_x\",\"body\":\"1\"},{\"name\":\"a2\",\"body\":\"1\"}]", out _);
            Assert.Equal(new[] { "A", "a2", "b", "_x" }, new[] { c.Items[0].Name, c.Items[1].Name, c.Items[2].Name, c.Items[3].Name });
        }

        [Fact]
        public void TryGet_ignores_case_and_misses_unknown()
        {
            SnippetCatalog c = Parse("[{\"name\":\"Ss\",\"body\":\"1\"}]", out _);
            Assert.True(c.TryGet("sS", out _));
            Assert.False(c.TryGet("\u00DF", out _));
            Assert.False(c.TryGet(null!, out _));
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void TryGet_is_culture_independent_in_turkish()
        {
            SnippetCatalog c = Parse("[{\"name\":\"ii\",\"body\":\"1\"},{\"name\":\"IF_x\",\"body\":\"1\"}]", out _);
            Assert.True(c.TryGet("II", out _));
            Assert.True(c.TryGet("if_X", out _));
            Assert.False(c.TryGet("\u0130\u0130", out _));
        }

        [Fact]
        public void Deeply_nested_unknown_field_is_fatal_not_a_crash()
        {
            var sb = new StringBuilder("[{\"name\":\"a\",\"body\":\"b\",\"x\":");
            for (int i = 0; i < 1000; i++) sb.Append('[');
            Assert.Empty(Parse(sb.ToString(), out var m).Items);
            Assert.Single(m);
        }

        [Fact]
        public void Faulty_sink_does_not_throw()
        {
            SnippetCatalog c = SnippetCatalog.Parse("[1]", _ => throw new InvalidOperationException());
            Assert.Empty(c.Items);
        }

        [Fact]
        public void Merge_higher_layer_wins_by_name()
        {
            SnippetCatalog low = Parse("[{\"name\":\"a\",\"body\":\"low\"},{\"name\":\"b\",\"body\":\"low\"}]", out _);
            SnippetCatalog high = Parse("[{\"name\":\"A\",\"body\":\"high\"},{\"name\":\"c\",\"body\":\"high\"}]", out _);
            SnippetCatalog m = SnippetCatalog.Merge(low, high);
            Assert.Equal(3, m.Items.Count);
            Assert.True(m.TryGet("a", out Snippet a));
            Assert.Equal("high", a.Body);
            Assert.True(m.TryGet("b", out Snippet b));
            Assert.Equal("low", b.Body);
        }

        [Fact]
        public void Merge_with_default_overrides_ssf()
        {
            SnippetCatalog user = Parse("[{\"name\":\"ssf\",\"body\":\"SELECT 1\"}]", out _);
            SnippetCatalog m = SnippetCatalog.Merge(SnippetCatalog.Default, user);
            Assert.Equal(21, m.Items.Count);
            m.TryGet("ssf", out Snippet s);
            Assert.Equal("SELECT 1", s.Body);
        }

        [Fact]
        public void Merge_ignores_null_and_empty_inputs()
        {
            Assert.Empty(SnippetCatalog.Merge().Items);
            Assert.Empty(SnippetCatalog.Merge(null!, SnippetCatalog.Empty).Items);
            Assert.Equal(21, SnippetCatalog.Merge(null!, SnippetCatalog.Default).Items.Count);
        }

        [Fact]
        public void Parse_1000_snippets_is_fast()
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < 1000; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"s").Append(i).Append("\",\"description\":\"Snippet number ").Append(i)
                  .Append("\",\"body\":\"SELECT $CURSOR$\\nFROM $table:dbo.T").Append(i).Append("$\\nWHERE 1 = 1\"}");
            }

            sb.Append(']');
            string json = sb.ToString();
            Assert.Equal(1000, SnippetCatalog.Parse(json, null).Items.Count);
            long best = long.MaxValue;
            for (int r = 0; r < 5; r++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                SnippetCatalog.Parse(json, null);
                sw.Stop();
                if (sw.ElapsedMilliseconds < best) best = sw.ElapsedMilliseconds;
            }

            Assert.True(best <= 20, "best parse ms = " + best);
        }
    }
}
