using SsmsIntelis.Host.Policy;
using Xunit;

namespace SsmsIntelis.Host.Tests.Policy
{
    /// <summary>H1: the first session in a fresh view is dismissed by the editor's ViewSpecificFormatMap; restart it once.</summary>
    public class RestartOnForeignDismissTests
    {
        private const string FormatMap = "Microsoft.VisualStudio.Text.Classification.Implementation.ViewSpecificFormatMap";
        private const string Handler = "Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Implementation.CompletionCommandHandler";

        [Theory]
        // the M3 case: first SEL, format map dismisses, caret still in the word
        [InlineData(FormatMap, false, 3, 40.0, true, false, true, true)]
        // format map is recognised at any age
        [InlineData(FormatMap, false, 3, 5000.0, true, false, true, true)]
        [InlineData("Microsoft.VisualStudio.Text.Classification.Implementation.ClassificationFormatMap", false, 3, 10.0, true, false, true, true)]
        // unknown dismisser only inside the window
        [InlineData("unknown", false, 3, 200.0, true, false, true, true)]
        [InlineData("unknown", false, 3, 1500.0, true, false, true, false)]
        [InlineData(null, false, 3, 200.0, true, false, true, true)]
        // user dismissals never restart (Escape / separator go through the command handler or our filter)
        [InlineData(Handler, false, 3, 50.0, true, false, true, false)]
        [InlineData("SsmsIntelis.Vsix.Editor.CommandFilter", false, 3, 50.0, true, false, true, false)]
        // once per view
        [InlineData(FormatMap, false, 3, 40.0, true, true, true, false)]
        // committed, no items, caret left the word, disabled
        [InlineData(FormatMap, true, 3, 40.0, true, false, true, false)]
        [InlineData(FormatMap, false, 0, 40.0, true, false, true, false)]
        [InlineData(FormatMap, false, 3, 40.0, false, false, true, false)]
        [InlineData(FormatMap, false, 3, 40.0, true, false, false, false)]
        public void Restart_table(string dismisser, bool committed, int items, double ageMs, bool sameWord, bool already, bool enabled, bool expected) =>
            Assert.Equal(expected, TriggerPolicy.RestartOnForeignDismiss(dismisser, committed, items, ageMs, sameWord, already, enabled));
    }
}
