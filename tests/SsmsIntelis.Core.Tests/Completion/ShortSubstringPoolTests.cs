using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    /// <summary>SSMS-002 G3: short-filter substrings are dropped from the list but kept when a host asks for its refilter pool.</summary>
    public class ShortSubstringPoolTests
    {
        private static string[] Names(string text, bool keep)
        {
            var cat = new InMemorySchemaCatalog("Db");
            cat.AddSchema("dbo");
            cat.AddObject("dbo", "EdgeTypes", ObjectKinds.Table);
            cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            using (var d = new DocumentState(new StringTextSource(text)))
                return CompletionEngine.GetCompletions(d, text.Length, cat, new CompletionOptions { KeepShortSubstrings = keep })
                    .Items.Select(i => i.DisplayText).ToArray();
        }

        [Fact]
        public void Default_drops_two_char_substring() => Assert.DoesNotContain("EdgeTypes", Names("SELECT * FROM dg", false));

        [Fact]
        public void Pool_keeps_two_char_substring() => Assert.Contains("EdgeTypes", Names("SELECT * FROM dg", true));

        [Fact]
        public void Three_char_substring_matches_by_default() => Assert.Contains("EdgeTypes", Names("SELECT * FROM dge", false));
    }
}
