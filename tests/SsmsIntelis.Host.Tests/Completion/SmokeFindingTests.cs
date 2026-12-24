using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Host.Tests.Completion
{
    /// <summary>PH3-M1 smoke findings F1-F4, replayed through the same Host calls the Vsix makes.</summary>
    public class SmokeFindingTests
    {
        /// <summary>Types <paramref name="typed"/> key by key after <paramref name="prefix"/> with incremental edits, as ViewSession.Compute does.</summary>
        private static PresentedList TypeKeys(CompletionController c, string prefix, string typed, ISchemaCatalog catalog, out TriggerDecision firstKey)
        {
            string text = prefix;
            c.Compute(new StringTextSource(text), null, text.Length, catalog);
            firstKey = TriggerDecision.None;
            PresentedList list = PresentedList.Empty;
            for (int i = 0; i < typed.Length; i++)
            {
                int at = text.Length;
                text += typed[i];
                list = c.Compute(new StringTextSource(text), new TextChange(at, 0, 1), text.Length, catalog);
                if (i == 0) firstKey = TriggerPolicy.Decide(TriggerKind.Typed, typed[i], false, list.Context, typedWord: list.Context.Filter);
            }

            return list;
        }

        [Theory]
        [InlineData("")]
        [InlineData("SELECT 1;\n")]
        [InlineData("SELECT * FROM t\n")]
        [InlineData("SELECT a FROM t WHERE a = 1\n\n")]
        [InlineData("SELECT * FROM t -- note\n")]
        public void F1_typed_letters_at_statement_start_open_select(string before)
        {
            using (var c = new CompletionController())
            {
                var list = TypeKeys(c, before, "SEL", null, out TriggerDecision first);
                Assert.Equal(TriggerDecision.Start, first);
                Assert.Equal(ContextKind.Keyword, list.Context.Kind);
                Assert.Equal("SELECT", list.Items.First().DisplayText);
            }
        }

        // G1 (M2): empty document, also after the whole text was deleted, and with a catalog.
        [Theory]
        [InlineData("", false)]
        [InlineData("", true)]
        [InlineData("SELECT * FROM Sales.Tbl01\nSEL", false)]
        [InlineData("SELECT * FROM Sales.Tbl01\nSEL", true)]
        public void G1_empty_document_letters_start(string before, bool withCatalog)
        {
            ISchemaCatalog cat = withCatalog ? AwLike() : null;
            using (var c = new CompletionController())
            {
                if (before.Length > 0)
                {
                    c.Compute(new StringTextSource(before), null, before.Length, cat);
                    c.Compute(new StringTextSource(""), new TextChange(0, before.Length, 0), 0, cat); // Ctrl+A, Delete
                }

                var list = TypeKeys(c, "", "SEL", cat, out TriggerDecision first);
                Assert.Equal(TriggerDecision.Start, first);
                Assert.Equal("SELECT", list.Items.First().DisplayText);
            }
        }

        [Fact]
        public void F1_same_line_after_from_keeps_clause_keywords_only()
        {
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource("SELECT * FROM t W"), null, 17, null);
                Assert.Contains(list.Items, i => i.DisplayText == "WHERE");
                Assert.DoesNotContain(list.Items, i => i.DisplayText == "WHILE");
            }
        }

        [Fact]
        public void F3_digit_after_equals_offers_nothing_and_never_commits()
        {
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource("SELECT x.a FROM t x WHERE x.a = 1"), null, 33, null);
                Assert.Empty(list.Items);

                // A list opened on "= " and refiltered by "1" must not offer LOG10 (short substring), nor commit it.
                var open = c.Compute(new StringTextSource("SELECT x.a FROM t x WHERE x.a = "), null, 32, null);
                Assert.Contains(open.Items, i => i.DisplayText == "LOG10");
                Assert.DoesNotContain(c.Refilter(open, "1").Items, i => i.DisplayText == "LOG10");
                Assert.Equal(TriggerDecision.Dismiss, TriggerPolicy.Decide(TriggerKind.Typed, '1', true, null, typedWord: "1"));
                Assert.Equal(CommitDecision.DismissAndPassThrough, CommitPolicy.Decide(CommitKey.Enter, Options.IntelisOptions.Default, "LOG10", "1"));
            }
        }

        private static InMemorySchemaCatalog AwLike()
        {
            var cat = new InMemorySchemaCatalog("IntelisMeta_Aw");
            cat.AddSchema("dbo");
            cat.AddSchema("Person");
            cat.AddSchema("Sales");
            cat.AddDatabase("IntelisMeta_Aw");
            cat.AddDatabase("SmrLab_Open_1");
            cat.AddDatabase("SmrLab_Open_2");
            cat.AddObject("dbo", "EdgeTypes", ObjectKinds.Table);
            cat.AddObject("Person", "Tbl02", ObjectKinds.Table);
            cat.AddObject("Person", "PersonPhone", ObjectKinds.Table);
            cat.AddObject("Sales", "Peers", ObjectKinds.View);
            return cat;
        }

        [Fact]
        public void F4_object_ref_prefix_matches_first_and_short_substrings_dropped()
        {
            var cat = AwLike();
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource("SELECT * FROM Pe"), null, 16, cat);
                string[] names = list.Items.Select(i => i.DisplayText).ToArray();
                Assert.Equal(new[] { "PersonPhone", "Peers", "Person" }, names.Take(3).ToArray());
                Assert.DoesNotContain("EdgeTypes", names);
                Assert.DoesNotContain("OPENXML", names);
                Assert.DoesNotContain("SmrLab_Open_1", names);
            }
        }

        [Fact]
        public void F4_refilter_parity_with_engine()
        {
            var cat = AwLike();
            using (var c = new CompletionController())
            using (var c2 = new CompletionController())
            {
                var open = c.Compute(new StringTextSource("SELECT * FROM "), null, 14, cat);
                foreach (string typed in new[] { "P", "Pe", "Per", "pen", "Smr", "dge" })
                {
                    var expected = c2.Compute(new StringTextSource("SELECT * FROM " + typed), null, 14 + typed.Length, cat);
                    var actual = c.Refilter(open, typed);
                    Assert.Equal(expected.Items.Select(i => i.DisplayText + "/" + i.Kind), actual.Items.Take(expected.Items.Count).Select(i => i.DisplayText + "/" + i.Kind));
                }
            }
        }

        // G3 (M2): the list opened at "FROM d" must still yield EdgeTypes once "dge" is typed (short substrings are hidden, not lost).
        [Theory]
        [InlineData("SELECT * FROM d", "dge")]
        [InlineData("SELECT * FROM dg", "dge")]
        [InlineData("SELECT * FROM ", "dge")]
        public void G3_refilter_from_short_filter_brings_substring_back(string opened, string typed)
        {
            var cat = AwLike();
            using (var c = new CompletionController())
            {
                var open = c.Compute(new StringTextSource(opened), null, opened.Length, cat);
                if (!opened.EndsWith(" ")) Assert.DoesNotContain(open.Items, i => i.DisplayText == "EdgeTypes");
                var r = c.Refilter(open, typed);
                Assert.Equal("EdgeTypes", r.Items.First().DisplayText);
                Assert.DoesNotContain(c.Refilter(r, "d").Items, i => i.DisplayText == "EdgeTypes");
            }
        }

        [Fact]
        public void F4_three_char_substring_still_matches()
        {
            var cat = AwLike();
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource("SELECT * FROM dge"), null, 17, cat);
                Assert.Contains(list.Items, i => i.DisplayText == "EdgeTypes");
            }
        }
    }
}
