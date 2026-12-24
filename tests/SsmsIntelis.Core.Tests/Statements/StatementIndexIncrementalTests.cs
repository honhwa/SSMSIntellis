using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.Core.Tests.Statements
{
    public class StatementIndexIncrementalTests
    {
        private static readonly string[] Lines =
        {
            "SELECT o.Id, CASE WHEN o.a = 1 THEN 2 ELSE 3 END AS x FROM dbo.Orders o WITH (NOLOCK) WHERE o.b IN (1, 2)",
            "INSERT INTO t (a, b) SELECT a, b FROM u",
            "UPDATE t SET a = 1 FROM t JOIN u ON t.id = u.id;",
            "WITH c AS (SELECT 1 x) SELECT * FROM c",
            "IF @x = 1 SELECT 1 ELSE SELECT 2",
            "BEGIN TRY",
            "END TRY",
            "BEGIN CATCH THROW; END CATCH",
            "CREATE PROC p @a int = 1 WITH EXECUTE AS OWNER AS",
            "DECLARE c CURSOR FOR SELECT a FROM t",
            "-- comment line",
            "/* block */ EXEC dbo.p @a = 1",
            "GO",
            "GO 2",
            "MERGE t USING s ON t.a = s.a WHEN MATCHED THEN UPDATE SET a = 1 WHEN NOT MATCHED THEN INSERT (a) VALUES (1);",
            "SELECT a FROM t ORDER BY a OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY",
            "GRANT SELECT ON t TO u WITH GRANT OPTION",
            "DROP TABLE IF EXISTS #t",
            "SET NOCOUNT ON",
            "   ",
        };

        private static readonly string[] Fragments =
        {
            "SELECT ", "UPDATE ", "WITH c AS (", ")", "(", ";", "\nGO\n", "GO", "CASE ", " END ", "AS ", "EXEC ", "'", "/*", "*/", "--",
            "\n", " ", "x", ".", ",", "INSERT ", "BEGIN ", "SET ", "IF ", "ELSE ", "FROM t", "UNION ALL ", "WITH ", "CREATE PROC p ",
        };

        private static string Build(int lines, Random rnd)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines; i++) sb.Append(Lines[rnd.Next(Lines.Length)]).Append('\n');
            return sb.ToString();
        }

        private static void AssertEqual(List<StatementInfo> expected, List<StatementInfo> actual, int edit)
        {
            Assert.True(expected.Count == actual.Count, "count after edit " + edit + ": " + expected.Count + " vs " + actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                StatementInfo e = expected[i];
                StatementInfo a = actual[i];
                Assert.True(e.FirstToken == a.FirstToken && e.LastToken == a.LastToken && e.Kind == a.Kind && e.BatchIndex == a.BatchIndex,
                    "statement " + i + " after edit " + edit + ": expected " + e.Kind + "[" + e.FirstToken + ".." + e.LastToken + "] b" + e.BatchIndex
                    + " actual " + a.Kind + "[" + a.FirstToken + ".." + a.LastToken + "] b" + a.BatchIndex);
            }
        }

        private static List<StatementInfo> Collect(StatementIndex index, TokenBuffer tokens)
        {
            var list = new List<StatementInfo>();
            index.ForEachStatement(0, tokens.Count - 1, (in StatementInfo s) => list.Add(s));
            return list;
        }

        [Fact]
        public void Lazy_incremental_index_equals_fresh_index_after_random_edits()
        {
            var rnd = new Random(20260619);
            string text = Build(300, rnd);
            var tokens = new TokenBuffer();
            try
            {
                var src = new StringTextSource(text);
                Lexer.LexAll(src, tokens);
                var index = new StatementIndex(tokens, src);

                for (int edit = 0; edit < 500; edit++)
                {
                    int pos = rnd.Next(text.Length + 1);
                    int del = text.Length - pos == 0 ? 0 : rnd.Next(0, Math.Min(8, text.Length - pos) + 1);
                    string ins = rnd.Next(4) == 0 ? string.Empty : Fragments[rnd.Next(Fragments.Length)];
                    text = text.Substring(0, pos) + ins + text.Substring(pos + del);
                    var newSrc = new StringTextSource(text);
                    RelexResult r = Lexer.Relex(newSrc, tokens, new TextChange(pos, del, ins.Length));
                    index.Invalidate(r, newSrc);

                    // partial lazy scanning between edits
                    int probes = rnd.Next(3);
                    for (int p = 0; p < probes && tokens.Count > 0; p++) index.Locate(rnd.Next(tokens.Count));

                    if (edit % 2 == 0 || edit > 480)
                    {
                        var freshTokens = new TokenBuffer();
                        try
                        {
                            Lexer.LexAll(newSrc, freshTokens);
                            var fresh = new StatementIndex(freshTokens, newSrc);
                            AssertEqual(Collect(fresh, freshTokens), Collect(index, tokens), edit);
                            if (tokens.Count > 0)
                            {
                                int t = rnd.Next(tokens.Count);
                                Assert.Equal(fresh.GetBatch(t), index.GetBatch(t));
                            }
                        }
                        finally
                        {
                            freshTokens.Dispose();
                        }
                    }
                }
            }
            finally
            {
                tokens.Dispose();
            }
        }

#if NET10_0_OR_GREATER
        [Fact]
        public void Locating_after_one_char_edit_in_5000_line_script_allocates_nothing()
        {
            var rnd = new Random(7);
            string text = Build(5000, rnd);
            var tokens = new TokenBuffer();
            try
            {
                var src = new StringTextSource(text);
                Lexer.LexAll(src, tokens);
                var index = new StatementIndex(tokens, src);
                index.ScanAll();

                int mid = text.Length / 2;
                long worst = 0;
                for (int round = 0; round < 6; round++)
                {
                    int pos = mid + round;
                    text = text.Substring(0, pos) + "x" + text.Substring(pos);
                    var newSrc = new StringTextSource(text);
                    RelexResult r = Lexer.Relex(newSrc, tokens, new TextChange(pos, 0, 1));

                    long before = GC.GetAllocatedBytesForCurrentThread();
                    index.Invalidate(r, newSrc);
                    StatementInfo s = index.LocateForCaret(pos + 1);
                    long used = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.False(s.IsEmpty);
                    if (round >= 2 && used > worst) worst = used;
                }

                Assert.Equal(0, worst);
            }
            finally
            {
                tokens.Dispose();
            }
        }
#endif
    }
}
