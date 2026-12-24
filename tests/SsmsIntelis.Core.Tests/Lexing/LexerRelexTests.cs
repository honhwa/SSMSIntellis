using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.Core.Tests.Lexing
{
    /// <summary>TEST-002: incremental relex equals a full relex (lexer.md section 3 invariant).</summary>
    public class LexerRelexTests
    {
        // oldWithMarker contains exactly one '~' marking the change start; it is removed before lexing.
        // The edit replaces oldLength chars at the marker with insert.
        [Theory]
        [InlineData("SELECT 'abc~ FROM t", 0, "'")]                          // typing a closing quote
        [InlineData("/* c ~*/ SELECT 1", 2, "")]                              // deleting */
        [InlineData("SELECT ~a] FROM t", 0, "[")]                             // inserting [
        [InlineData("SELECT a~ b FROM t", 1, "")]                             // joining words by deleting a space
        [InlineData("SELECT ab~c FROM t", 0, " ")]                            // splitting a word
        [InlineData("SELECT 1 ~GO", 0, "\n")]                                 // newline before GO
        [InlineData("/* a /* ~b */ c */ x", 1, "bb")]                         // inside nested comment
        [InlineData("/* a /* b ~*/ c */ x", 2, "")]                           // deleting inner */
        [InlineData("SELECT 1~", 0, " FROM t")]                               // append at EOF
        [InlineData("~SELECT 1", 0, "-- ")]                                   // insert at offset 0
        [InlineData("~SELECT 1\nGO\nSELECT 2", 20, "x")]                      // replace everything
        [InlineData("~SELECT 1\nGO\nSELECT 2", 0, "/*")]                      // open comment at 0
        [InlineData("SELECT 1~\nGO\nSELECT 2", 1, "")]                        // delete newline before GO (via marker)
        [InlineData("SELECT 1 ~- 2", 0, "-")]                                 // make --
        [InlineData("x ~:setvar a", 0, "\n")]                                 // sqlcmd command moves to line start
        [InlineData("USE $(Db~\nGO", 1, "")]                                  // delete closing paren of $(...)
        [InlineData("SELECT ~N'x'", 1, "")]                                   // delete N prefix
        [InlineData("SELECT ~'x'", 0, "N")]                                   // insert N prefix
        [InlineData("~SELECT 1", 8, "")]                                      // delete everything
        [InlineData("~", 0, "SELECT")]                                        // insert into empty text
        [InlineData("SELECT 0x1~", 0, "F")]                                   // extend binary literal
        [InlineData("a <~ b", 0, ">")]                                        // < becomes <>
        [InlineData("SELECT \"a b~\" FROM t", 1, "")]                         // delete closing double quote
        [InlineData("SELECT [a]~]b]", 1, "")]                                 // break ]] escape
        [InlineData("SELECT * FROM ~#t", 0, "#")]                             // #t becomes ##t
        [InlineData("SELECT a\nFROM t\nWHERE x~ = 1\nGO\nSELECT 2", 0, "y")]  // typing mid-script
        [InlineData("SELECT 1\nGO~\nSELECT 2", 0, " 5")]                      // GO becomes GO 5
        [InlineData("SELECT ~'a' FROM t", 1, "\"")]                           // ' replaced by "
        [InlineData("/* a ~ SELECT 1", 0, "*/")]                              // terminating an unterminated comment
        [InlineData("SELECT 1 ~FROM t\nGO", 0, "/*")]                         // open comment mid-line
        [InlineData("SELECT ~a, b, c FROM t", 6, "")]                         // delete across several tokens
        [InlineData("SELECT 'abc~", 0, "def")]                                // grow an unterminated string at EOF
        [InlineData("SELECT 1.5e~3", 0, "-")]                                 // exponent sign
        [InlineData("a~b", 0, ".")]                                           // join/split with a dot
        [InlineData("~SELECT 1", 1, "")]                                      // delete first char
        [InlineData("SELECT Stra~\u00DFe", 0, "x")]                           // non-ASCII word
        public void Relex_equals_LexAll(string oldWithMarker, int oldLength, string insert)
        {
            int start = oldWithMarker.IndexOf('~');
            Assert.True(start >= 0);
            string oldText = oldWithMarker.Remove(start, 1);
            Assert.True(start + oldLength <= oldText.Length, "bad test data");
            string newText = oldText.Substring(0, start) + insert + oldText.Substring(start + oldLength);

            using (TokenBuffer tokens = TokenAssert.Lex(oldText))
            {
                int firstAffected = tokens.Count;
                for (int i = 0; i < tokens.Count; i++)
                {
                    if (tokens[i].End >= start)
                    {
                        firstAffected = i;
                        break;
                    }
                }

                int oldCount = tokens.Count;
                RelexResult result = Lexer.Relex(
                    new StringTextSource(newText), tokens, new TextChange(start, oldLength, insert.Length));

                using (TokenBuffer expected = TokenAssert.Lex(newText))
                {
                    TokenAssert.BuffersEqual(expected, tokens, "Relex of <" + oldText + "> -> <" + newText + ">");
                }

                Assert.True(result.FirstChangedIndex <= firstAffected,
                    "FirstChangedIndex " + result.FirstChangedIndex + " > first affected token " + firstAffected);
                Assert.Equal(tokens.Count, oldCount - result.RemovedCount + result.InsertedCount);
            }
        }

        [Fact]
        public void Relex_sequence_of_edits_stays_equal_to_LexAll()
        {
            string text = "SELECT a\nFROM t\nGO\nSELECT 'x'\nGO";
            using (TokenBuffer tokens = TokenAssert.Lex(text))
            {
                (int start, int oldLen, string ins)[] edits =
                {
                    (8, 0, ", b"),
                    (0, 0, "/* "),
                    (3, 0, "*/ "),
                    (text.Length + 6, 0, "'"),
                    (5, 10, ""),
                    (0, 0, "\n"),
                };
                foreach (var e in edits)
                {
                    string cur = text;
                    int s = e.start > cur.Length ? cur.Length : e.start;
                    int l = s + e.oldLen > cur.Length ? cur.Length - s : e.oldLen;
                    string next = cur.Substring(0, s) + e.ins + cur.Substring(s + l);
                    Lexer.Relex(new StringTextSource(next), tokens, new TextChange(s, l, e.ins.Length));
                    using (TokenBuffer expected = TokenAssert.Lex(next))
                    {
                        TokenAssert.BuffersEqual(expected, tokens, "after edit to <" + next + ">");
                    }

                    text = next;
                }
            }
        }

        [Fact]
        public void Relex_with_no_actual_change_keeps_tokens()
        {
            string text = "SELECT 1\nGO\nSELECT 2";
            using (TokenBuffer tokens = TokenAssert.Lex(text))
            using (TokenBuffer expected = TokenAssert.Lex(text))
            {
                Lexer.Relex(new StringTextSource(text), tokens, new TextChange(4, 0, 0));
                TokenAssert.BuffersEqual(expected, tokens, "no-op relex");
            }
        }

        [Fact]
        public void Relex_large_insert_grows_buffer_beyond_initial_capacity()
        {
            string text = "SELECT 1";
            string insert = string.Concat(System.Linq.Enumerable.Repeat("a, ", 3000));
            using (TokenBuffer tokens = TokenAssert.Lex(text))
            {
                string newText = text + insert;
                Lexer.Relex(new StringTextSource(newText), tokens, new TextChange(text.Length, 0, insert.Length));
                using (TokenBuffer expected = TokenAssert.Lex(newText))
                {
                    TokenAssert.BuffersEqual(expected, tokens, "grow");
                }
            }
        }
    }
}
