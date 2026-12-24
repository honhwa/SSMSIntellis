using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-12 with ExpandExec on (default): the PLAN P-12 EXEC variants must expand, or stay plain, exactly where E6 says.</summary>
    public class ExecAdversarialTests
    {
        // Fixture: dbo.uspGetOrders(@CustomerId int, @From date = default, @Count int OUTPUT)
        private const string GetOrdersPlan = "uspGetOrders @CustomerId = 0, @From = DEFAULT, @Count = @Count OUTPUT";

        private static void AssertNoProcedurePlan(string text)
        {
            CompletionResult r = CompletionAssert.Run(text);
            Assert.DoesNotContain(r.Items, i => i.Kind == CompletionItemKind.Procedure);
        }

        [Theory]
        [InlineData("EXEC |")]
        [InlineData("EXECUTE |")]
        [InlineData("EXEC @rc = |")]
        [InlineData("EXECUTE @rc = |")]
        [InlineData("exec |")]
        [InlineData("SELECT 1; EXEC |")]
        [InlineData("EXECUTE AS USER = 'u'; EXEC |")]
        [InlineData("EXEC |;")]
        [InlineData("EXEC | SELECT 1")]
        [InlineData("EXEC |\nGO")]
        [InlineData("EXEC |/* trailing comment */")]
        [InlineData("EXEC | -- trailing comment")]
        public void P12_proc_item_expands_with_params(string sqlWithCaret) =>
            Assert.Equal(GetOrdersPlan, Item(sqlWithCaret, "uspGetOrders").Plan?.Text);

        [Fact]
        public void P12_expanded_item_insert_text_equals_plan_text()
        {
            CompletionItem item = Item("EXEC |", "uspGetOrders");
            Assert.Equal(item.Plan.Text, item.InsertText);
        }

        [Fact]
        public void P12_placeholders_are_the_values_and_named_by_parameter()
        {
            InsertPlan p = Item("EXEC |", "uspGetOrders").Plan;
            Assert.Equal(new[] { "0", "DEFAULT", "@Count" }, p.Placeholders.Select(s => p.Text.Substring(s.Start, s.Length)).ToArray());
            Assert.Equal(new[] { "@CustomerId", "@From", "@Count" }, p.Placeholders.Select(s => s.Name).ToArray());
            Assert.Equal(p.Text.Length, p.CaretOffset);
        }

        [Fact]
        public void P12_output_keyword_is_outside_the_last_placeholder()
        {
            InsertPlan p = Item("EXEC |", "uspGetOrders").Plan;
            PlaceholderSpan last = p.Placeholders.Last();
            Assert.Equal(" OUTPUT", p.Text.Substring(last.End));
        }

        [Fact]
        public void P12_table_type_parameter_uses_null_default() =>
            Assert.Equal("uspAddOrder @CustomerId = 0, @Lines = NULL", Item("EXEC |", "uspAddOrder").Plan?.Text);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |")]
        [InlineData("EXEC dbo.uspGetOrders |")]
        [InlineData("EXECUTE dbo.uspGetOrders |")]
        [InlineData("EXEC @rc = dbo.uspGetOrders |")]
        [InlineData("EXEC dbo.uspAddOrder @CustomerId = 1, |")]
        [InlineData("EXEC dbo.uspGetOrders @From = '2020-01-01', |")]
        public void P12_argument_positions_have_no_procedure_expansion(string sqlWithCaret)
        {
            AssertNoProcedurePlan(sqlWithCaret);
            Assert.All(CompletionAssert.Run(sqlWithCaret).Items, i => Assert.Null(i.Plan));
        }

        [Theory]
        [InlineData("EXECUTE AS |")]
        [InlineData("EXECUTE AS USER = 'u'; SELECT * FROM |")]
        [InlineData("CREATE PROC p WITH EXECUTE AS OWNER AS SELECT * FROM |")]
        [InlineData("CREATE PROC p WITH EXECUTE AS CALLER AS SELECT * FROM |")]
        [InlineData("EXECUTE AS LOGIN = |")]
        public void P12_execute_as_is_never_a_proc_call(string sqlWithCaret) => AssertNoProcedurePlan(sqlWithCaret);

        [Fact]
        public void P12_execute_as_offers_no_procedure_names() =>
            CompletionAssert.DoesNotContain("EXECUTE AS |", "uspGetOrders", "uspAddOrder");

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'a, |b'")]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = '|'")]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = N'it''s |'")]
        public void P12_no_suggestions_inside_string_or_comment(string sqlWithCaret)
        {
            // The last case is a comment starting at the caret: nothing may be offered.
            CompletionAssert.Empty(sqlWithCaret);
        }

        [Fact]
        public void P12_expansion_off_gives_plain_text()
        {
            var o = new CompletionOptions { ExpandExec = false };
            CompletionItem item = Item("EXEC |", "uspGetOrders", null, o);
            Assert.Null(item.Plan);
            Assert.Equal("uspGetOrders", item.InsertText);
        }

        [Fact]
        public void P12_next_token_paren_gives_plain_text()
        {
            CompletionItem item = Item("EXEC |(", "uspGetOrders");
            Assert.Null(item.Plan);
        }

        [Fact]
        public void P12_next_token_word_gives_plain_text()
        {
            CompletionItem item = Item("EXEC | dbo.x", "uspGetOrders");
            Assert.Null(item.Plan);
        }

        [Fact]
        public void P12_system_procedure_expands_via_builtin_parameters()
        {
            // sys.sp_executesql is an extended procedure without catalog parameters, so use sys.sp_help(@objname nvarchar(776)).
            CompletionItem item = Item("EXEC sys.|", "sp_help");
            Assert.Equal("sp_help @objname = N''", item.Plan?.Text);
        }

        [Fact]
        public void P12_member_after_schema_expands_too()
        {
            CompletionItem item = Item("EXEC dbo.|", "uspGetOrders");
            Assert.Equal(GetOrdersPlan, item.Plan?.Text);
        }
    }
}
