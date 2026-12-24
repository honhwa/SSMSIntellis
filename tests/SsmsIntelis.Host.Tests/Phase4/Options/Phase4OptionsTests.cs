using System;
using System.IO;
using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Host.Options;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Options
{
    public class Phase4OptionsTests
    {
        [Fact]
        public void Defaults_match_plan_and_all_expanders_are_on()
        {
            var o = new IntelisOptions();
            Assert.True(o.AliasEnabled);
            Assert.False(o.AliasIncludeAs);
            Assert.Equal("tbl;vw", o.AliasIgnorePrefixes);
            Assert.Equal("", o.CustomAliases);
            Assert.Equal(ColumnQualification.WhenAmbiguous, o.QualifyColumns);
            Assert.True(o.AddFunctionParentheses);
            Assert.True(o.ExpandStar);
            Assert.True(o.ExpandInsert);
            Assert.False(o.InsertIncludeIdentity);
            Assert.True(o.ExpandExec);
            Assert.Equal(JoinRules.All, o.JoinConditions);
            Assert.True(o.CrossDatabase);
            Assert.True(o.SnippetsEnabled);
            Assert.Equal("", o.TeamSnippetFolder);
            Assert.Equal(8, o.MaxReferencedDatabases);
        }

        [Fact]
        public void UppercaseKeywords_defaults_to_true_and_survives_validate_and_enable_toggle()
        {
            Assert.True(new IntelisOptions().UppercaseKeywords);
            Assert.True(IntelisOptions.Default.Validate().UppercaseKeywords);
            Assert.False(new IntelisOptions(uppercaseKeywords: false).Validate().UppercaseKeywords);
            Assert.False(new IntelisOptions(uppercaseKeywords: false).WithEnabled(true).UppercaseKeywords);
        }

        [Fact]
        public void User_snippet_folder_defaults_to_localappdata()
        {
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SsmsIntelis", "Snippets");
            Assert.Equal(expected, new IntelisOptions().UserSnippetFolder);
            Assert.Equal(expected, new IntelisOptions(userSnippetFolder: "  ").Validate().UserSnippetFolder);
        }

        [Fact]
        public void ToCompletionOptions_maps_every_option()
        {
            var o = new IntelisOptions(aliasEnabled: false, aliasIncludeAs: true, aliasIgnorePrefixes: "x;y", customAliases: "dbo.Orders=ord;Items=it",
                qualifyColumns: ColumnQualification.Always, addFunctionParentheses: false, expandStar: false, expandInsert: false,
                insertIncludeIdentity: true, expandExec: false, joinConditions: JoinRules.ForeignKeys, crossDatabase: false);
            CompletionOptions c = o.ToCompletionOptions();
            Assert.False(c.Alias.Enabled);
            Assert.True(c.Alias.IncludeAs);
            Assert.Equal(new[] { "x", "y" }, c.Alias.IgnorePrefixes.ToArray());
            Assert.Equal("ord", c.Alias.Custom["dbo.Orders"]);
            Assert.Equal("it", c.Alias.Custom["items"]);
            Assert.Equal(ColumnQualification.Always, c.QualifyColumns);
            Assert.False(c.AddFunctionParentheses);
            Assert.False(c.ExpandStar);
            Assert.False(c.ExpandInsert);
            Assert.True(c.InsertIncludeIdentity);
            Assert.False(c.ExpandExec);
            Assert.Equal(JoinRules.ForeignKeys, c.JoinConditions);
            Assert.False(c.CrossDatabase);
        }

        [Fact]
        public void Alias_case_defaults_to_lower_and_maps()
        {
            Assert.Equal(AliasCase.Lower, new IntelisOptions().AliasCase);
            Assert.Equal(AliasCase.Lower, new IntelisOptions().ToCompletionOptions().Alias.Case);
            Assert.Equal(AliasCase.Upper, new IntelisOptions(aliasCase: AliasCase.Upper).ToCompletionOptions().Alias.Case);
            Assert.Equal(AliasCase.Lower, new IntelisOptions(aliasCase: (AliasCase)99).Validate().AliasCase);
        }

        [Fact]
        public void Default_options_give_default_core_options()
        {
            CompletionOptions c = new IntelisOptions().ToCompletionOptions();
            CompletionOptions d = CompletionOptions.Default;
            Assert.Equal(d.ExpandStar, c.ExpandStar);
            Assert.Equal(d.ExpandInsert, c.ExpandInsert);
            Assert.Equal(d.ExpandExec, c.ExpandExec);
            Assert.Equal(d.AddFunctionParentheses, c.AddFunctionParentheses);
            Assert.Equal(d.QualifyColumns, c.QualifyColumns);
            Assert.Equal(d.JoinConditions, c.JoinConditions);
            Assert.Equal(d.CrossDatabase, c.CrossDatabase);
            Assert.Equal(d.Alias.Enabled, c.Alias.Enabled);
            Assert.Equal(d.Alias.IgnorePrefixes.ToArray(), c.Alias.IgnorePrefixes.ToArray());
            Assert.Empty(c.Alias.Custom);
            Assert.Same(SnippetCatalog.Empty, c.Snippets);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(1, 1)]
        [InlineData(8, 8)]
        [InlineData(32, 32)]
        [InlineData(33, 32)]
        [InlineData(1000, 32)]
        public void MaxReferencedDatabases_is_clamped(int value, int expected)
        {
            Assert.Equal(expected, new IntelisOptions(maxReferencedDatabases: value).Validate().MaxReferencedDatabases);
        }

        [Fact]
        public void Bad_enum_values_fall_back()
        {
            var o = new IntelisOptions(qualifyColumns: (ColumnQualification)77, joinConditions: (JoinRules)200).Validate();
            Assert.Equal(ColumnQualification.WhenAmbiguous, o.QualifyColumns);
            Assert.Equal(JoinRules.All, o.JoinConditions);
        }

        [Fact]
        public void Join_rule_combinations_survive()
        {
            Assert.Equal(JoinRules.ForeignKeys | JoinRules.NamePattern,
                new IntelisOptions(joinConditions: JoinRules.ForeignKeys | JoinRules.NamePattern).Validate().JoinConditions);
            Assert.Equal(JoinRules.None, new IntelisOptions(joinConditions: JoinRules.None).Validate().JoinConditions);
        }

        [Theory]
        [InlineData("tbl;vw", "tbl;vw")]
        [InlineData(" tbl , vw ;; ", "tbl;vw")]
        [InlineData("tbl;TBL;vw", "tbl;vw")]
        [InlineData("tbl\nvw", "tbl;vw")]
        [InlineData("a b;vw", "vw")]
        [InlineData("", "")]
        public void Alias_prefixes_are_cleaned(string input, string expected)
        {
            Assert.Equal(expected, new IntelisOptions(aliasIgnorePrefixes: input).Validate().AliasIgnorePrefixes);
        }

        [Fact]
        public void Custom_aliases_drop_bad_entries()
        {
            var o = new IntelisOptions(customAliases: "dbo.Orders=ord;=x;noalias=;novalue;a.b.c=abc;Items=it;ok=a-b;.x=q;x.=q").Validate();
            Assert.Equal("dbo.Orders=ord;Items=it", o.CustomAliases);
        }

        [Fact]
        public void Custom_aliases_keys_are_case_insensitive_and_last_wins()
        {
            var map = IntelisOptions.ParseCustomAliases("Items=a;ITEMS=b");
            Assert.Single(map);
            Assert.Equal("b", map["items"]);
        }

        [Fact]
        public void Custom_aliases_accept_newlines_and_commas()
        {
            var map = IntelisOptions.ParseCustomAliases("a=x,b=y\r\nc=z");
            Assert.Equal(3, map.Count);
        }

        [Fact]
        public void Snippets_are_passed_only_when_enabled()
        {
            SnippetCatalog cat = SnippetCatalog.Default;
            Func<string, string> v = n => n;
            CompletionOptions on = new IntelisOptions().ToCompletionOptions(null, cat, v);
            Assert.Same(cat, on.Snippets);
            Assert.Same(v, on.SnippetVariable);
            CompletionOptions off = new IntelisOptions(snippetsEnabled: false).ToCompletionOptions(null, cat, v);
            Assert.Same(SnippetCatalog.Empty, off.Snippets);
            Assert.Null(off.SnippetVariable);
        }

        [Fact]
        public void Existing_options_survive_validate_and_with_enabled()
        {
            var o = new IntelisOptions(maxItems: 7, serverExclude: "prod*", expandStar: false, teamSnippetFolder: @"C:\t", maxReferencedDatabases: 3);
            IntelisOptions w = o.WithEnabled(false);
            Assert.False(w.Enabled);
            Assert.Equal(7, w.MaxItems);
            Assert.False(w.ExpandStar);
            Assert.Equal(@"C:\t", w.TeamSnippetFolder);
            Assert.Equal(3, w.MaxReferencedDatabases);
            Assert.True(o.Enabled);
        }
    }
}
