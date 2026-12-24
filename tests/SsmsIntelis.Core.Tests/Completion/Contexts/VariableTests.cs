using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Contexts
{
    /// <summary>Variable candidates and visibility (P-11).</summary>
    public class VariableTests
    {
        [Theory]
        [InlineData("DECLARE @a int, @b varchar(10); SELECT @|", new[] { "@a", "@b", "@@ERROR", "@@ROWCOUNT" })]
        [InlineData("DECLARE @a int; SELECT @@R|", new[] { "@@ROWCOUNT" })]
        [InlineData("DECLARE @t TABLE (c int); SELECT @|", new[] { "@t" })]
        [InlineData("CREATE PROC p @a int, @b date = NULL OUTPUT AS SELECT @|", new[] { "@a", "@b" })]
        [InlineData("CREATE FUNCTION f (@a int) RETURNS int AS BEGIN RETURN @| END", new[] { "@a" })]
        [InlineData("DECLARE @id int; SELECT * FROM dbo.Orders WHERE OrderId = @|", new[] { "@id" })]
        [InlineData("DECLARE @alpha int, @beta int; SELECT @al|", new[] { "@alpha" })]
        [InlineData("DECLARE @Alpha int; SELECT @al|", new[] { "@Alpha" })]
        [InlineData("DECLARE @v int; EXEC dbo.uspGetOrders @CustomerId = @|", new[] { "@v" })]
        [InlineData("DECLARE @v int; INSERT INTO dbo.Orders (CustomerId) VALUES (@|", new[] { "@v" })]
        [InlineData("DECLARE @v int; PRINT @|", new[] { "@v" })]
        [InlineData("DECLARE @v int; SET @|", new[] { "@v" })]
        [InlineData("DECLARE @v int; SET @v = |", new[] { "@v" })]
        [InlineData("DECLARE @x int;\nSELECT 1;\nSELECT @|", new[] { "@x" })]
        [InlineData("DECLARE @x int; IF @| = 1 PRINT 1", new[] { "@x" })]
        [InlineData("DECLARE @v int; SELECT * FROM dbo.Orders WHERE |", new[] { "@v" })]
        public void Variable_contains(string text, string[] expected) => CompletionAssert.Contains(text, expected);

        [Theory]
        [InlineData("DECLARE @a int; SELECT @@R|", new[] { "@a" })]
        [InlineData("DECLARE @x int;\nGO\nSELECT @|", new[] { "@x" })]
        [InlineData("SELECT @|; DECLARE @late int", new[] { "@late" })]
        [InlineData("DECLARE @alpha int, @beta int; SELECT @al|", new[] { "@beta" })]
        [InlineData("CREATE TABLE #t (a int); SELECT @|", new[] { "#t", "a" })]
        [InlineData("DECLARE @a int; SELECT @|", new[] { "Orders", "OrderId" })]
        public void Variable_does_not_contain(string text, string[] unexpected) => CompletionAssert.DoesNotContain(text, unexpected);

        [Theory]
        [InlineData("DECLARE |")]
        [InlineData("DECLARE @n|")]
        public void Variable_name_definition_is_empty(string text) => CompletionAssert.Empty(text);

        [Fact]
        public void Variable_variables_rank_before_system_variables() => CompletionAssert.Order("DECLARE @a int; SELECT @|", "@a", "@@ERROR");
    }
}
