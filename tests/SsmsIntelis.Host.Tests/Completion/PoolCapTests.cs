using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Host.Tests.Completion
{
    // Owner report 2026-12-24: list opened after "JOIN " in a 1300+ object database; typing a database name never showed it.
    public class PoolCapTests
    {
        private static InMemorySchemaCatalog Big()
        {
            var c = new InMemorySchemaCatalog("AgricultureFinances");
            for (int i = 0; i < 1400; i++) c.AddObject("Approved", "Table" + i, ObjectKinds.Table);
            c.AddDatabase("AgricultureFinances");
            c.AddDatabase("AgricultureSubsidy");
            return c;
        }

        [Fact]
        public void Capped_list_asks_for_recompute_and_recompute_finds_database()
        {
            const string text = "SELECT * FROM Approved.Table1 I\r\nINNER JOIN ";
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource(text), null, text.Length, Big());
                Assert.True(list.Capped);
                Assert.False(CompletionController.NeedsRecompute(list, ""));
                Assert.True(CompletionController.NeedsRecompute(list, "Agriculture"));
                Assert.True(CompletionController.NeedsRecompute(c.Refilter(list, "A"), "Agriculture")); // refilter keeps the flag

                string typed = text + "Agriculture";
                var fresh = c.Compute(new StringTextSource(typed), null, typed.Length, Big());
                Assert.Contains(fresh.Items, i => i.DisplayText == "AgricultureSubsidy");
            }
        }

        [Fact]
        public void Small_list_is_not_capped()
        {
            var cat = new InMemorySchemaCatalog("Db");
            cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            const string text = "SELECT * FROM ";
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource(text), null, text.Length, cat);
                Assert.False(list.Capped);
                Assert.False(CompletionController.NeedsRecompute(list, "Ord"));
            }
        }

        [Fact]
        public void Backspace_below_the_computed_filter_asks_for_recompute()
        {
            const string text = "SELECT * FROM Approved.Table1 I\r\nINNER JOIN AgricultureT";
            using (var c = new CompletionController())
            {
                var list = c.Compute(new StringTextSource(text), null, text.Length, Big());
                Assert.False(list.Capped);
                Assert.Equal("AgricultureT", list.Computed);
                Assert.False(CompletionController.NeedsRecompute(list, "AgricultureTe"));   // extends: refilter is enough
                Assert.True(CompletionController.NeedsRecompute(list, "Agr"));             // shorter: pool lacks AgricultureSubsidy
                Assert.True(CompletionController.NeedsRecompute(c.Refilter(list, "AgricultureTe"), "Agr")); // Computed survives refilter
                Assert.False(CompletionController.NeedsRecompute(list, ""));               // word deleted: no restart
                Assert.False(CompletionController.NeedsRecompute(list, "[AgricultureTe")); // bracket in span text is ignored
            }
        }
    }
}
