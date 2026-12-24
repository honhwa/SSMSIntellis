using System.Collections.Generic;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-13: alias generation, alias collision and snippet matching must not depend on the current culture (tr-TR, de-DE).</summary>
    public class CultureAdversarialTests
    {
        private static InMemorySchemaCatalog Db()
        {
            var c = new InMemorySchemaCatalog("Main");
            string[] names = { "Item", "ISSUES", "Isbn", "IsSomething", "INumber", "İstanbul", "ınfo", "Straße", "StraßeTabelle", "ASx", "Info" };
            foreach (string n in names)
            {
                int id = c.AddObject("dbo", n, ObjectKinds.Table);
                c.AddColumn(id, "Id", "int");
            }
            return c;
        }

        private static SnippetCatalog Snips()
        {
            var errors = new List<string>();
            SnippetCatalog s = SnippetCatalog.Parse("[{\"name\":\"Info\",\"description\":\"d\",\"body\":\"SELECT 1\"},{\"name\":\"ISS\",\"description\":\"d\",\"body\":\"SELECT 2\"}]", errors.Add);
            Assert.Empty(errors);
            return s;
        }

        private static string AliasText(string sql, string display) => Insert(sql, display, Db());

        // ---- alias: first letter lower-cased invariantly (I -> i, never the Turkish dotless i)

        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("SELECT * FROM Ite|", "Item", "Item i")]
        [InlineData("SELECT * FROM ISSU|", "ISSUES", "ISSUES i")]
        [InlineData("SELECT * FROM Isb|", "Isbn", "Isbn i")]
        [InlineData("SELECT * FROM ite|", "Item", "Item i")]
        [InlineData("SELECT * FROM ITE|", "Item", "Item i")]
        public void P13_tr_TR_alias_uses_invariant_lowercase(string sql, string display, string expected) =>
            Assert.Equal(expected, AliasText(sql, display));

        [Theory]
        [UseCulture("de-DE")]
        [InlineData("SELECT * FROM Ite|", "Item", "Item i")]
        [InlineData("SELECT * FROM ISSU|", "ISSUES", "ISSUES i")]
        public void P13_de_DE_alias_uses_invariant_lowercase(string sql, string display, string expected) =>
            Assert.Equal(expected, AliasText(sql, display));

        // ---- collision with existing alias and with reserved keywords is OrdinalIgnoreCase

        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("SELECT * FROM Item I JOIN Ite|", "Item", "Item i1")]
        [InlineData("SELECT * FROM Item i JOIN Ite|", "Item", "Item i1")]
        [InlineData("SELECT * FROM Item AS I INNER JOIN ISSU|", "ISSUES", "ISSUES i1")]
        public void P13_tr_TR_alias_collision_ignores_case_ordinally(string sql, string display, string expected) =>
            Assert.Equal(expected, AliasText(sql, display));

        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("SELECT * FROM IsSom|", "IsSomething", "IsSomething is1")]
        [InlineData("SELECT * FROM INum|", "INumber", "INumber in1")]
        [InlineData("SELECT * FROM AS|", "ASx", "ASx as1")]
        public void P13_tr_TR_alias_equal_to_reserved_keyword_gets_suffix(string sql, string display, string expected) =>
            Assert.Equal(expected, AliasText(sql, display));

        // ---- exotic letters: same result as the invariant culture, no exception

        [Theory]
        [InlineData("SELECT * FROM İst|", "İstanbul")]
        [InlineData("SELECT * FROM ınf|", "ınfo")]
        [InlineData("SELECT * FROM Stra|", "Straße")]
        [InlineData("SELECT * FROM StraßeT|", "StraßeTabelle")]
        public void P13_exotic_names_give_same_alias_under_tr_TR_and_invariant(string sql, string display)
        {
            string inv = Under("", () => AliasText(sql, display));
            string tr = Under("tr-TR", () => AliasText(sql, display));
            string de = Under("de-DE", () => AliasText(sql, display));
            Assert.Equal(inv, tr);
            Assert.Equal(inv, de);
            Assert.StartsWith(display + " ", inv);
            Assert.True(inv.Length > display.Length + 1);
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_tr_TR_dotted_capital_I_does_not_match_ascii_I() =>
            CompletionAssert.DoesNotContain("SELECT * FROM İte|", Db(), "Item");

        // ---- snippets

        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("inf|")]
        [InlineData("INF|")]
        [InlineData("Inf|")]
        [InlineData("info|")]
        public void P13_tr_TR_snippet_prefix_matches_ordinal_ignore_case(string sql)
        {
            var o = new CompletionOptions { Snippets = Snips() };
            CompletionItem item = Item(sql, "Info", null, o, CompletionItemKind.Snippet);
            Assert.NotNull(item.Plan);
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_tr_TR_snippet_exact_name_with_I_ranks_first()
        {
            var o = new CompletionOptions { Snippets = Snips() };
            CompletionResult r = CompletionAssert.Run("ISS|", null, o);
            Assert.Equal("ISS", r.Items[0].DisplayText);
            Assert.Equal(CompletionItemKind.Snippet, r.Items[0].Kind);
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_tr_TR_snippet_lookup_is_ordinal_ignore_case()
        {
            SnippetCatalog s = Snips();
            Assert.True(s.TryGet("info", out _));
            Assert.True(s.TryGet("INFO", out _));
            Assert.True(s.TryGet("iss", out _));
            Assert.True(s.TryGet("ISS", out _));
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_tr_TR_snippet_names_sorted_ordinal_ignore_case()
        {
            SnippetCatalog s = SnippetCatalog.Parse("[{\"name\":\"zz\",\"description\":\"\",\"body\":\"1\"},{\"name\":\"Ia\",\"description\":\"\",\"body\":\"1\"},{\"name\":\"ia2\",\"description\":\"\",\"body\":\"1\"},{\"name\":\"Ib\",\"description\":\"\",\"body\":\"1\"}]", null);
            Assert.Equal(new[] { "Ia", "ia2", "Ib", "zz" }, s.Items.Select(i => i.Name).ToArray());
        }

        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("İx")]
        [InlineData("ıx")]
        [InlineData("straße")]
        [InlineData("ß")]
        public void P13_snippet_names_outside_ascii_are_skipped_with_one_message(string name)
        {
            var errors = new List<string>();
            SnippetCatalog s = SnippetCatalog.Parse("[{\"name\":\"" + name + "\",\"description\":\"d\",\"body\":\"b\"}]", errors.Add);
            Assert.Empty(s.Items);
            Assert.Single(errors);
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_tr_TR_default_snippet_ssf_still_found_in_upper_and_lower_case()
        {
            Assert.True(SnippetCatalog.Default.TryGet("SSF", out Snippet a));
            Assert.True(SnippetCatalog.Default.TryGet("ssf", out Snippet b));
            Assert.Same(a, b);
        }
    }
}
