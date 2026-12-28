using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>Owner report 2026-12-28: alias.column lists went empty in a dotted-bracket-name query.</summary>
    public class OwnerRepro20261228Tests
    {
        private static InMemorySchemaCatalog Cat()
        {
            var c = new InMemorySchemaCatalog("OwnerDb");
            int i = c.AddObject("Approved", "Item", ObjectKinds.Table);
            c.AddColumn(i, "ID", "int"); c.AddColumn(i, "RequestNumber", "nvarchar");
            int pgi = c.AddObject("Approved", "PaymentGroup.Item", ObjectKinds.Table);
            c.AddColumn(pgi, "ID", "int"); c.AddColumn(pgi, "ItemID", "int"); c.AddColumn(pgi, "PaymentGroupId", "int");
            int pgil = c.AddObject("Approved", "PaymentGroup.Item.Line", ObjectKinds.Table);
            c.AddColumn(pgil, "ID", "int"); c.AddColumn(pgil, "PaymentGroupItemID", "int");
            int m = c.AddObject("MiddleLayer", "PaymentGroup.Item", ObjectKinds.Table);
            c.AddColumn(m, "ID", "int"); c.AddColumn(m, "ItemLineID", "int");
            int a = c.AddObject("Finances", "Accounting", ObjectKinds.Table);
            c.AddColumn(a, "ID", "int"); c.AddColumn(a, "PaymentItemID", "int"); c.AddColumn(a, "FinalPaymentDate", "date");
            return c;
        }

        private const string Q =
            "SELECT DISTINCT CONVERT(INT, {0}) FROM Approved.Item I \n" +
            "JOIN Approved.[PaymentGroup.Item] PGI ON I.ID = PGI.ItemID\n" +
            "JOIN Approved.[PaymentGroup.Item.Line] PGIL ON PGI.ID = PGIL.PaymentGroupItemID\n" +
            "JOIN MiddleLayer.[PaymentGroup.Item] PGI1 ON PGIL.ID = PGI1.ItemLineID\n" +
            "JOIN Finances.Accounting A ON PGI1.ID = A.PaymentItemID\n" +
            "WHERE {1}";

        private static string[] Names(string text) =>
            CompletionAssert.Run(text, Cat(), null).Items.Select(x => x.DisplayText).ToArray();

        [Theory]
        [InlineData("I.Re|", "1=1", "RequestNumber")]
        [InlineData("I.RequestNumber", "A.Fin|", "FinalPaymentDate")]
        [InlineData("PGI.Pay|", "1=1", "PaymentGroupId")]
        [InlineData("I.RequestNumber", "PGI1.Item|", "ItemLineID")]
        public void Alias_members(string sel, string where, string expected)
        {
            string[] n = Names(string.Format(Q, sel, where));
            Assert.True(n.Contains(expected), string.Join(",", n.Take(30)));
        }

        [Theory]
        [InlineData("USE OwnerDb\nGO\n")]
        [InlineData("DECLARE @d date = GETDATE();\n")]
        [InlineData("SELECT * FROM Approved.Item WHERE ID IN (1,2\n")]
        [InlineData("SELECT TOP 10 * FROM Approved.Item\n\n")]
        [InlineData("SELECT * FROM Approved.Item x WHERE x.ID = 1\n-- note: it's here\n")]
        [InlineData("/* old\nSELECT 1\n*/\n")]
        [InlineData("SELECT 'abc' AS [x]\n")]
        [InlineData("SELECT * FROM OtherDb.dbo.Something s\n")]
        [InlineData("BEGIN TRAN\n")]
        [InlineData("IF 1=1\nBEGIN\n")]
        [InlineData(";WITH c AS (SELECT 1 AS x)\n")]
        [InlineData("SELECT CASE WHEN 1=1 THEN 1\n")]
        [InlineData("SELECT * FROM Approved.Item I\nJOIN Approved.[PaymentGroup.Item] PGI ON I.ID = PGI.ItemID\n")]
        [InlineData("CREATE PROCEDURE dbo.p @a int AS\nBEGIN\nSET NOCOUNT ON;\n")]
        [InlineData("ALTER PROCEDURE Approved.p\n@a int,\n@b nvarchar(10) = N'x'\nAS\nBEGIN\n")]
        [InlineData("INSERT INTO #t (x)\n")]
        [InlineData("DECLARE @t TABLE (x int)\nINSERT INTO @t\n")]
        [InlineData("SELECT 1 AS x\nUNION ALL\n")]
        [InlineData("IF OBJECT_ID('tempdb..#t') IS NOT NULL DROP TABLE #t\n")]
        [InlineData("SELECT x INTO #t FROM (SELECT 1 x) q\n")]
        [InlineData("EXEC dbo.p @a = 1\n")]
        [InlineData("SELECT N'it''s' AS a\n")]
        [InlineData("SELECT * FROM [Approved].[Item] WHERE [ID] = 1\n")]
        [InlineData("--SELECT * FROM x WHERE a = '\n")]
        [InlineData("SELECT * FROM x WHERE a LIKE '%[%'\n")]
        public void Alias_members_after_prefix(string prefix)
        {
            string[] n = Names(prefix + string.Format(Q, "I.Re|", "1=1"));
            Assert.True(n.Contains("RequestNumber"), string.Join(",", n.Take(30)));
        }

        [Fact]
        public void Schema_members_in_from()
        {
            string[] n = Names("SELECT * FROM Finances.Acc|");
            Assert.True(n.Contains("Accounting"), string.Join(",", n.Take(30)));
        }
    }
}
