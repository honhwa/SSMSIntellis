using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Contracts
{
    public class OptionsDefaultsTests
    {
        [Fact]
        public void Defaults()
        {
            var o = new CompletionOptions();
            Assert.True(o.Alias.Enabled);
            Assert.False(o.Alias.IncludeAs);
            Assert.Equal(new[] { "tbl", "vw" }, o.Alias.IgnorePrefixes);
            Assert.Empty(o.Alias.Custom);
            Assert.Equal(ColumnQualification.WhenAmbiguous, o.QualifyColumns);
            Assert.True(o.AddFunctionParentheses);
            Assert.True(o.ExpandStar);
            Assert.True(o.ExpandInsert);
            Assert.False(o.InsertIncludeIdentity);
            Assert.True(o.ExpandExec);
            Assert.Equal(JoinRules.All, o.JoinConditions);
            Assert.Equal((JoinRules)7, JoinRules.ForeignKeys | JoinRules.SameNamePk | JoinRules.NamePattern);
            Assert.True(o.CrossDatabase);
            Assert.Same(SnippetCatalog.Empty, o.Snippets);
            Assert.Null(o.SnippetVariable);
        }

        [Fact]
        public void Clone_is_independent()
        {
            var o = new CompletionOptions();
            CompletionOptions c = o.Clone();
            o.Alias.Enabled = false;
            o.ExpandStar = false;
            Assert.True(c.Alias.Enabled);
            Assert.True(c.ExpandStar);
        }

        [Fact]
        public void New_enum_values_are_appended()
        {
            Assert.Equal(1u << 24, (uint)CandidateKinds.Triggers);
            Assert.Equal(1u << 25, (uint)CandidateKinds.Snippets);
            Assert.Equal(1u << 26, (uint)CandidateKinds.StarExpansion);
            Assert.True(CompletionItemKind.Trigger > CompletionItemKind.GroupByAll);
            Assert.True(CompletionItemKind.StarExpansion > CompletionItemKind.Snippet);
        }

        [Fact]
        public void Snippet_catalog_skeleton()
        {
            Assert.Empty(SnippetCatalog.Empty.Items);
            Assert.False(SnippetCatalog.Empty.TryGet("x", out _));
            var cat = new SnippetCatalog(new[] { new Snippet("sel", "d", "b"), new Snippet("Zed", "d", "b") });
            Assert.True(cat.TryGet("SEL", out Snippet s));
            Assert.Equal("sel", s.Name);
            Assert.True(cat.TryGet("zed", out _));
            Assert.False(cat.TryGet("nope", out _));
        }
    }
}
