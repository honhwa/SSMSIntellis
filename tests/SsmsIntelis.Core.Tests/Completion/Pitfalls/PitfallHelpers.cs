using System;
using System.Linq;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    internal static class PitfallHelpers
    {
        /// <summary>Asserts that exactly one item has this display text (P-09).</summary>
        public static void ExactlyOnce(string textWithCaret, string displayText)
        {
            var r = CompletionAssert.Run(textWithCaret);
            int n = r.Items.Count(i => string.Equals(i.DisplayText, displayText, StringComparison.Ordinal));
            Assert.True(n == 1, "Caret text \"" + textWithCaret + "\": expected '" + displayText + "' exactly once but found " + n + ".");
        }

        /// <summary>Asserts that no item display text starts with the prefix (P-07).</summary>
        public static void NoItemStartsWith(string textWithCaret, string prefix)
        {
            var r = CompletionAssert.Run(textWithCaret);
            var hit = r.Items.Where(i => i.DisplayText.StartsWith(prefix, StringComparison.Ordinal)).Select(i => i.DisplayText).ToArray();
            Assert.True(hit.Length == 0, "Caret text \"" + textWithCaret + "\": unexpected items starting with '" + prefix + "': " + string.Join(", ", hit));
        }
    }
}
