using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.CrossDb
{
    // Owner report 2026-12-24: typing a database name after JOIN did not list the database.
    public class DatabaseNameListTests
    {
        private static InMemorySchemaCatalog Cat()
        {
            var c = new InMemorySchemaCatalog("AgricultureFinances");
            int item = c.AddObject("Approved", "Item", ObjectKinds.Table);
            c.AddColumn(item, "ID", "int");
            for (int i = 0; i < 300; i++) c.AddObject("ABB", "T" + i, ObjectKinds.Table);
            c.AddObject("dbo", "sysdiagrams", ObjectKinds.Table);
            c.AddDatabase("AgricultureFinances");
            c.AddDatabase("AgricultureSubsidy");
            c.AddDatabase("master");
            return c;
        }

        [Theory]
        [InlineData("SELECT * FROM Approved.Item I\r\nINNER JOIN AgricultureSubsidy|")]
        [InlineData("SELECT * FROM Approved.Item I\r\nINNER JOIN Agri|")]
        [InlineData("SELECT * FROM Approved.Item I\r\nINNER JOIN A|")]
        [InlineData("SELECT * FROM AgricultureSub|")]
        public void Database_name_is_listed_after_from_and_join(string text)
        {
            var r = CompletionAssert.Run(text, Cat());
            string all = string.Join(", ", r.Items.Take(12).Select(i => i.DisplayText + ":" + i.Kind));
            Assert.True(r.Items.Any(i => i.DisplayText == "AgricultureSubsidy" && i.Kind == CompletionItemKind.Database), all);
        }
    }
}
