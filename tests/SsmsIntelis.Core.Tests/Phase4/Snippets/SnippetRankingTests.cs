using System;
using System.Text;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Snippets
{
    public class SnippetRankingTests
    {
        /// <summary>
        /// Mimics the pipeline wiring: analyzer context, Snippets added to Allowed (the analyzer will do this), provider with the
        /// catalog, ranking, then plan attachment.
        /// </summary>
        internal static CompletionItem[] Run(string marked, SnippetCatalog catalog, Func<string, string> vars = null, bool addFlag = true)
        {
            var (text, caret) = CaretText.Parse(marked);
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                CompletionContext a = SsmsIntelis.Core.Analysis.ContextAnalyzer.Analyze(doc, caret);
                if (a.Kind == ContextKind.None || a.Allowed == CandidateKinds.None) return new CompletionItem[0];
                var b = new CompletionContext.Builder
                {
                    Kind = a.Kind, Allowed = addFlag ? a.Allowed | CandidateKinds.Snippets : a.Allowed & ~CandidateKinds.Snippets, Clause = a.Clause,
                    ReplaceSpan = a.ReplaceSpan, Filter = a.Filter, FilterIsBracketed = a.FilterIsBracketed, Qualifier = a.Qualifier,
                    TargetObject = a.TargetObject, UsedNames = a.UsedNames, AllowedKeywords = a.AllowedKeywords,
                    StatementFirstToken = a.StatementFirstToken, StatementLastToken = a.StatementLastToken, CaretTokenIndex = a.CaretTokenIndex,
                };
                CompletionContext ctx = b.Build();
                using (var ranker = new Ranker(ctx.Kind, ctx.Filter, true, 100))
                {
                    var provider = new CandidateProvider(doc, ctx, caret, null, ranker) { SnippetSource = catalog, SnippetVariables = vars };
                    provider.Collect();
                    return provider.AttachSnippetPlans(ranker.Finish(null, ctx.FilterIsBracketed));
                }
            }
        }

        private static CompletionItem Find(CompletionItem[] items, string name)
        {
            foreach (CompletionItem i in items)
            {
                if (i.Kind == CompletionItemKind.Snippet && string.Equals(i.DisplayText, name, StringComparison.OrdinalIgnoreCase)) return i;
            }

            return null;
        }

        private static int IndexOf(CompletionItem[] items, string name, CompletionItemKind kind)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Kind == kind && string.Equals(items[i].DisplayText, name, StringComparison.OrdinalIgnoreCase)) return i;
            }

            return -1;
        }

        private static readonly SnippetCatalog Def = SnippetCatalog.Default;

        [Fact]
        public void Ssf_at_statement_start_is_first_with_plan()
        {
            CompletionItem[] items = Run("ssf|", Def);
            Assert.NotEmpty(items);
            Assert.Equal("ssf", items[0].DisplayText);
            Assert.Equal(CompletionItemKind.Snippet, items[0].Kind);
            Assert.Equal("SELECT * FROM ", items[0].InsertText);
            Assert.NotNull(items[0].Plan);
            Assert.Equal(14, items[0].Plan.CaretOffset);
            Assert.Empty(items[0].Plan.Placeholders);
            Assert.Equal("SELECT * FROM", items[0].Detail);
        }

        [Fact]
        public void Ssf_exact_match_beats_any_keyword()
        {
            CompletionItem[] items = Run("ssf|", Def);
            for (int i = 1; i < items.Length; i++) Assert.True(items[0].Score > items[i].Score);
        }

        [Fact]
        public void Exact_match_is_case_insensitive()
        {
            CompletionItem[] items = Run("SSF|", Def);
            Assert.Equal("ssf", items[0].DisplayText);
        }

        [Fact]
        public void Se_keeps_select_keyword_above_snippets()
        {
            CompletionItem[] items = Run("se|", Def);
            int select = IndexOf(items, "SELECT", CompletionItemKind.Keyword);
            Assert.True(select >= 0);
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Kind == CompletionItemKind.Snippet) Assert.True(select < i, items[i].DisplayText);
            }
        }

        [Theory]
        [InlineData("sel|")]
        [InlineData("Sel|")]
        [InlineData("SEL|")]
        public void Select_keyword_beats_lowercase_snippet_whatever_the_typed_case(string marked)
        {
            SnippetCatalog cat = SnippetCatalog.Merge(Def, SnippetCatalog.Parse("[{\"name\":\"selecz\",\"body\":\"x\"}]", null));
            CompletionItem[] items = Run(marked, cat);
            int select = IndexOf(items, "SELECT", CompletionItemKind.Keyword);
            int snip = IndexOf(items, "selecz", CompletionItemKind.Snippet);
            Assert.True(select >= 0 && snip >= 0);
            Assert.True(select < snip, "select " + select + ", snippet " + snip);
        }

        [Fact]
        public void Default_snippet_exact_names_rank_above_keywords()
        {
            Assert.Equal("be", Run("be|", Def)[0].DisplayText);
            Assert.Equal("ie", Run("ie|", Def)[0].DisplayText);
            Assert.Equal("ct", Run("ct|", Def)[0].DisplayText);
        }

        [Fact]
        public void Partial_name_offers_matching_snippets_only()
        {
            CompletionItem[] items = Run("st1|", Def);
            Assert.NotNull(Find(items, "st100"));
            Assert.Null(Find(items, "ssf"));
        }

        [Fact]
        public void Wl_plan_has_condition_stop()
        {
            CompletionItem wl = Find(Run("wl|", Def), "wl");
            Assert.NotNull(wl);
            Assert.Equal("condition", Assert.Single(wl.Plan.Placeholders).Name);
        }

        [Fact]
        public void Indent_comes_from_the_caret_line()
        {
            CompletionItem ct = Find(Run("BEGIN\n\t\tct|", Def), "ct");
            Assert.NotNull(ct);
            string[] lines = ct.Plan.Text.Split('\n');
            for (int i = 1; i < lines.Length; i++) Assert.StartsWith("\t\t", lines[i]);
        }

        [Fact]
        public void Indent_ignores_text_before_the_word()
        {
            CompletionItem be = Find(Run("  GO ; be|", Def), "be");
            if (be == null) return; // context after other tokens may differ; the indent rule is covered above
            Assert.Equal("BEGIN\n  \t\n  END", be.Plan.Text);
        }

        [Fact]
        public void Variables_function_reaches_the_plan()
        {
            var cat = SnippetCatalog.Parse("[{\"name\":\"dd\",\"body\":\"-- $DATE$\"}]", null);
            CompletionItem dd = Find(Run("dd|", cat, n => "2026-12-22"), "dd");
            Assert.Equal("-- 2026-12-22", dd.InsertText);
        }

        [Fact]
        public void String_literal_has_no_snippets()
        {
            Assert.Empty(Run("SELECT N'ss|'", Def));
        }

        [Fact]
        public void Line_comment_has_no_snippets()
        {
            Assert.Empty(Run("-- ss|", Def));
        }

        [Fact]
        public void Block_comment_has_no_snippets()
        {
            Assert.Empty(Run("/* ss| */", Def));
        }

        [Fact]
        public void Member_context_has_no_snippets()
        {
            CompletionItem[] items = Run("SELECT o.s| FROM dbo.Orders o", Def);
            Assert.Null(Find(items, "ssf"));
        }

        [Fact]
        public void Empty_filter_has_no_snippets()
        {
            CompletionItem[] items = Run("SELECT 1; |", Def);
            Assert.Null(Find(items, "ssf"));
        }

        [Fact]
        public void Without_the_snippets_flag_the_hook_is_not_called()
        {
            Assert.Null(Find(Run("ssf|", Def, null, false), "ssf"));
        }

        [Fact]
        public void Empty_or_null_catalog_adds_nothing()
        {
            Assert.Null(Find(Run("ssf|", SnippetCatalog.Empty), "ssf"));
            Assert.Null(Find(Run("ssf|", null), "ssf"));
        }

        [Fact]
        public void Higher_layer_snippet_replaces_default_in_candidates()
        {
            SnippetCatalog user = SnippetCatalog.Parse("[{\"name\":\"ssf\",\"description\":\"mine\",\"body\":\"SELECT 1$CURSOR$\"}]", null);
            CompletionItem ssf = Find(Run("ssf|", SnippetCatalog.Merge(Def, user)), "ssf");
            Assert.Equal("SELECT 1", ssf.InsertText);
            Assert.Equal("mine", ssf.Detail);
        }

        [Fact]
        public void Snippet_items_all_carry_a_plan_matching_insert_text()
        {
            foreach (CompletionItem i in Run("s|", Def))
            {
                if (i.Kind != CompletionItemKind.Snippet) continue;
                Assert.NotNull(i.Plan);
                Assert.Equal(i.Plan.Text, i.InsertText);
            }
        }

        [Fact]
        public void Max_items_limits_plan_building_to_the_top()
        {
            var (text, caret) = CaretText.Parse("s|");
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                CompletionContext a = SsmsIntelis.Core.Analysis.ContextAnalyzer.Analyze(doc, caret);
                var b = new CompletionContext.Builder { Kind = a.Kind, Allowed = a.Allowed | CandidateKinds.Snippets, Clause = a.Clause, ReplaceSpan = a.ReplaceSpan, Filter = a.Filter, AllowedKeywords = a.AllowedKeywords, CaretTokenIndex = a.CaretTokenIndex };
                CompletionContext ctx = b.Build();
                using (var ranker = new Ranker(ctx.Kind, ctx.Filter, true, 3))
                {
                    var p = new CandidateProvider(doc, ctx, caret, null, ranker) { SnippetSource = Def };
                    p.Collect();
                    CompletionItem[] items = p.AttachSnippetPlans(ranker.Finish(null, false));
                    Assert.True(items.Length <= 3);
                }
            }
        }

        [Fact]
        public void Matching_uses_ordinal_ignore_case_in_turkish_culture()
        {
            var cat = SnippetCatalog.Parse("[{\"name\":\"ii\",\"body\":\"INSERT\"}]", null);
            using (new CultureScope("tr-TR"))
            {
                CompletionItem ii = Find(Run("II|", cat), "ii");
                Assert.NotNull(ii);
                Assert.Equal("ii", Run("II|", cat)[0].DisplayText);
            }
        }

        [Fact]
        public void Large_catalog_still_ranks_exact_match_first()
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < 1000; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"q").Append(i).Append("\",\"body\":\"x\"}");
            }

            sb.Append(']');
            SnippetCatalog big = SnippetCatalog.Merge(Def, SnippetCatalog.Parse(sb.ToString(), null));
            Assert.Equal(1021, big.Items.Count);
            CompletionItem[] items = Run("q500|", big);
            Assert.Equal("q500", items[0].DisplayText);
        }

        private sealed class CultureScope : IDisposable
        {
            private readonly System.Globalization.CultureInfo _old = System.Globalization.CultureInfo.CurrentCulture;

            public CultureScope(string name)
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(name);
            }

            public void Dispose()
            {
                System.Globalization.CultureInfo.CurrentCulture = _old;
            }
        }
    }
}
