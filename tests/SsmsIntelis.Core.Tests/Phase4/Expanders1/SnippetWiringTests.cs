using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders1.ExpandersKit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>Engine wiring of snippets (options, analyzer flag, plan attachment) and the lazy item texts.</summary>
    public class SnippetWiringTests
    {
        private static CompletionOptions WithSnippets() => Opts(o => o.Snippets = SnippetCatalog.Default);

        [Fact]
        public void Ssf_at_statement_start_is_offered_with_plan()
        {
            CompletionItem item = Item("ssf|", "ssf", WithSnippets(), kind: CompletionItemKind.Snippet);
            Assert.NotNull(item.Plan);
            Assert.Equal("SELECT * FROM ", item.Plan.Text);
            Assert.Equal(item.Plan.Text.Length, item.Plan.CaretOffset);
            Assert.Equal(item.Plan.Text, item.InsertText);
        }

        [Fact] public void Ssf_after_use_line_is_offered() => Assert.Equal("ssf", CompletionAssert.Run("USE AgricultureFinances\r\nssf|", null, WithSnippets()).Items[0].DisplayText);
        [Fact] public void Ssf_after_use_blank_line_is_offered() => Assert.Equal("ssf", CompletionAssert.Run("USE AgricultureFinances\r\n\r\nssf|", null, WithSnippets()).Items[0].DisplayText);
        [Fact] public void Ssf_after_use_quoted_is_offered() => Assert.Equal("ssf", CompletionAssert.Run("USE [Agri Finances]\nssf|", null, WithSnippets()).Items[0].DisplayText);
        [Fact] public void Ssf_after_use_semicolon_is_offered() => Assert.Equal("ssf", CompletionAssert.Run("USE AgricultureFinances;\nssf|", null, WithSnippets()).Items[0].DisplayText);
        [Fact] public void Use_name_still_lists_databases() => CompletionAssert.Allows("USE Agri|", CandidateKinds.Databases);
        [Fact] public void Use_then_select_from_still_works() => CompletionAssert.Allows("USE AgricultureFinances\nSELECT * FROM |", CandidateKinds.Tables);
        [Fact] public void Snippet_items_are_tab_only() => Assert.True(Item("ssf|", "ssf", WithSnippets(), kind: CompletionItemKind.Snippet).CommitTabOnly);
        [Fact] public void Ssf_is_first_on_exact_match() => Assert.Equal("ssf", CompletionAssert.Run("ssf|", null, WithSnippets()).Items[0].DisplayText);
        [Fact] public void Context_allows_snippets_when_word_typed() => CompletionAssert.Allows("ss|", CandidateKinds.Snippets | CandidateKinds.Keywords);
        [Fact] public void Context_without_word_has_no_snippets() => CompletionAssert.Allows("SELECT 1 |", CandidateKinds.Keywords, CandidateKinds.Snippets);
        [Fact] public void No_snippets_in_from_object_position() => Assert.DoesNotContain(CompletionAssert.Run("SELECT * FROM ssf|", null, WithSnippets()).Items, i => i.Kind == CompletionItemKind.Snippet);
        [Fact] public void No_snippets_after_qualifier() => Assert.DoesNotContain(CompletionAssert.Run("SELECT c.ssf| FROM dbo.Customers c", null, WithSnippets()).Items, i => i.Kind == CompletionItemKind.Snippet);
        [Fact] public void Empty_catalog_offers_none() => Assert.DoesNotContain(CompletionAssert.Run("ssf|").Items, i => i.Kind == CompletionItemKind.Snippet);

        [Fact]
        public void Lazy_alias_text_is_stable()
        {
            CompletionItem item = Item("SELECT * FROM Ord|", "Orders");
            Assert.Equal("Orders o", item.InsertText);
            Assert.Same(item.InsertText, item.InsertText);
        }

        [Fact]
        public void Lazy_plan_after_text_and_before_text()
        {
            // ISNULL takes parameters: caret before ")" (GETDATE now puts it after, SSMS-004 decision).
            CompletionItem a = Item("SELECT ISNU|", "ISNULL");
            Assert.Equal("ISNULL()", a.InsertText);
            Assert.Equal(7, a.Plan.CaretOffset);
            CompletionItem b = Item("SELECT ISNU|", "ISNULL");
            Assert.Equal(7, b.Plan.CaretOffset);
            Assert.Equal("ISNULL()", b.InsertText);
        }
    }
}
