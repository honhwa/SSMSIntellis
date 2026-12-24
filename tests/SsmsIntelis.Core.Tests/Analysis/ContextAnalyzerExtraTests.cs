using System;
using System.Diagnostics;
using System.IO;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Analysis
{
    /// <summary>CORE-005 edge cases and the D-020 rules, checked on CompletionEngine.Analyze alone.</summary>
    public class ContextAnalyzerExtraTests
    {
        [Theory]
        [InlineData("SELECT 'a'|")]
        [InlineData("SELECT N'a'|")]
        [InlineData("SELECT 'it''s |'")]
        [InlineData("SELECT N'unterminated |")]
        [InlineData(":setvar X |")]
        [InlineData("/* /* x */ |")]
        [InlineData("SELECT * FROM /* a /* b */ |")]
        [InlineData("DECLARE |")]
        [InlineData("DECLARE @n|")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId, Status) VALUES (1, 2, |")]
        [InlineData("INSERT INTO dbo.Orders (CustomerId) VALUES (1), (|")]
        [InlineData("INSERT dbo.Orders (CustomerId) VALUES (|")]
        [InlineData("SELECT a AS |")]
        [InlineData("WITH |")]
        [InlineData("CREATE TABLE |")]
        [InlineData("SELECT a INTO |")]
        [InlineData("CREATE TABLE #t (Id int, |")]
        [InlineData("SELECT * FROM dbo.Orders WITH (|")]
        public void None_contexts(string text) => Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);

        [Theory]
        [InlineData("SELECT 'a' |", ContextKind.Keyword)]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status IN (|", ContextKind.ColumnRef)]
        [InlineData("SELECT * FROM dbo.Orders WHERE Status IN (SELECT | FROM dbo.Customers)", ContextKind.ColumnRef)]
        [InlineData("SELECT * FROM /* /* x */ */ |", ContextKind.ObjectRef)]
        [InlineData("EXEC dbo.uspGetOrders /* /* x */ */ |", ContextKind.ExecArgs)]
        [InlineData("EXEC dbo.uspGetOrders @CustomerId = 1 |", ContextKind.Keyword)]
        [InlineData("DECLARE @x int, @y |", ContextKind.DataType)]
        [InlineData("DECLARE @x int = |", ContextKind.ColumnRef)]
        [InlineData("DECLARE @t TABLE (a int, b |", ContextKind.DataType)]
        [InlineData("SELECT TOP 10 |", ContextKind.ColumnRef)]
        [InlineData("SELECT 1; |", ContextKind.Keyword)]
        [InlineData("SELECT * FROM @t|", ContextKind.ObjectRef)]
        [InlineData("SELECT a FROM t WHERE a IN (SELECT b FROM u WHERE |", ContextKind.ColumnRef)]
        [InlineData("SELECT CASE WHEN a = 1 THEN 2 |", ContextKind.Keyword)]
        [InlineData("CREATE PROC dbo.p @a int, @b |", ContextKind.DataType)]
        [InlineData("CREATE FUNCTION dbo.f (@a |", ContextKind.DataType)]
        [InlineData("DROP TABLE IF EXISTS |", ContextKind.ObjectRef)]
        [InlineData("DROP TABLE a, |", ContextKind.ObjectRef)]
        [InlineData("SELECT * FROM dbo.Orders o CROSS APPLY dbo.fn(o.OrderId) f WHERE |", ContextKind.ColumnRef)]
        [InlineData("SELECT * FROM dbo.Orders o, |", ContextKind.ObjectRef)]
        [InlineData("SELECT x INTO #r FROM dbo.Orders WHERE |", ContextKind.ColumnRef)]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.a = s.a WHEN MATCHED AND |", ContextKind.ColumnRef)]
        [InlineData("MERGE dbo.Orders AS t USING dbo.Customers AS s ON t.a = s.a WHEN MATCHED THEN UPDATE SET |", ContextKind.ColumnRef)]
        [InlineData("INSERT INTO dbo.Orders EXEC |", ContextKind.ExecTarget)]
        [InlineData("SELECT * FROM dbo.Orders FOR XML PATH('x'), |", ContextKind.None)]
        [InlineData("SELECT o.OrderId FROM dbo.Orders o ORDER BY o.|", ContextKind.Member)]
        [InlineData("SELECT * FROM dbo.Orders WHERE a = 1 GROUP BY |", ContextKind.GroupBy)]
        [InlineData("SELECT SUM(|", ContextKind.ColumnRef)]
        [InlineData("SELECT ISNULL(a, |", ContextKind.ColumnRef)]
        [InlineData("SELECT CAST(a AS varchar(|", ContextKind.None)]
        public void Kinds(string text, ContextKind kind) => Assert.Equal(kind, DirectAnalyze.Run(text).Kind);

        [Fact]
        public void TopParen_has_reduced_allowed_set_and_select_clause()
        {
            var ctx = DirectAnalyze.Run("SELECT TOP (|) * FROM dbo.Orders");
            Assert.Equal(ClauseKind.Select, ctx.Clause);
            Assert.Equal(CandidateKinds.Variables | CandidateKinds.SystemVariables | CandidateKinds.ScalarFunctions | CandidateKinds.Keywords, ctx.Allowed);
        }

        [Fact]
        public void Declare_type_allows_table_types_and_keywords()
        {
            var ctx = DirectAnalyze.Run("DECLARE @x |");
            Assert.Equal(ContextKind.DataType, ctx.Kind);
            Assert.True((ctx.Allowed & CandidateKinds.TableTypes) != 0);
            Assert.Contains(Keyword.TABLE, ctx.AllowedKeywords);
            Assert.Contains(Keyword.CURSOR, ctx.AllowedKeywords);
        }

        [Fact]
        public void Having_operand_has_no_group_or_having()
        {
            var ctx = DirectAnalyze.Run("SELECT Status FROM dbo.Orders GROUP BY Status HAVING COUNT(*) > 1 |");
            Assert.Contains(Keyword.AND, ctx.AllowedKeywords);
            Assert.Contains(Keyword.ORDER, ctx.AllowedKeywords);
            Assert.DoesNotContain(Keyword.GROUP, ctx.AllowedKeywords);
            Assert.DoesNotContain(Keyword.HAVING, ctx.AllowedKeywords);
        }

        [Fact]
        public void On_keyword_only_after_join_source()
        {
            Assert.DoesNotContain(Keyword.ON, DirectAnalyze.Run("SELECT * FROM dbo.Orders o |").AllowedKeywords);
            Assert.Contains(Keyword.ON, DirectAnalyze.Run("SELECT * FROM dbo.Orders o JOIN dbo.Customers c |").AllowedKeywords);
        }

        [Fact]
        public void JoinOn_target_is_the_joined_source()
        {
            var ctx = DirectAnalyze.Run("SELECT * FROM dbo.Orders o JOIN [dbo].[Customers] c ON |");
            Assert.NotNull(ctx.TargetObject);
            Assert.Equal("dbo.Customers", string.Join(".", ctx.TargetObject.Parts));
        }

        [Fact]
        public void Variable_word_keeps_at_sign_in_filter_and_replace_span()
        {
            var ctx = DirectAnalyze.Run("DECLARE @abc int; SELECT @a|bc");
            Assert.Equal(ContextKind.Variable, ctx.Kind);
            Assert.Equal("@a", ctx.Filter);
            Assert.Equal(4, ctx.ReplaceSpan.Length);
        }

        [Theory]
        [InlineData("SELECT ((((((|")]
        [InlineData("))))))|")]
        [InlineData("SELECT )( | FROM")]
        [InlineData("(((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((|")]
        [InlineData("SELECT [|")]
        [InlineData("SELECT \"a|")]
        [InlineData("EXEC |dbo.p")]
        [InlineData("SELECT |")]
        [InlineData("SELECT * FROM dbo.Orders GO |")]
        public void Never_throws_on_junk(string text) => DirectAnalyze.Run(text);

        [Fact]
        public void Deep_nesting_beyond_frame_capacity_does_not_throw()
        {
            string text = "SELECT " + new string('(', 200) + "|" + new string(')', 200) + " FROM t";
            DirectAnalyze.Run(text);
        }

        [Fact]
        [Trait("Category", "Perf")]
        public void Analyze_script5k_at_200_carets_is_fast()
        {
            string path = FindScript();
            if (path == null) return;
            string text = File.ReadAllText(path);
            Exception error = null;
            var options = new CompletionOptions { ErrorSink = ex => error = ex };
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                var rnd = new Random(20260101);
                var carets = new int[200];
                for (int i = 0; i < carets.Length; i++) carets[i] = rnd.Next(0, text.Length + 1);
                for (int i = 0; i < 20; i++) CompletionEngine.Analyze(doc, carets[i], options);

                double max = 0;
                var sw = new Stopwatch();
                foreach (int caret in carets)
                {
                    sw.Restart();
                    CompletionEngine.Analyze(doc, caret, options);
                    sw.Stop();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    if (ms > max) max = ms;
                }

                Assert.Null(error);
                if (Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1")
                {
#if !NETFRAMEWORK
                    Assert.True(max < 1.0, "max analyze time " + max.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " ms");
#endif
                }
            }
        }

        private static string FindScript()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && dir != null; i++)
            {
                string candidate = Path.Combine(dir, "tests", "SsmsIntelis.Benchmarks", "Data", "script5k.sql");
                if (File.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir);
            }

            return null;
        }
    }
}
