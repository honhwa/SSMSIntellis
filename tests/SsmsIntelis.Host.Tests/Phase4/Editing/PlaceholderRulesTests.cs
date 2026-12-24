using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Host.Tests.Policy;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Editing
{
    // SSMS-004: rules the Vsix commit/placeholder adapters execute (no decisions in the Vsix, GATE-004 C9).
    public class PlaceholderRulesTests
    {
        private static TextRange R(int s, int e) => new TextRange(s, e);

        [Fact]
        public void CommitRange_plain_item_keeps_applicable_span()
        {
            var r = PlaceholderRules.CommitRange(R(10, 13), R(9, 13), hasPlan: false, commitTabOnly: false);
            Assert.Equal(10, r.Start);
            Assert.Equal(13, r.End);
        }

        [Fact]
        public void CommitRange_star_item_includes_the_star()
        {
            // "SELECT *|": the word span is empty at the caret, the engine span is the '*'.
            var r = PlaceholderRules.CommitRange(R(8, 8), R(7, 8), hasPlan: false, commitTabOnly: true);
            Assert.Equal(7, r.Start);
            Assert.Equal(8, r.End);
        }

        [Fact]
        public void CommitRange_qualified_star_includes_qualifier()
        {
            // "SELECT x.*|"
            var r = PlaceholderRules.CommitRange(R(10, 10), R(7, 10), hasPlan: false, commitTabOnly: true);
            Assert.Equal(7, r.Start);
            Assert.Equal(10, r.End);
        }

        [Fact]
        public void CommitRange_plan_item_unions_and_keeps_typed_tail()
        {
            // Engine span "ss" computed earlier, the user typed "f" since: applicable "ssf".
            var r = PlaceholderRules.CommitRange(R(0, 3), R(0, 2), hasPlan: true, commitTabOnly: true);
            Assert.Equal(0, r.Start);
            Assert.Equal(3, r.End);
        }

        [Fact]
        public void CommitRange_ignores_missing_or_disjoint_engine_span()
        {
            Assert.Equal(5, PlaceholderRules.CommitRange(R(5, 7), null, true, false).Start);
            var r = PlaceholderRules.CommitRange(R(20, 22), R(3, 4), true, false);
            Assert.Equal(20, r.Start);
            Assert.Equal(22, r.End);
        }

        [Theory]
        [InlineData(SessionKey.Tab, true, true, false, false, true)]
        [InlineData(SessionKey.ShiftTab, true, true, false, false, true)]
        [InlineData(SessionKey.Enter, true, true, false, false, true)]
        [InlineData(SessionKey.Escape, true, true, false, false, true)]
        [InlineData(SessionKey.Tab, true, false, false, false, false)]   // no session: Tab never taken (D-012)
        [InlineData(SessionKey.Enter, true, true, true, false, false)]   // our list open: the list gets the key
        [InlineData(SessionKey.Tab, true, true, true, false, false)]
        [InlineData(SessionKey.Tab, true, true, false, true, false)]     // Copilot ghost text visible: Tab yields
        [InlineData(SessionKey.ShiftTab, true, true, false, true, true)]
        [InlineData(SessionKey.Escape, true, true, false, true, true)]
        [InlineData(SessionKey.Tab, false, true, false, false, false)]   // disabled (P-22)
        [InlineData(SessionKey.Escape, false, true, false, false, false)]
        public void TakesKey(SessionKey key, bool enabled, bool active, bool listOpen, bool ghost, bool expected)
        {
            Assert.Equal(expected, PlaceholderRules.TakesKey(key, enabled, active, listOpen, ghost));
        }

        [Fact]
        public void CaretInside_edges_count_and_final_point_counts()
        {
            var stops = new[] { R(10, 12), R(20, 20) };
            Assert.True(PlaceholderRules.CaretInside(10, stops, 30));
            Assert.True(PlaceholderRules.CaretInside(12, stops, 30));
            Assert.True(PlaceholderRules.CaretInside(20, stops, 30));
            Assert.True(PlaceholderRules.CaretInside(30, stops, 30));
            Assert.False(PlaceholderRules.CaretInside(13, stops, 30));
            Assert.False(PlaceholderRules.CaretInside(9, stops, 30));
            Assert.False(PlaceholderRules.CaretInside(31, null, 30));
        }

        [Theory]
        [InlineData("\r\n", "\n", "\r\n")]
        [InlineData("\n", "\r\n", "\n")]
        [InlineData("", "\n", "\n")]
        [InlineData("", "", "\r\n")]
        [InlineData(null, null, "\r\n")]
        [InlineData("\u2028", null, "\r\n")]
        public void LineBreak(string current, string previous, string expected)
        {
            Assert.Equal(expected, PlaceholderRules.LineBreak(current, previous));
        }

        [Fact]
        public void Normalized_plan_spans_follow_crlf()
        {
            const string text = "t\n(\n\ta\n)\nVALUES\n(\n\t0\n)";
            var plan = new InsertPlan(text, new[] { new PlaceholderSpan(text.LastIndexOf('0'), 1, "a") }, text.Length);
            var n = plan.NormalizeNewlines(PlaceholderRules.LineBreak("\r\n", null));
            PlaceholderSpan p = n.Placeholders[0];
            Assert.Equal("0", n.Text.Substring(p.Start, p.Length));
            Assert.Equal(n.Text.Length, n.CaretOffset);
        }
    }

    // SSMS-004: typed '*' with our list already open (e.g. the column list after "SELECT ").
    public class StarTriggerWithOpenListTests
    {
        [Fact]
        public void Star_with_open_list_and_unknown_context_restarts()
        {
            Assert.Equal(TriggerDecision.Restart, TriggerPolicy.Decide(TriggerKind.Typed, '*', sessionOpen: true, context: null));
        }

        [Fact]
        public void Star_with_open_list_disabled_is_none()
        {
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(TriggerKind.Typed, '*', sessionOpen: true, context: null, enabled: false));
        }

        [Fact]
        public void Restarted_star_session_starts_only_for_select_items()
        {
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.Decide(TriggerKind.Typed, '*', false, TriggerPolicyTests.Ctx("SELECT *|")));
            Assert.Equal(TriggerDecision.Dismiss, TriggerPolicy.Decide(TriggerKind.Typed, '*', false, TriggerPolicyTests.Ctx("SELECT a *|")));
        }
    }

    // HOST-004 finding 2: the StarExpansion row (FilterText "* (N columns)") must survive the list and refilter path.
    public class StarRefilterTests
    {
        [Fact]
        public void Star_list_has_the_expansion_row_visible()
        {
            using (var c = new CompletionController())
            {
                PresentedList withSource = c.Compute(new StringTextSource("SELECT * FROM dbo.Orders"), null, 8, SsmsIntelis.TestKit.Fixture.IntelisTest);
                Assert.Equal(CandidateKinds.StarExpansion, withSource.Context.Allowed);
                Assert.Single(withSource.Items);
                Assert.Equal(CompletionItemKind.StarExpansion, withSource.Items[0].Kind);
                Assert.True(withSource.Items[0].CommitTabOnly);
                Assert.StartsWith("* (", withSource.Items[0].DisplayText);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("*")]
        public void Refilter_keeps_the_star_row(string typed)
        {
            using (var c = new CompletionController())
            {
                PresentedList l = c.Compute(new StringTextSource("SELECT * FROM dbo.Orders"), null, 8, SsmsIntelis.TestKit.Fixture.IntelisTest);
                Assert.Single(l.Items);
                PresentedList r = c.Refilter(l, typed);
                Assert.Equal(new[] { l.Items[0].DisplayText }, r.Items.Select(i => i.DisplayText).ToArray());
                Assert.NotNull(r.Items[0].InsertText);
                Assert.DoesNotContain("*", r.Items[0].InsertText);
            }
        }
    }
}
