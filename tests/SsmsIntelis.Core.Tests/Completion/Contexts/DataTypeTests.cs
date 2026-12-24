using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Data type positions.</summary>
    public class DataTypeTests
    {
        [Theory]
        [InlineData("DECLARE @x |", new[] { "int", "nvarchar", "datetime2", "varchar", "bigint", "uniqueidentifier", "TABLE", "CURSOR", "OrderIdList" })]
        [InlineData("declare @x |", new[] { "int", "TABLE", "CURSOR" })]
        [InlineData("DECLARE @a int, @b |", new[] { "int", "varchar" })]
        [InlineData("DECLARE @x var|", new[] { "varchar", "varbinary" })]
        [InlineData("DECLARE @x dat|", new[] { "date", "datetime2", "datetime" })]
        [InlineData("SELECT CAST(1 AS |", new[] { "int", "varchar", "bigint", "decimal" })]
        [InlineData("select cast(1 as |", new[] { "int", "varchar" })]
        [InlineData("SELECT TRY_CAST(1 AS |", new[] { "int", "nvarchar" })]
        [InlineData("SELECT CONVERT(|", new[] { "int", "varchar", "date" })]
        [InlineData("SELECT TRY_CONVERT(|", new[] { "int", "datetime2" })]
        [InlineData("CREATE TABLE #t (Id |", new[] { "int", "nvarchar", "money" })]
        [InlineData("CREATE TABLE #t (Id int, Name |", new[] { "nvarchar", "date" })]
        [InlineData("CREATE FUNCTION f() RETURNS |", new[] { "int", "TABLE" })]
        [InlineData("CREATE PROC p @a |", new[] { "int", "OrderIdList" })]
        [InlineData("DECLARE @t TABLE (c |", new[] { "int", "varchar" })]
        public void DataType_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("DECLARE @x |", new[] { "Orders", "OrderId", "SELECT" })]
        [InlineData("DECLARE @x var|", new[] { "int" })]
        [InlineData("SELECT CAST(1 AS int|", new[] { "varchar" })]
        [InlineData("SELECT CONVERT(|", new[] { "Orders", "OrderId" })]
        [InlineData("CREATE TABLE #t (Id |", new[] { "Orders", "Customers" })]
        public void DataType_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Fact]
        public void DataType_datatypes_rank_before_keywords() => CompletionAssert.Order("DECLARE @x |", "int", "TABLE");
    }
}
