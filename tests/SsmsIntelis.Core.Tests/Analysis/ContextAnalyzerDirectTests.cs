using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Analysis
{
    /// <summary>context-analyzer.md section 9: every row with ContextIs + Allows, three text variants each.</summary>
    public class ContextAnalyzerDirectTests
    {
        private static void Check(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.True(kind == ctx.Kind, "Caret text \"" + text + "\": expected " + kind + " but was " + ctx.Kind);
            Assert.True((ctx.Allowed & must) == must, "Caret text \"" + text + "\": allowed " + ctx.Allowed + " lacks " + (must & ~ctx.Allowed));
            Assert.True((ctx.Allowed & mustNot) == CandidateKinds.None, "Caret text \"" + text + "\": allowed " + ctx.Allowed + " must not include " + (ctx.Allowed & mustNot));
        }

        [Theory]
        [InlineData("|", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Columns)]
        [InlineData("\n\n  |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Columns)]
        [InlineData("-- c\n|", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Columns)]
        public void Ctx_Row01_Start(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM |", ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas, CandidateKinds.Columns | CandidateKinds.Keywords)]
        [InlineData("select * from |", ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas, CandidateKinds.Columns | CandidateKinds.Keywords)]
        [InlineData("SELECT *\n  FROM\t  |", ContextKind.ObjectRef, CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Schemas, CandidateKinds.Columns | CandidateKinds.Keywords)]
        public void Ctx_Row02_From(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.|", ContextKind.Member, CandidateKinds.Tables | CandidateKinds.Views, CandidateKinds.Schemas)]
        [InlineData("select * from [dbo].|", ContextKind.Member, CandidateKinds.Tables | CandidateKinds.Views, CandidateKinds.Schemas)]
        [InlineData("SELECT * /* x */ FROM  DBO.|", ContextKind.Member, CandidateKinds.Tables | CandidateKinds.Views, CandidateKinds.Schemas)]
        public void Ctx_Row03_FromDbo(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM Ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select * from ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT *\nFROM  /*c*/ Ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row04_FromWord(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM [Ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select * from  [ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT *\n FROM\t[Ord|", ContextKind.ObjectRef, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row05_FromBracketWord(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("select * from [dbo].[Orders] as o inner join |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders o\n  LEFT  JOIN\n |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row06_Join(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |", ContextKind.JoinOn, CandidateKinds.JoinConditions | CandidateKinds.Columns, CandidateKinds.AggregateFunctions)]
        [InlineData("select * from dbo.orders as o join dbo.customers as c on |", ContextKind.JoinOn, CandidateKinds.JoinConditions | CandidateKinds.Columns, CandidateKinds.AggregateFunctions)]
        [InlineData("SELECT * FROM dbo.Orders o /*x*/ JOIN dbo.Customers c\n ON  |", ContextKind.JoinOn, CandidateKinds.JoinConditions | CandidateKinds.Columns, CandidateKinds.AggregateFunctions)]
        public void Ctx_Row07_JoinOn(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId AND |", ContextKind.JoinOn, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select * from dbo.orders as o join dbo.customers as c on o.customerid = c.customerid and |", ContextKind.JoinOn, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId\n  AND /* c */ |", ContextKind.JoinOn, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row08_JoinOnAnd(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT o.| FROM dbo.Orders o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select o.| from dbo.orders as o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT\n  o.| /*c*/ FROM [dbo].[Orders] o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row09_MemberAlias(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT | FROM dbo.Orders", ContextKind.ColumnRef, CandidateKinds.Columns | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions, CandidateKinds.Tables)]
        [InlineData("select | from dbo.orders", ContextKind.ColumnRef, CandidateKinds.Columns | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions, CandidateKinds.Tables)]
        [InlineData("SELECT\n\t| \nFROM [dbo].[Orders] AS o", ContextKind.ColumnRef, CandidateKinds.Columns | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions, CandidateKinds.Tables)]
        public void Ctx_Row10_SelectList(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders WHERE |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        [InlineData("select * from dbo.orders where |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        [InlineData("SELECT * FROM dbo.Orders o -- c\nWHERE  |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        public void Ctx_Row11_Where(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", ContextKind.GroupBy, CandidateKinds.GroupByAll | CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        [InlineData("select * from dbo.orders group by |", ContextKind.GroupBy, CandidateKinds.GroupByAll | CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        [InlineData("SELECT * FROM dbo.Orders\nGROUP  /*c*/ BY\n |", ContextKind.GroupBy, CandidateKinds.GroupByAll | CandidateKinds.Columns, CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)]
        public void Ctx_Row12_GroupBy(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status, |", ContextKind.GroupBy, CandidateKinds.Columns, CandidateKinds.GroupByAll)]
        [InlineData("select * from dbo.orders group by status, |", ContextKind.GroupBy, CandidateKinds.Columns, CandidateKinds.GroupByAll)]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY Status ,\n  |", ContextKind.GroupBy, CandidateKinds.Columns, CandidateKinds.GroupByAll)]
        public void Ctx_Row13_GroupByNext(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY Status HAVING |", ContextKind.ColumnRef, CandidateKinds.AggregateFunctions, CandidateKinds.WindowFunctions)]
        [InlineData("select status from dbo.orders group by status having |", ContextKind.ColumnRef, CandidateKinds.AggregateFunctions, CandidateKinds.WindowFunctions)]
        [InlineData("SELECT Status FROM dbo.Orders\nGROUP BY Status\nHAVING\t|", ContextKind.ColumnRef, CandidateKinds.AggregateFunctions, CandidateKinds.WindowFunctions)]
        public void Ctx_Row14_Having(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders ORDER BY |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select * from dbo.orders order by |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT * FROM [dbo].[Orders] o ORDER /* x */ BY  |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row15_OrderBy(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("select * from dbo.orders |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("SELECT * FROM [dbo].[Orders]\n  |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        public void Ctx_Row16_AfterSource(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("select * from dbo.orders as o |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders [o]  |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        public void Ctx_Row17_AfterAlias(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders AS |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select * from dbo.orders as |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders\n AS\t|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row18_AsAlias(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("UPDATE |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.TableFunctions)]
        [InlineData("update |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.TableFunctions)]
        [InlineData("\nUPDATE  /* c */ |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.TableFunctions)]
        public void Ctx_Row19_Update(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("UPDATE o SET o.| FROM dbo.Orders o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("update o set o.| from dbo.orders as o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("UPDATE o\n SET  o.|\nFROM [dbo].[Orders] o", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row20_UpdateSetMember(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("UPDATE dbo.Orders SET |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("update dbo.orders set |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("UPDATE [dbo].[Orders]\n  SET\t|", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row21_UpdateSet(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("DELETE FROM |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("delete from |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("DELETE\n  FROM /*c*/  |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row22_DeleteFrom(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("INSERT INTO |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("insert into |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("INSERT\n INTO\t|", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row23_InsertInto(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (|", ContextKind.InsertColumns, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("insert into dbo.orders (|", ContextKind.InsertColumns, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("INSERT INTO [dbo].[Orders]\n  (  |", ContextKind.InsertColumns, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row24_InsertCols(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, |", ContextKind.InsertColumns, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("insert into dbo.orders (customerid, |", ContextKind.InsertColumns, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("INSERT INTO dbo.Orders (\n  CustomerId ,\n  |", ContextKind.InsertColumns, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row25_InsertColsUsed(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("insert into dbo.orders (customerid) values (|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("INSERT INTO dbo.Orders (CustomerId)\nVALUES\n  (  |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row26_ValuesList(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (@|", ContextKind.Variable, CandidateKinds.Variables, CandidateKinds.None)]
        [InlineData("insert into dbo.orders (customerid) values (@|", ContextKind.Variable, CandidateKinds.Variables, CandidateKinds.None)]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES ( @|", ContextKind.Variable, CandidateKinds.Variables, CandidateKinds.None)]
        public void Ctx_Row27_ValuesVar(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXEC |", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.Tables)]
        [InlineData("exec |", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.Tables)]
        [InlineData("EXECUTE\n  |", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.Tables)]
        public void Ctx_Row28_ExecTarget(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXECUTE AS |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Procedures)]
        [InlineData("execute as |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Procedures)]
        [InlineData("EXECUTE\n AS\t|", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.Procedures)]
        public void Ctx_Row29_ExecAs(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXEC @rc = |", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.None)]
        [InlineData("exec @rc=|", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.None)]
        [InlineData("EXECUTE  @rc  =\n |", ContextKind.ExecTarget, CandidateKinds.Procedures, CandidateKinds.None)]
        public void Ctx_Row30_ExecRc(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        [InlineData("exec dbo.uspgetorders |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        [InlineData("EXEC [dbo].[uspGetOrders]\n  |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        public void Ctx_Row31_ExecArgs(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        [InlineData("exec dbo.uspgetorders @customerid = 'x' , |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        [InlineData("EXEC dbo.uspGetOrders\n @CustomerId = 'x',\n |", ContextKind.ExecArgs, CandidateKinds.Parameters, CandidateKinds.None)]
        public void Ctx_Row32_ExecArgsUsed(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = |", ContextKind.ExecArgs, CandidateKinds.Variables, CandidateKinds.Parameters)]
        [InlineData("exec dbo.uspgetorders @customerid=|", ContextKind.ExecArgs, CandidateKinds.Variables, CandidateKinds.Parameters)]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId =\n  |", ContextKind.ExecArgs, CandidateKinds.Variables, CandidateKinds.Parameters)]
        public void Ctx_Row33_ExecArgValue(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("DECLARE @x |", ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.TableTypes | CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("declare @x |", ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("DECLARE\n  @x\t|", ContextKind.DataType, CandidateKinds.DataTypes | CandidateKinds.Keywords, CandidateKinds.None)]
        public void Ctx_Row34_DeclareType(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT CAST(1 AS |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("select cast(1 as |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("SELECT CAST( 1\n AS  |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        public void Ctx_Row35_CastAs(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT CONVERT(|", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("select convert(|", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("SELECT  CONVERT (  |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        public void Ctx_Row36_Convert(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("CREATE TABLE #t (Id |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("create table #t (id |", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        [InlineData("CREATE TABLE #t (\n  Id\t|", ContextKind.DataType, CandidateKinds.DataTypes, CandidateKinds.None)]
        public void Ctx_Row37_TableDefType(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("CREATE TABLE #t (|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("create table #t (|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("CREATE TABLE #t (\n  |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row38_TableDefName(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("USE |", ContextKind.Database, CandidateKinds.Databases, CandidateKinds.None)]
        [InlineData("use |", ContextKind.Database, CandidateKinds.Databases, CandidateKinds.None)]
        [InlineData("\nUSE\t|", ContextKind.Database, CandidateKinds.Databases, CandidateKinds.None)]
        public void Ctx_Row39_Use(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT @|", ContextKind.Variable, CandidateKinds.Variables | CandidateKinds.SystemVariables, CandidateKinds.None)]
        [InlineData("select @|", ContextKind.Variable, CandidateKinds.Variables | CandidateKinds.SystemVariables, CandidateKinds.None)]
        [InlineData("SELECT\n  @|", ContextKind.Variable, CandidateKinds.Variables | CandidateKinds.SystemVariables, CandidateKinds.None)]
        public void Ctx_Row40_Variable(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT @@R|", ContextKind.Variable, CandidateKinds.SystemVariables, CandidateKinds.Variables)]
        [InlineData("select @@r|", ContextKind.Variable, CandidateKinds.SystemVariables, CandidateKinds.Variables)]
        [InlineData("SELECT\n  @@R|", ContextKind.Variable, CandidateKinds.SystemVariables, CandidateKinds.Variables)]
        public void Ctx_Row41_SysVar(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT 'abc|'", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select 'abc|'", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT\n  N'abc|'", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row42_InString(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT 1|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select 1|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT\n  12|", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row43_InNumber(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("-- SELECT |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT 1 -- SELECT |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("\n-- select |", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row44_InLineComment(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("/* /* | */ */", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("/* a /* b | */ c */", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT 1 /* /* | */ */", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row45_InBlockComment(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("USE $(Db|)", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("use $(Db|)", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("USE $(D|b)", ContextKind.None, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row46_InSqlCmd(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM (SELECT | FROM dbo.Orders) d", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select * from (select | from dbo.orders) as d", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT *\nFROM (\n  SELECT  |\n  FROM dbo.Orders\n) d", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row47_Derived(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = |)", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select * from dbo.orders as o where exists (select 1 from dbo.orderlines as l where l.orderid = |)", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders o\nWHERE EXISTS (\n  SELECT 1 FROM dbo.OrderLines l\n  WHERE l.OrderId =\n  |)", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row48_Correlated(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT ROW_NUMBER() OVER (PARTITION BY |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.WindowFunctions)]
        [InlineData("select row_number() over (partition by |", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.WindowFunctions)]
        [InlineData("SELECT ROW_NUMBER() OVER (\n  PARTITION  BY\t|", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.WindowFunctions)]
        public void Ctx_Row49_Over(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT dbo.|", ContextKind.Member, CandidateKinds.ScalarFunctions, CandidateKinds.None)]
        [InlineData("select dbo.|", ContextKind.Member, CandidateKinds.ScalarFunctions, CandidateKinds.None)]
        [InlineData("SELECT\n  [dbo].|", ContextKind.Member, CandidateKinds.ScalarFunctions, CandidateKinds.None)]
        public void Ctx_Row50_DboFunc(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("IF |", ContextKind.ColumnRef, CandidateKinds.Variables | CandidateKinds.Keywords, CandidateKinds.Columns)]
        [InlineData("if |", ContextKind.ColumnRef, CandidateKinds.Variables | CandidateKinds.Keywords, CandidateKinds.Columns)]
        [InlineData("\nIF\t|", ContextKind.ColumnRef, CandidateKinds.Variables | CandidateKinds.Keywords, CandidateKinds.Columns)]
        public void Ctx_Row51_If(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SET NOCOUNT |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("set nocount |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("SET\n NOCOUNT\t|", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        public void Ctx_Row52_SetNocount(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("WITH c AS (SELECT 1 AS x) SELECT | FROM c", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("with c as (select 1 as x) select | from c", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("WITH c AS (\n  SELECT 1 AS x\n)\nSELECT  |\nFROM c", ContextKind.ColumnRef, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row53_Cte(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders CROSS APPLY |", ContextKind.ObjectRef, CandidateKinds.TableFunctions | CandidateKinds.RowsetFunctions, CandidateKinds.Tables)]
        [InlineData("select * from dbo.orders cross apply |", ContextKind.ObjectRef, CandidateKinds.TableFunctions | CandidateKinds.RowsetFunctions, CandidateKinds.Tables)]
        [InlineData("SELECT * FROM dbo.Orders\n CROSS  APPLY\t|", ContextKind.ObjectRef, CandidateKinds.TableFunctions | CandidateKinds.RowsetFunctions, CandidateKinds.Tables)]
        public void Ctx_Row54_CrossApply(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("MERGE dbo.Orders AS t USING |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("merge dbo.orders as t using |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("MERGE [dbo].[Orders] t\nUSING\n  |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row55_MergeUsing(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("DROP PROCEDURE |", ContextKind.ObjectRef, CandidateKinds.Procedures, CandidateKinds.Tables)]
        [InlineData("drop procedure |", ContextKind.ObjectRef, CandidateKinds.Procedures, CandidateKinds.Tables)]
        [InlineData("DROP\n PROCEDURE\t|", ContextKind.ObjectRef, CandidateKinds.Procedures, CandidateKinds.Tables)]
        public void Ctx_Row56_DropProc(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("TRUNCATE TABLE |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.Views)]
        [InlineData("truncate table |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.Views)]
        [InlineData("TRUNCATE\n TABLE  |", ContextKind.ObjectRef, CandidateKinds.Tables, CandidateKinds.Views)]
        public void Ctx_Row57_TruncateTable(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.| ", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("select * from dbo.orders as o join dbo.customers as c on c.customerid = o.| ", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c\n ON c.CustomerId =\n  o.|\n", ContextKind.Member, CandidateKinds.Columns, CandidateKinds.None)]
        public void Ctx_Row58_OnRight(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT a FROM t WHERE a = 1 |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("select a from t where a = 1 |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        [InlineData("SELECT a FROM t\nWHERE a = 1\n  |", ContextKind.Keyword, CandidateKinds.Keywords, CandidateKinds.None)]
        public void Ctx_Row59_WhereOperand(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM Sales.|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("select * from sales.|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("SELECT * FROM [Sales].|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row60_Schema(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM IntelisTest.dbo.|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("select * from intelistest.dbo.|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("SELECT * FROM [IntelisTest].[dbo].|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row61_DbSchema(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM IntelisTest..|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("select * from intelistest..|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        [InlineData("SELECT * FROM [IntelisTest]..|", ContextKind.Member, CandidateKinds.Tables, CandidateKinds.None)]
        public void Ctx_Row62_DbDefault(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        [Theory]
        [InlineData("SELECT * FROM [dbo].[Ord|", ContextKind.Member, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("select * from [dbo].[ord|", ContextKind.Member, CandidateKinds.None, CandidateKinds.None)]
        [InlineData("SELECT *\nFROM  [dbo] . [Ord|", ContextKind.Member, CandidateKinds.None, CandidateKinds.None)]
        public void Ctx_Row63_BracketQual(string text, ContextKind kind, CandidateKinds must, CandidateKinds mustNot) => Check(text, kind, must, mustNot);

        // Filter / ReplaceSpan / FilterIsBracketed / Qualifier checks named by the rows.
        [Theory]
        [InlineData("SELECT * FROM Ord|", "Ord", "Ord", false)]
        [InlineData("select * from ord|", "ord", "ord", false)]
        [InlineData("SELECT * FROM [Ord|", "Ord", "[Ord", true)]
        [InlineData("select * from [ord|", "ord", "[ord", true)]
        [InlineData("SELECT * FROM [dbo].[Ord|", "Ord", "[Ord", true)]
        [InlineData("SELECT * FROM [dbo].Ord|", "Ord", "Ord", false)]
        [InlineData("SELECT * FROM |", "", "", false)]
        [InlineData("SELECT * FROM dbo.|", "", "", false)]
        [InlineData("SELECT * FR|", "FR", "FR", false)]
        [InlineData("SELECT @Cu|", "@Cu", "@Cu", false)]
        [InlineData("SELECT @|", "@", "@", false)]
        [InlineData("SELECT @@R|", "@@R", "@@R", false)]
        [InlineData("SELECT * FROM Ord|ers", "Ord", "Orders", false)]
        [InlineData("SELECT o.Ord| FROM dbo.Orders o", "Ord", "Ord", false)]
        [InlineData("SELECT * FROM [Ord]]x|", "Ord]x", "[Ord]]x", true)]
        [InlineData("SELECT * FROM dbo.Ord|  ", "Ord", "Ord", false)]
        public void Ctx_Word_filter_and_replace_span(string text, string filter, string replaced, bool bracketed)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.Equal(filter, ctx.Filter);
            Assert.Equal(bracketed, ctx.FilterIsBracketed);
            var (plain, _) = CaretText.Parse(text);
            Assert.Equal(replaced, plain.Substring(ctx.ReplaceSpan.Start, ctx.ReplaceSpan.Length));
        }

        [Theory]
        [InlineData("SELECT * FROM dbo.|", "dbo")]
        [InlineData("SELECT * FROM [dbo].[Ord|", "dbo")]
        [InlineData("SELECT * FROM Sales.Reg|", "Sales")]
        [InlineData("SELECT * FROM IntelisTest.dbo.|", "IntelisTest,dbo")]
        [InlineData("SELECT * FROM IntelisTest..|", "IntelisTest,")]
        [InlineData("SELECT * FROM [My]]Db].dbo.|", "My]Db,dbo")]
        [InlineData("SELECT o.| FROM dbo.Orders o", "o")]
        [InlineData("SELECT x.y| FROM dbo.Orders o", "x")]
        public void Ctx_Qualifier_parts(string text, string expectedCommaJoined)
        {
            var q = DirectAnalyze.Run(text).Qualifier;
            Assert.NotNull(q);
            Assert.Equal(expectedCommaJoined, string.Join(",", q.Parts));
        }

        [Theory]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT * FROM Ord|")]
        [InlineData("SELECT |")]
        public void Ctx_Qualifier_null_without_dot(string text)
            => Assert.Null(DirectAnalyze.Run(text).Qualifier);

        [Theory]
        [InlineData("INSERT INTO dbo.Orders (|", "dbo.Orders", "")]
        [InlineData("insert into dbo.orders (|", "dbo.orders", "")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, |", "dbo.Orders", "CustomerId")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status, |", "dbo.Orders", "CustomerId,Status")]
        public void Ctx_InsertColumns_target_and_used_names(string text, string target, string used)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.InsertColumns, ctx.Kind);
            Assert.NotNull(ctx.TargetObject);
            Assert.Equal(target, string.Join(".", ctx.TargetObject.Parts));
            Assert.Equal(used, string.Join(",", ctx.UsedNames));
        }

        [Theory]
        [InlineData("EXEC dbo.uspGetOrders |", "dbo.uspGetOrders", "")]
        [InlineData("exec dbo.uspGetOrders |", "dbo.uspGetOrders", "")]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', |", "dbo.uspGetOrders", "@CustomerId")]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 'x', @From = '2020-01-01', |", "dbo.uspGetOrders", "@CustomerId,@From")]
        public void Ctx_ExecArgs_target_and_used_names(string text, string target, string used)
        {
            var ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ExecArgs, ctx.Kind);
            Assert.NotNull(ctx.TargetObject);
            Assert.Equal(target, string.Join(".", ctx.TargetObject.Parts));
            Assert.Equal(used, string.Join(",", ctx.UsedNames));
        }

        [Theory]
        [InlineData("SELECT ROW_NUMBER() OVER (PARTITION BY |", ClauseKind.Over)]
        [InlineData("IF |", ClauseKind.Condition)]
        [InlineData("SELECT * FROM dbo.Orders WHERE |", ClauseKind.Where)]
        [InlineData("SELECT * FROM dbo.Orders ORDER BY |", ClauseKind.OrderBy)]
        [InlineData("SELECT * FROM dbo.Orders GROUP BY |", ClauseKind.GroupBy)]
        public void Ctx_Clause_is(string text, ClauseKind clause)
            => Assert.Equal(clause, DirectAnalyze.Run(text).Clause);

    }

    /// <summary>Runs only the context analyzer (CompletionEngine.Analyze) at the caret marker.</summary>
    internal static class DirectAnalyze
    {
        public static CompletionContext Run(string textWithCaret)
        {
            var (text, caret) = CaretText.Parse(textWithCaret);
            Exception error = null;
            var options = new CompletionOptions { ErrorSink = ex => error = ex };
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                var ctx = CompletionEngine.Analyze(doc, caret, options);
                if (error != null) throw new Xunit.Sdk.XunitException("Intelis engine error for \"" + textWithCaret + "\": " + error);
                return ctx;
            }
        }
    }
}
