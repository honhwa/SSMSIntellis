using System;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders2
{
    internal static class Expanders2Kit
    {
        public static CompletionOptions Opts(Action<CompletionOptions> configure)
        {
            var o = new CompletionOptions();
            configure(o);
            return o;
        }

        public static CompletionItem Item(string text, string display, CompletionOptions options = null, ISchemaCatalog catalog = null, CompletionItemKind? kind = null)
        {
            CompletionResult r = CompletionAssert.Run(text, catalog ?? Db(), options);
            CompletionItem item = r.Items.FirstOrDefault(i => i.DisplayText == display && (kind == null || i.Kind == kind.Value));
            Assert.True(item != null, "No item \"" + display + "\" for \"" + text + "\". Items: " + string.Join(", ", r.Items.Take(40).Select(i => i.DisplayText)));
            return item;
        }

        public static string Insert(string text, string display, CompletionOptions options = null, ISchemaCatalog catalog = null, CompletionItemKind? kind = null)
            => Item(text, display, options, catalog, kind).InsertText;

        public static string[] Stops(CompletionItem item)
        {
            Assert.NotNull(item.Plan);
            return item.Plan.Placeholders.Select(p => item.Plan.Text.Substring(p.Start, p.Length)).ToArray();
        }

        public static string[] StopNames(CompletionItem item) => item.Plan.Placeholders.Select(p => p.Name).ToArray();

        public static string[] JoinItems(string text, CompletionOptions options = null, ISchemaCatalog catalog = null)
            => CompletionAssert.Run(text, catalog ?? Db(), options).Items.Where(i => i.Kind == CompletionItemKind.JoinCondition).Select(i => i.InsertText).ToArray();

        public static CompletionItem Join(string text, string insert, CompletionOptions options = null, ISchemaCatalog catalog = null)
        {
            CompletionResult r = CompletionAssert.Run(text, catalog ?? Db(), options);
            CompletionItem item = r.Items.FirstOrDefault(i => i.Kind == CompletionItemKind.JoinCondition && i.InsertText == insert);
            Assert.True(item != null, "No join item \"" + insert + "\". Items: " + string.Join(" | ", r.Items.Where(i => i.Kind == CompletionItemKind.JoinCondition).Select(i => i.InsertText)));
            return item;
        }

        public static InMemorySchemaCatalog Db()
        {
            var c = new InMemorySchemaCatalog("Main");
            int t = c.AddObject("dbo", "T", ObjectKinds.Table);
            c.AddColumn(t, "Id", "int", ColumnFlags.Identity | ColumnFlags.PrimaryKey);
            c.AddColumn(t, "Name", "nvarchar(50)");
            c.AddColumn(t, "Qty", "int");
            c.AddColumn(t, "Ts", "timestamp", ColumnFlags.RowVersion);
            c.AddColumn(t, "Calc", "int", ColumnFlags.Computed);

            int w = c.AddObject("dbo", "Wide", ObjectKinds.Table);
            c.AddColumn(w, "Id", "int", ColumnFlags.Identity | ColumnFlags.PrimaryKey);
            c.AddColumn(w, "A", "int");
            c.AddColumn(w, "B", "nvarchar(10)");
            c.AddColumn(w, "C", "bit");
            c.AddColumn(w, "D", "uniqueidentifier");
            c.AddColumn(w, "E", "varbinary(8)");
            c.AddColumn(w, "F", "datetime2(3)");

            int ty = c.AddObject("dbo", "Typed", ObjectKinds.Table);
            string[] types = { "bigint", "decimal(18,2)", "money", "float", "nchar(3)", "sysname", "xml", "char(2)", "varchar(max)", "date", "datetimeoffset(7)", "binary(4)", "image", "sql_variant", "geography" };
            for (int i = 0; i < types.Length; i++) c.AddColumn(ty, "C" + i, types[i]);

            int ident = c.AddObject("dbo", "OnlyIdentity", ObjectKinds.Table);
            c.AddColumn(ident, "Id", "int", ColumnFlags.Identity);
            int hid = c.AddObject("dbo", "Special", ObjectKinds.Table);
            c.AddColumn(hid, "Keep", "int");
            c.AddColumn(hid, "Gen", "datetime2", ColumnFlags.GeneratedAlways);
            c.AddColumn(hid, "Hid", "int", ColumnFlags.Hidden);
            c.AddColumn(hid, "Graph", "nvarchar(100)", ColumnFlags.GraphInternal);
            int res = c.AddObject("dbo", "Reserved", ObjectKinds.Table);
            c.AddColumn(res, "Order", "int");
            c.AddColumn(res, "a b", "nvarchar(5)");

            int v = c.AddObject("dbo", "vT", ObjectKinds.View);
            c.AddColumn(v, "X", "int");
            c.AddColumn(v, "Y", "varchar(5)");
            int syn = c.AddObject("dbo", "synT", ObjectKinds.Synonym, t);

            int p = c.AddObject("dbo", "p", ObjectKinds.Procedure);
            c.AddParameter(p, "@a", "int");
            c.AddParameter(p, "@b", "nvarchar(10)", false, true);
            c.AddParameter(p, "@c", "int", true);
            int none = c.AddObject("dbo", "noargs", ObjectKinds.Procedure);
            int many = c.AddObject("dbo", "many", ObjectKinds.Procedure);
            c.AddParameter(many, "@p1", "int");
            c.AddParameter(many, "@p2", "uniqueidentifier");
            c.AddParameter(many, "@p3", "datetime");
            c.AddParameter(many, "@p4", "bit", false, true);
            c.AddParameter(many, "@p5", "varbinary(10)");
            c.AddParameter(many, "@p6", "varchar(10)", true);
            int four = c.AddObject("dbo", "four", ObjectKinds.Procedure);
            c.AddParameter(four, "@a", "int");
            c.AddParameter(four, "@b", "int");
            c.AddParameter(four, "@c", "int");
            c.AddParameter(four, "@d", "int");
            int five = c.AddObject("dbo", "five", ObjectKinds.Procedure);
            for (int i = 1; i <= 5; i++) c.AddParameter(five, "@v" + i, "int");
            int tvp = c.AddObject("dbo", "usesTvp", ObjectKinds.Procedure);
            c.AddParameter(tvp, "@rows", "dbo.MyType");
            int other = c.AddObject("Sales", "p", ObjectKinds.Procedure);
            c.AddParameter(other, "@z", "int");

            int cust = c.AddObject("dbo", "Customers", ObjectKinds.Table);
            c.AddColumn(cust, "Id", "int", ColumnFlags.PrimaryKey);
            c.AddColumn(cust, "Name", "nvarchar(50)");
            int ord = c.AddObject("dbo", "Orders", ObjectKinds.Table);
            c.AddColumn(ord, "Id", "int", ColumnFlags.PrimaryKey);
            c.AddColumn(ord, "CustomersId", "int");
            c.AddColumn(ord, "Total", "money");
            int items = c.AddObject("dbo", "OrderLines", ObjectKinds.Table);
            c.AddColumn(items, "LineId", "int", ColumnFlags.PrimaryKey);
            c.AddColumn(items, "Orders_Id", "int");
            c.AddColumn(items, "Qty", "int");
            return c;
        }
    }
}
