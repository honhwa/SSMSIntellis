using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Statements
{
    public class StatementIndexTests
    {
        internal sealed class Fixture : IDisposable
        {
            public readonly string Text;
            public readonly TokenBuffer Tokens = new TokenBuffer();
            public readonly StatementIndex Index;

            public Fixture(string text)
            {
                Text = text;
                var src = new StringTextSource(text);
                Lexer.LexAll(src, Tokens);
                Index = new StatementIndex(Tokens, src);
            }

            public List<StatementInfo> All()
            {
                var list = new List<StatementInfo>();
                Index.ForEachStatement(0, Tokens.Count - 1, (in StatementInfo s) => list.Add(s));
                return list;
            }

            public void Dispose() => Tokens.Dispose();
        }

        // Marks statement starts with U+27C2 and returns the plain text.
        private static string Strip(string marked, List<int> starts)
        {
            var sb = new StringBuilder();
            foreach (char c in marked)
            {
                if (c == '\u27C2') starts.Add(sb.Length);
                else sb.Append(c);
            }

            return sb.ToString();
        }

        private static void CheckRow(string marked, string kinds)
        {
            var starts = new List<int>();
            string text = Strip(marked, starts);
            using (var f = new Fixture(text))
            {
                List<StatementInfo> all = f.All();
                var actualKinds = new List<string>();
                var actualStarts = new List<int>();
                foreach (StatementInfo s in all)
                {
                    actualKinds.Add(s.Kind.ToString());
                    actualStarts.Add(f.Tokens[s.FirstToken].Start);
                }

                Assert.Equal(kinds, string.Join(",", actualKinds));
                Assert.Equal(starts, actualStarts);
            }
        }

        [Theory]
        [InlineData("\u27C2SELECT 1 \u27C2SELECT 2", "Select,Select")]
        [InlineData("\u27C2SELECT a FROM t UNION ALL SELECT b FROM u", "Select")]
        [InlineData("\u27C2WITH c AS (SELECT 1 x) SELECT * FROM c \u27C2UPDATE t SET a = 1", "With,Update")]
        [InlineData("\u27C2INSERT INTO t (a) SELECT a FROM u", "Insert")]
        [InlineData("\u27C2INSERT INTO t EXEC dbo.p", "Insert")]
        [InlineData("\u27C2UPDATE t SET a = 1 FROM t JOIN u ON t.a = u.a WHERE t.b > 1", "Update")]
        [InlineData("\u27C2MERGE t USING s ON t.a = s.a WHEN MATCHED THEN UPDATE SET a = 1 WHEN NOT MATCHED THEN INSERT (a) VALUES (1);", "Merge")]
        [InlineData("\u27C2IF @x = 1 \u27C2SELECT 1 \u27C2ELSE \u27C2SELECT 2", "If,Select,Else,Select")]
        [InlineData("\u27C2BEGIN TRY \u27C2SELECT 1 \u27C2END TRY \u27C2BEGIN CATCH \u27C2THROW; \u27C2END CATCH", "BeginTry,Select,EndTry,BeginCatch,Throw,EndCatch")]
        [InlineData("\u27C2SELECT CASE WHEN a = 1 THEN 2 END FROM t \u27C2SELECT 2", "Select,Select")]
        [InlineData("\u27C2CREATE PROC p @a int = 1 AS \u27C2SET NOCOUNT ON \u27C2SELECT @a", "ModuleHeader,Set,Select")]
        [InlineData("\u27C2CREATE PROC p WITH EXECUTE AS OWNER AS \u27C2SELECT 1", "ModuleHeader,Select")]
        [InlineData("\u27C2SELECT * FROM t WITH (NOLOCK) \u27C2SELECT 2", "Select,Select")]
        [InlineData("\u27C2SELECT a FROM t ORDER BY a OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY", "Select")]
        [InlineData("\u27C2DECLARE c CURSOR FOR SELECT a FROM t \u27C2OPEN c", "Declare,Open")]
        [InlineData("\u27C2SELECT 1\nGO\n\u27C2SELECT 2", "Select,Select")]
        [InlineData("\u27C2SELECT (SELECT 1 FROM t", "Select")]
        [InlineData("\u27C2SELECT 1;", "Select")]
        public void Section6_rows(string marked, string kinds) => CheckRow(marked, kinds);

        [Theory]
        [InlineData("\u27C2ALTER TABLE t DROP COLUMN c \u27C2SELECT 1", "Alter,Select")]
        [InlineData("\u27C2ALTER TABLE t ADD CONSTRAINT fk FOREIGN KEY (a) REFERENCES u (b) ON DELETE SET NULL \u27C2SELECT 1", "Alter,Select")]
        [InlineData("\u27C2DROP TABLE IF EXISTS t \u27C2IF EXISTS (SELECT 1) \u27C2SELECT 2", "Drop,If,Select")]
        [InlineData("\u27C2BULK INSERT t FROM 'f' WITH (TABLOCK) \u27C2SELECT 1", "Bulk,Select")]
        [InlineData("\u27C2GRANT SELECT, INSERT ON t TO u WITH GRANT OPTION \u27C2SELECT 1", "Grant,Select")]
        [InlineData("\u27C2SAVE TRAN s1 \u27C2SELECT 1", "Save,Select")]
        [InlineData("\u27C2WITH a AS (SELECT 1 x), b (y) AS (SELECT 2) INSERT INTO t SELECT * FROM a \u27C2SELECT 1", "With,Select")]
        [InlineData("\u27C2SELECT 1; \u27C2; \u27C2SELECT 2", "Select,Empty,Select")]
        [InlineData("\u27C2SELECT 1 \u27C2WITH c AS (SELECT 1) SELECT * FROM c", "Select,With")]
        [InlineData("\u27C2SELECT (CASE WHEN a THEN b) \u27C2END", "Select,End")]
        [InlineData("\u27C2SELECT 1) \u27C2SELECT 2", "Select,Select")]
        [InlineData("\u27C2CREATE OR ALTER VIEW v WITH SCHEMABINDING AS \u27C2SELECT 1 x", "ModuleHeader,Select")]
        [InlineData("\u27C2CREATE FUNCTION f() RETURNS TABLE AS \u27C2RETURN (SELECT 1 x)", "ModuleHeader,Return")]
        [InlineData("\u27C2CREATE TRIGGER tr ON t AFTER INSERT, UPDATE AS \u27C2BEGIN \u27C2SELECT 1 \u27C2END", "ModuleHeader,Begin,Select,End")]
        [InlineData("\u27C2ALTER DATABASE d SET SINGLE_USER WITH ROLLBACK IMMEDIATE \u27C2SELECT 1", "Alter,Select")]
        [InlineData("\u27C2DECLARE @i int = 1 \u27C2WHILE @i < 3 \u27C2BEGIN \u27C2SET @i += 1 \u27C2END", "Declare,While,Begin,Set,End")]
        [InlineData("\u27C2EXEC p @a = 1 \u27C2EXEC('x') \u27C2BEGIN TRAN t \u27C2COMMIT", "Exec,Exec,BeginTran,Commit")]
        [InlineData("\u27C2SELECT a FROM t WHERE x = 1 \u27C2DELETE FROM u \u27C2TRUNCATE TABLE v", "Select,Delete,Truncate")]
        [InlineData("\u27C2:setvar a b\n\u27C2USE db", "Unknown,Use")]
        [InlineData("\u27C2foo bar \u27C2SELECT 1", "Unknown,Select")]
        public void More_rules(string marked, string kinds) => CheckRow(marked, kinds);

        [Fact]
        public void Leading_comments_belong_to_next_statement_and_trailing_to_previous_at_batch_end()
        {
            using (var f = new Fixture("SELECT 1 -- a\n/* b */ SELECT 2 -- c"))
            {
                List<StatementInfo> all = f.All();
                Assert.Equal(2, all.Count);
                // tokens: SELECT 1 lc bc SELECT 2 lc
                Assert.Equal(0, all[0].FirstToken);
                Assert.Equal(1, all[0].LastToken);
                Assert.Equal(2, all[1].FirstToken);
                Assert.Equal(f.Tokens.Count - 1, all[1].LastToken);
            }
        }

        [Fact]
        public void Comment_only_batch_is_an_empty_statement()
        {
            using (var f = new Fixture("-- nothing\nGO\nSELECT 1"))
            {
                List<StatementInfo> all = f.All();
                Assert.Equal(2, all.Count);
                Assert.Equal(StatementKind.Empty, all[0].Kind);
                Assert.Equal(0, all[0].BatchIndex);
                Assert.Equal(StatementKind.Select, all[1].Kind);
                Assert.Equal(1, all[1].BatchIndex);
            }
        }

        [Fact]
        public void Batches_with_GO_count()
        {
            using (var f = new Fixture("SELECT 1\nGO 2\nSELECT 2\nSELECT 3\ngo\n\nGO\nSELECT 4"))
            {
                List<StatementInfo> all = f.All();
                Assert.Equal(4, all.Count);
                Assert.Equal(0, all[0].BatchIndex);
                Assert.Equal(1, all[1].BatchIndex);
                Assert.Equal(1, all[2].BatchIndex);
                Assert.Equal(3, all[3].BatchIndex);

                (int a, int b) = f.Index.GetBatch(all[1].FirstToken);
                Assert.Equal(all[1].FirstToken, a);
                Assert.Equal(all[2].LastToken, b);
                (int c, int d) = f.Index.GetBatch(0);
                Assert.Equal(0, c);
                Assert.Equal(all[0].LastToken, d);
                // the GO token belongs to the batch that ends before it
                (int e, int g) = f.Index.GetBatch(all[0].LastToken + 1);
                Assert.Equal(0, e);
                Assert.Equal(all[0].LastToken, g);
                // empty batch between two GO lines
                (int h, int i) = f.Index.GetBatch(all[3].FirstToken - 1);
                Assert.True(i < h);
            }
        }

        [Theory]
        [InlineData("SELECT 1;|", StatementKind.Empty)]
        [InlineData("SELECT 1; |", StatementKind.Empty)]
        [InlineData("SELECT 1;\n\n|\nSELECT 2", StatementKind.Empty)]
        [InlineData("SELECT 1; -- c\n|", StatementKind.Empty)]
        [InlineData("SELECT a|", StatementKind.Select)]
        [InlineData("SEL|ECT 1", StatementKind.Select)]
        [InlineData("SELECT 1 |", StatementKind.Select)]
        [InlineData("SELECT 1 -- c|", StatementKind.Select)]
        [InlineData("SELECT 1\nGO\n|", StatementKind.Empty)]
        [InlineData("SELECT 1\nGO 3 |", StatementKind.Empty)]
        [InlineData("SELECT 1\nGO\n|SELECT 2", StatementKind.Select)]
        [InlineData("|", StatementKind.Empty)]
        [InlineData("  |  SELECT 1", StatementKind.Empty)]
        [InlineData("|SELECT 1", StatementKind.Select)]
        [InlineData("SELECT 1;|SELECT 2", StatementKind.Select)]
        public void Caret_kinds(string marked, StatementKind expected)
        {
            (string text, int caret) = CaretText.Parse(marked);
            using (var f = new Fixture(text))
            {
                Assert.Equal(expected, f.Index.LocateForCaret(caret).Kind);
            }
        }

        [Fact]
        public void Caret_after_semicolon_is_a_new_empty_statement_after_the_select()
        {
            (string text, int caret) = CaretText.Parse("SELECT 1;|");
            using (var f = new Fixture(text))
            {
                StatementInfo s = f.Index.LocateForCaret(caret);
                Assert.True(s.IsEmpty);
                Assert.Equal(3, s.FirstToken);
                Assert.Equal(2, s.LastToken);
                StatementInfo prev = f.Index.Locate(2);
                Assert.Equal(StatementKind.Select, prev.Kind);
                Assert.Equal(2, prev.LastToken);
            }
        }

        [Fact]
        public void Caret_after_GO_is_empty_statement_in_next_batch()
        {
            (string text, int caret) = CaretText.Parse("SELECT 1\nGO\n|");
            using (var f = new Fixture(text))
            {
                StatementInfo s = f.Index.LocateForCaret(caret);
                Assert.True(s.IsEmpty);
                Assert.Equal(1, s.BatchIndex);
            }
        }

        [Fact]
        public void Locate_gap_token_returns_preceding_statement()
        {
            using (var f = new Fixture("SELECT 1\nGO\nSELECT 2"))
            {
                Assert.Equal(StatementKind.Select, f.Index.Locate(2).Kind);
                Assert.Equal(0, f.Index.Locate(2).BatchIndex);
                Assert.Equal(1, f.Index.Locate(3).BatchIndex);
            }
        }

        [Fact]
        public void Empty_document()
        {
            using (var f = new Fixture(string.Empty))
            {
                Assert.True(f.Index.LocateForCaret(0).IsEmpty);
                Assert.True(f.Index.Locate(0).IsEmpty);
                Assert.Empty(f.All());
                (int a, int b) = f.Index.GetBatch(0);
                Assert.True(b < a);
            }
        }

        [Fact]
        public void DocumentState_owns_and_invalidates_the_index()
        {
            using (var doc = new DocumentState(new StringTextSource("SELECT 1\nSELECT 2")))
            {
                Assert.Equal(StatementKind.Select, doc.Statements.Locate(2).Kind);
                var newText = new StringTextSource("SELECT 1\nINSERT 2");
                doc.ApplyChange(newText, new TextChange(9, 6, 6));
                Assert.Equal(StatementKind.Insert, doc.Statements.Locate(2).Kind);
                doc.Reset(new StringTextSource("DELETE x"));
                Assert.Equal(StatementKind.Delete, doc.Statements.Locate(0).Kind);
            }
        }

        [Fact]
        public void ForEachStatement_visits_overlapping_statements_only()
        {
            using (var f = new Fixture("SELECT 1; SELECT 2; SELECT 3; SELECT 4"))
            {
                var seen = new List<int>();
                f.Index.ForEachStatement(5, 6, (in StatementInfo s) => seen.Add(s.FirstToken));
                Assert.Equal(new[] { 3, 6 }, seen.ToArray());
            }
        }

        // ---- TokenCursor ----

        private static TokenBuffer Lex(string text, out StringTextSource src)
        {
            src = new StringTextSource(text);
            var tokens = new TokenBuffer();
            Lexer.LexAll(src, tokens);
            return tokens;
        }

        private static string[] Parts(MultiPartName n)
        {
            var a = new string[n.Count];
            for (int i = 0; i < a.Length; i++) a[i] = n.Parts[i];
            return a;
        }

        [Fact]
        public void Cursor_reads_simple_two_part_name()
        {
            using (TokenBuffer t = Lex("dbo.Orders o", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadMultiPartName(out MultiPartName name, out int last));
                Assert.Equal(new[] { "dbo", "Orders" }, Parts(name));
                Assert.Equal(2, last);
                Assert.True(c.IsWord("O"));
            }
        }

        [Fact]
        public void Cursor_reads_escaped_bracket_and_empty_part()
        {
            using (TokenBuffer t = Lex("[a]]b].dbo..x", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadMultiPartName(out MultiPartName name, out int last));
                Assert.Equal(new[] { "a]b", "dbo", string.Empty, "x" }, Parts(name));
                Assert.Equal(t.Count - 1, last);
                Assert.True(c.AtEnd);
            }
        }

        [Fact]
        public void Cursor_stops_before_trailing_dot()
        {
            using (TokenBuffer t = Lex("a.b.", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadMultiPartName(out MultiPartName name, out int last));
                Assert.Equal(new[] { "a", "b" }, Parts(name));
                Assert.Equal(2, last);
                Assert.True(c.Is(TokenKind.Dot));
            }
        }

        [Fact]
        public void Cursor_limits_names_to_four_parts()
        {
            using (TokenBuffer t = Lex("a.b.c.d.e", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadMultiPartName(out MultiPartName name, out _));
                Assert.Equal(new[] { "a", "b", "c", "d" }, Parts(name));
                Assert.True(c.Is(TokenKind.Dot));
            }
        }

        [Fact]
        public void Cursor_skips_comments()
        {
            using (TokenBuffer t = Lex("a /* x */ . -- y\n b c", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadMultiPartName(out MultiPartName name, out int last));
                Assert.Equal(new[] { "a", "b" }, Parts(name));
                Assert.Equal("b", TokenText.GetString(src, t[last]));
                Assert.True(c.IsWord("c"));
                Assert.Equal(TokenKind.None, c.Peek(1).Kind);
            }
        }

        [Fact]
        public void Cursor_name_requires_a_word()
        {
            using (TokenBuffer t = Lex(".x", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.False(c.TryReadMultiPartName(out MultiPartName name, out int last));
                Assert.Null(name);
                Assert.Equal(-1, last);
                Assert.Equal(0, c.Index);
            }
        }

        [Fact]
        public void Cursor_skips_balanced_parens_and_unknown_constructs()
        {
            using (TokenBuffer t = Lex("(a + (b * c)) z", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.SkipBalancedParens());
                Assert.True(c.IsWord("z"));
                Assert.False(c.SkipBalancedParens());
                Assert.True(c.IsWord("z"));
            }
        }

        [Fact]
        public void Cursor_unbalanced_parens_run_to_the_limit()
        {
            using (TokenBuffer t = Lex("(a (b) c", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.False(c.SkipBalancedParens());
                Assert.True(c.AtEnd);
                Assert.Equal(TokenKind.None, c.Current.Kind);
                Assert.False(c.Next());
            }
        }

        [Fact]
        public void Cursor_respects_limit_and_navigation()
        {
            using (TokenBuffer t = Lex("SELECT a FROM t", out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, 2);
                Assert.True(c.Is(Keyword.SELECT));
                Assert.True(c.IsWord("select"));
                Assert.Equal(TokenKind.Word, c.Peek(1).Kind);
                Assert.Equal(TokenKind.None, c.Peek(2).Kind);
                Assert.True(c.Next());
                Assert.False(c.Next());
                Assert.True(c.AtEnd);
            }
        }

        [Theory]
        [InlineData("AS x rest", "x", "rest")]
        [InlineData("x rest", "x", "rest")]
        [InlineData("AS [My Alias] rest", "My Alias", "rest")]
        [InlineData("'legacy' rest", "legacy", "rest")]
        [InlineData("Value, b", "Value", ",")]
        public void Cursor_reads_aliases(string text, string alias, string next)
        {
            using (TokenBuffer t = Lex(text, out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                Assert.True(c.TryReadAlias(out string a));
                Assert.Equal(alias, a);
                Assert.Equal(next, TokenText.GetString(src, c.Current));
            }
        }

        [Theory]
        [InlineData("WHERE a = 1")]
        [InlineData("INNER JOIN x")]
        [InlineData("apply (select 1)")]
        [InlineData("ON a = b")]
        [InlineData("AS")]
        [InlineData("AS WHERE")]
        [InlineData(", b")]
        [InlineData("")]
        public void Cursor_rejects_non_aliases_without_moving(string text)
        {
            using (TokenBuffer t = Lex(text, out StringTextSource src))
            {
                var c = new TokenCursor(t, src, 0, t.Count);
                int before = c.Index;
                Assert.False(c.TryReadAlias(out string a));
                Assert.Null(a);
                Assert.Equal(before, c.Index);
            }
        }
    }
}
