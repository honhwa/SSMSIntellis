using System.Collections.Generic;
using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Snapshot
{
    public class ContractParityTests
    {
        public static IEnumerable<object[]> Specs() => new[]
        {
            "SELECT * FROM |", "SELECT * FROM dbo.|", "SELECT * FROM Sales.|", "SELECT | FROM dbo.Customers",
            "SELECT c.| FROM dbo.Customers c", "SELECT c.|, o.OrderId FROM dbo.Customers c JOIN dbo.Orders o ON c.CustomerId = o.CustomerId",
            "SELECT * FROM dbo.Customers c JOIN dbo.Orders o ON |", "SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON o.|",
            "EXEC |", "EXEC dbo.|", "EXEC dbo.uspGetOrders |", "USE |", "SELECT * FROM Cust c WHERE c.|",
            "SELECT * FROM IntelisTest.dbo.|", "SELECT * FROM master.|", "INSERT INTO dbo.Customers (|", "UPDATE dbo.Orders SET |",
            "SELECT * FROM dbo.fnOrdersByCustomer(1) f WHERE f.|", "SELECT * FROM hr.Employees e JOIN hr.Employees m ON |",
            "SELECT * FROM dbo.Stra|", "DELETE FROM dbo.Orders WHERE |", "SELECT * FROM dbo.vCustomerOrders v WHERE v.|",
        }.Select(s => new object[] { s });

        [Theory]
        [MemberData(nameof(Specs))]
        public void Engine_results_identical_for_InMemory_and_Snapshot(string spec)
        {
            var (text, caret) = CaretText.Parse(spec);
            var mem = Fixture.IntelisTest;
            var snap = CatalogCopy.ToSnapshot(mem);
            var a = Run(text, caret, mem);
            var b = Run(text, caret, snap);
            Assert.Equal(a, b);
            if (spec.EndsWith("dbo.|", System.StringComparison.Ordinal)) Assert.NotEmpty(a);
        }

        private static List<string> Run(string text, int caret, SsmsIntelis.Core.Catalog.ISchemaCatalog cat)
        {
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                var r = CompletionEngine.GetCompletions(doc, caret, cat, new CompletionOptions());
                return r.Items.Select(i => i.DisplayText + "|" + i.InsertText + "|" + i.Kind + "|" + i.Detail + "|" + i.Score).ToList();
            }
        }
    }
}
