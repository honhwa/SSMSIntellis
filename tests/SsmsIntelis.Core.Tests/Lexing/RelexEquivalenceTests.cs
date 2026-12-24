using System;
using System.Text;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.Core.Tests.Lexing
{
    public class RelexEquivalenceTests
    {
        private static readonly string[] Fragments =
        {
            "'", "''", "[", "]", "]]", "\"", "/*", "*/", "--", "\n", "\r\n", "GO", "go 3", " ", "\t", "(", ")", ",", ".", "::",
            "1", "e+", "0x", "$(", ":r ", "N'", "@", "@@", "#", "##", "SELECT", "FROM", "*", "<>", "=", "x", "abc", "5", ";",
        };

        private static string BuildSample(int lines)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines; i++)
            {
                switch (i % 10)
                {
                    case 0: sb.Append("SELECT o.Id, [o].[Order ]]Name], 'it''s' AS s, N'x' FROM dbo.Orders o -- c ").Append(i).Append('\n'); break;
                    case 1: sb.Append("  WHERE o.Total > 1.5e-3 AND o.Flags = 0x1F AND o.Id IN (@p1, @@ROWCOUNT, $10)\n"); break;
                    case 2: sb.Append("/* block /* nested */ still */ UPDATE #t SET a += 1, b = \"q\"\"q\"\n"); break;
                    case 3: sb.Append("GO ").Append(i).Append('\n'); break;
                    case 4: sb.Append(":setvar Db Test\nUSE $(Db)\n"); break;
                    case 5: sb.Append("INSERT INTO ##g (a, b) VALUES (1, 'two'); SELECT a::b, c.d FROM x\r\n"); break;
                    case 6: sb.Append("   go\n"); break;
                    case 7: sb.Append("SELECT .5, 1e5, 2.5E+10, a<>b, a!=b, a||b FROM t1 JOIN t2 ON t1.i = t2.i\n"); break;
                    case 8: sb.Append("\n\n"); break;
                    default: sb.Append("EXEC sp_who2 @x = 1 -- done\n"); break;
                }
            }

            return sb.ToString();
        }

        private static string RandomFragmentText(Random rnd, int maxLen)
        {
            var sb = new StringBuilder();
            while (sb.Length < maxLen)
            {
                if (rnd.Next(4) == 0)
                {
                    sb.Append((char)('a' + rnd.Next(26)));
                }
                else
                {
                    sb.Append(Fragments[rnd.Next(Fragments.Length)]);
                }

                if (rnd.Next(3) == 0) break;
            }

            if (sb.Length > maxLen) sb.Length = maxLen;
            return sb.ToString();
        }

        private static void AssertSame(string text, TokenBuffer actual, TokenBuffer expected, int step)
        {
            Assert.True(expected.Count == actual.Count, "step " + step + ": token count " + actual.Count + " != " + expected.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                ref readonly Token e = ref expected[i];
                ref readonly Token a = ref actual[i];
                bool same = e.Start == a.Start && e.Length == a.Length && e.Kind == a.Kind && e.Flags == a.Flags && e.Keyword == a.Keyword;
                Assert.True(same, "step " + step + ": token " + i + " differs: expected " + e.Kind + "@" + e.Start + "+" + e.Length + " " + e.Flags + ", got " + a.Kind + "@" + a.Start + "+" + a.Length + " " + a.Flags);
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20260101)]
        public void Random_edits_keep_buffer_equal_to_LexAll(int seed)
        {
            var rnd = new Random(seed);
            string text = BuildSample(300);
            using (var tokens = new TokenBuffer())
            using (var fresh = new TokenBuffer())
            {
                Lexer.LexAll(new StringTextSource(text), tokens);
                for (int step = 0; step < 2000; step++)
                {
                    int start = rnd.Next(text.Length + 1);
                    int oldLen;
                    string insert;
                    switch (rnd.Next(3))
                    {
                        case 0:
                            oldLen = 0;
                            insert = RandomFragmentText(rnd, 1 + rnd.Next(20));
                            break;
                        case 1:
                            oldLen = Math.Min(1 + rnd.Next(20), text.Length - start);
                            insert = string.Empty;
                            break;
                        default:
                            oldLen = Math.Min(1 + rnd.Next(20), text.Length - start);
                            insert = RandomFragmentText(rnd, 1 + rnd.Next(20));
                            break;
                    }

                    string newText = text.Substring(0, start) + insert + text.Substring(start + oldLen);
                    Lexer.Relex(new StringTextSource(newText), tokens, new TextChange(start, oldLen, insert.Length));
                    text = newText;

                    Lexer.LexAll(new StringTextSource(text), fresh);
                    AssertSame(text, tokens, fresh, step);
                }
            }
        }

        [Fact]
        public void Typing_a_number_exponent_one_char_at_a_time_merges_tokens()
        {
            string[] steps = { "SELECT 1", "SELECT 1e", "SELECT 1e+", "SELECT 1e+5" };
            using (var tokens = new TokenBuffer())
            using (var fresh = new TokenBuffer())
            {
                Lexer.LexAll(new StringTextSource(steps[0]), tokens);
                for (int i = 1; i < steps.Length; i++)
                {
                    Lexer.Relex(new StringTextSource(steps[i]), tokens, new TextChange(steps[i - 1].Length, 0, 1));
                    Lexer.LexAll(new StringTextSource(steps[i]), fresh);
                    AssertSame(steps[i], tokens, fresh, i);
                }

                Assert.Equal(2, tokens.Count);
                Assert.Equal(TokenKind.Number, tokens[1].Kind);
            }
        }

        [Fact]
        public void Inconsistent_change_falls_back_to_full_lex()
        {
            using (var tokens = new TokenBuffer())
            using (var fresh = new TokenBuffer())
            {
                Lexer.LexAll(new StringTextSource("SELECT 1"), tokens);
                var text = new StringTextSource("SELECT a, b FROM t");
                Lexer.Relex(text, tokens, new TextChange(500, 3, 1));
                Lexer.LexAll(text, fresh);
                AssertSame(text.Text, tokens, fresh, 0);
            }
        }

#if NET
        [Fact]
        public void One_char_insert_in_5000_line_text_allocates_nothing()
        {
            string a = BuildSample(5000);
            int pos = a.IndexOf("Orders", a.Length / 2, StringComparison.Ordinal) + 3;
            string b = a.Insert(pos, "x");
            var srcA = new StringTextSource(a);
            var srcB = new StringTextSource(b);
            var ins = new TextChange(pos, 0, 1);
            var del = new TextChange(pos, 1, 0);

            using (var tokens = new TokenBuffer())
            {
                Lexer.LexAll(srcA, tokens);
                for (int i = 0; i < 50; i++)
                {
                    Lexer.Relex(srcB, tokens, ins);
                    Lexer.Relex(srcA, tokens, del);
                }

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    Lexer.Relex(srcB, tokens, ins);
                    Lexer.Relex(srcA, tokens, del);
                }

                long after = GC.GetAllocatedBytesForCurrentThread();
                Assert.Equal(0, after - before);
            }
        }
#endif
    }
}
