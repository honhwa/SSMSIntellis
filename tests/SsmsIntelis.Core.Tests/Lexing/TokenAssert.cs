using System.Text;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Core.Lexing;
using Xunit;

namespace SsmsIntelis.Core.Tests.Lexing
{
    /// <summary>Test-only helpers for asserting lexer output.</summary>
    internal static class TokenAssert
    {
        /// <summary>Lexes <paramref name="text"/> into a new buffer (caller disposes).</summary>
        public static TokenBuffer Lex(string text)
        {
            var buffer = new TokenBuffer();
            Lexer.LexAll(new StringTextSource(text), buffer);
            return buffer;
        }

        /// <summary>Asserts the exact token sequence (kind, source text, flags; flags compared exactly).</summary>
        public static void Tokens(string text, params (TokenKind kind, string text, TokenFlags flags)[] expected)
        {
            using (TokenBuffer buffer = Lex(text))
            {
                string actual = Describe(text, buffer);
                var exp = new StringBuilder();
                foreach (var e in expected) exp.Append(e.kind).Append(' ').Append('\'').Append(e.text).Append("' ").Append(e.flags).Append("; ");

                Assert.True(expected.Length == buffer.Count,
                    "Token count mismatch for <" + text + ">. Expected: " + exp + " Actual: " + actual);
                for (int i = 0; i < expected.Length; i++)
                {
                    Token t = buffer[i];
                    string tokenText = text.Substring(t.Start, t.Length);
                    Assert.True(
                        t.Kind == expected[i].kind && tokenText == expected[i].text && t.Flags == expected[i].flags,
                        "Token " + i + " mismatch for <" + text + ">. Expected: " + exp + " Actual: " + actual);
                }
            }
        }

        /// <summary>Asserts the keyword of the token at <paramref name="index"/>.</summary>
        public static void KeywordAt(string text, int index, Keyword expected)
        {
            using (TokenBuffer buffer = Lex(text))
            {
                Assert.True(index < buffer.Count, "No token at index " + index + " in <" + text + ">");
                Assert.Equal(expected, buffer[index].Keyword);
            }
        }

        /// <summary>Asserts two buffers are equal field for field.</summary>
        public static void BuffersEqual(TokenBuffer expected, TokenBuffer actual, string context)
        {
            Assert.True(expected.Count == actual.Count,
                context + ": count " + actual.Count + " != expected " + expected.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Token e = expected[i];
                Token a = actual[i];
                Assert.True(
                    e.Start == a.Start && e.Length == a.Length && e.Kind == a.Kind && e.Flags == a.Flags && e.Keyword == a.Keyword,
                    context + ": token " + i + " differs. Expected " + Format(e) + " actual " + Format(a));
            }
        }

        private static string Describe(string text, TokenBuffer buffer)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < buffer.Count; i++)
            {
                Token t = buffer[i];
                sb.Append(t.Kind).Append(" '").Append(text.Substring(t.Start, t.Length)).Append("' ").Append(t.Flags).Append("; ");
            }

            return sb.ToString();
        }

        private static string Format(Token t) =>
            "[" + t.Start + "+" + t.Length + " " + t.Kind + " " + t.Flags + " " + t.Keyword + "]";
    }
}
