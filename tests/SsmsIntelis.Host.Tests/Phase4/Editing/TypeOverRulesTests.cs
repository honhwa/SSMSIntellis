using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Host.Tests.Policy;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Editing
{
    // SSMS-004 decision 2026-12-23: zero-parameter functions open no list; type-over of our auto-inserted ")".
    public class TypeOverRulesTests
    {
        private static InsertPlan Inside(string name) => new InsertPlan(name + "()", null, name.Length + 1);
        private static InsertPlan After(string name) => new InsertPlan(name + "()", null, name.Length + 2);

        [Fact]
        public void AutoClose_tracked_for_function_with_caret_inside()
        {
            Assert.Equal(6, TypeOverRules.AutoCloseOffset(CompletionItemKind.AggregateFunction, Inside("COUNT")));
            Assert.Equal(7, TypeOverRules.AutoCloseOffset(CompletionItemKind.ScalarFunction, Inside("ISNULL")));
            Assert.Equal(9, TypeOverRules.AutoCloseOffset(CompletionItemKind.TableFunction, Inside("fnOrders")));
        }

        [Fact]
        public void AutoClose_not_tracked_when_caret_after_or_not_a_function()
        {
            Assert.Equal(-1, TypeOverRules.AutoCloseOffset(CompletionItemKind.ScalarFunction, After("GETDATE")));
            Assert.Equal(-1, TypeOverRules.AutoCloseOffset(CompletionItemKind.ScalarFunction, null));
            Assert.Equal(-1, TypeOverRules.AutoCloseOffset(CompletionItemKind.Snippet, Inside("x")));
            Assert.Equal(-1, TypeOverRules.AutoCloseOffset(CompletionItemKind.Table, new InsertPlan("t (a) VALUES (0)", new[] { new PlaceholderSpan(14, 1, "a") }, 16)));
        }

        // "COUNT(|)": inner start 6, ")" at 6.
        [Theory]
        [InlineData(')', 6, 6, 6, 1, ')', true)]     // right after commit
        [InlineData(')', 9, 6, 9, 1, ')', true)]     // "COUNT(abc|)": args typed inside, span tracked
        [InlineData('x', 6, 6, 6, 1, ')', false)]    // other char inserts
        [InlineData(')', 5, 6, 9, 1, ')', false)]    // caret not before the ")"
        [InlineData(')', 7, 6, 9, 1, ')', false)]
        [InlineData(')', 6, 6, 6, 0, ')', false)]    // ")" deleted: tracked span gone
        [InlineData(')', 6, 6, 6, 1, ']', false)]    // text changed
        [InlineData(')', 6, 6, 6, 2, ')', false)]    // something typed into the span
        public void TypeOver(char typed, int caret, int inner, int close, int len, char ch, bool expected)
        {
            Assert.Equal(expected, TypeOverRules.TypeOver(typed, caret, inner, close, len, ch));
        }

        [Fact]
        public void KeepTracking_stops_when_caret_leaves_the_parentheses()
        {
            Assert.True(TypeOverRules.KeepTracking(8, 6, 9, 1, ')'));
            Assert.False(TypeOverRules.KeepTracking(5, 6, 9, 1, ')'));
            Assert.False(TypeOverRules.KeepTracking(10, 6, 9, 1, ')'));
        }

        [Fact]
        public void Zero_arg_function_opens_no_list_after_commit()
        {
            var ctx = TriggerPolicyTests.Ctx("SELECT GETDATE()|");
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(ctx, CompletionItemKind.ScalarFunction, After("GETDATE")));
            // even where the context alone would start (column position)
            var col = TriggerPolicyTests.Ctx("SELECT * FROM dbo.Orders WHERE |");
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(col, CompletionItemKind.ScalarFunction, After("GETDATE")));
        }

        [Fact]
        public void Function_with_parameters_may_open_the_list()
        {
            var ctx = TriggerPolicyTests.Ctx("SELECT COUNT(|) FROM dbo.Orders");
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.DecideAfterCommit(ctx, CompletionItemKind.AggregateFunction, Inside("COUNT")));
        }

        [Fact]
        public void Snippet_ssf_still_opens_the_table_list_and_no_plan_never_does()
        {
            var ctx = TriggerPolicyTests.Ctx("SELECT * FROM |");
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.DecideAfterCommit(ctx, CompletionItemKind.Snippet, new InsertPlan("SELECT * FROM ", null, 14)));
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(ctx, CompletionItemKind.Snippet, null));
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(ctx, CompletionItemKind.Snippet, new InsertPlan("SELECT * FROM ", null, 14), enabled: false));
        }
    }
}
