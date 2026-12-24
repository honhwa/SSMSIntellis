using System.Globalization;
using System.Threading;
using SsmsIntelis.Core.Lexing;
using Xunit;
using F = SsmsIntelis.Core.Lexing.TokenFlags;
using K = SsmsIntelis.Core.Lexing.TokenKind;

namespace SsmsIntelis.Core.Tests.Lexing
{
    /// <summary>TEST-002: token rules of lexer.md section 2 and the section 6 examples.</summary>
    public class LexerTokenTests
    {
        private const F NL = F.PrecededByNewline;
        private const F R = F.Reserved;

        // ---- Section 6 examples (one test per row) ----

        [Fact]
        public void S6_01_quoted_identifier_with_bracket_escape() =>
            TokenAssert.Tokens("SELECT [a]]b] FROM t",
                (K.Word, "SELECT", R | NL),
                (K.QuotedIdentifier, "[a]]b]", F.None),
                (K.Word, "FROM", R),
                (K.Word, "t", F.None));

        [Fact]
        public void S6_02_national_string_with_escape() =>
            TokenAssert.Tokens("N'it''s'", (K.UnicodeString, "N'it''s'", F.NationalPrefix | NL));

        [Fact]
        public void S6_03_unterminated_string() =>
            TokenAssert.Tokens("'abc", (K.String, "'abc", F.Unterminated | NL));

        [Fact]
        public void S6_04_nested_block_comment() =>
            TokenAssert.Tokens("/* a /* b */ c */ x",
                (K.BlockComment, "/* a /* b */ c */", NL),
                (K.Word, "x", F.None));

        [Fact]
        public void S6_05_unterminated_nested_block_comment() =>
            TokenAssert.Tokens("/* a /* b */", (K.BlockComment, "/* a /* b */", F.Unterminated | NL));

        [Fact]
        public void S6_06_go_with_count_and_comment() =>
            TokenAssert.Tokens("SELECT 1\nGO 5 -- x\nSELECT 2",
                (K.Word, "SELECT", R | NL),
                (K.Number, "1", F.None),
                (K.BatchSeparator, "GO 5", NL),
                (K.LineComment, "-- x", F.None),
                (K.Word, "SELECT", R | NL),
                (K.Number, "2", F.None));

        [Fact]
        public void S6_07_go_not_first_on_line_is_a_word()
        {
            TokenAssert.Tokens("SELECT go FROM t",
                (K.Word, "SELECT", R | NL),
                (K.Word, "go", F.None),
                (K.Word, "FROM", R),
                (K.Word, "t", F.None));
            TokenAssert.KeywordAt("SELECT go FROM t", 1, Keyword.None);
        }

        [Fact]
        public void S6_08_indented_go() =>
            TokenAssert.Tokens("  GO", (K.BatchSeparator, "GO", NL));

        [Fact]
        public void S6_09_sqlcmd_command_and_variable() =>
            TokenAssert.Tokens(":setvar Db Test\nUSE $(Db)",
                (K.SqlCmdCommand, ":setvar Db Test", NL),
                (K.Word, "USE", R | NL),
                (K.SqlCmdVariable, "$(Db)", F.None));

        [Fact]
        public void S6_10_unterminated_sqlcmd_variable() =>
            TokenAssert.Tokens("$(Db", (K.SqlCmdVariable, "$(Db", F.Unterminated | NL));

        [Fact]
        public void S6_11_variables_and_temp_tables() =>
            TokenAssert.Tokens("@x @@ROWCOUNT @ #t ##g",
                (K.Variable, "@x", NL),
                (K.SystemVariable, "@@ROWCOUNT", F.None),
                (K.Variable, "@", F.None),
                (K.Word, "#t", F.TempTable),
                (K.Word, "##g", F.GlobalTempTable));

        [Fact]
        public void S6_12_binary_and_numbers() =>
            TokenAssert.Tokens("0x 0x1F 1.5e-3 .5 $10",
                (K.Binary, "0x", NL),
                (K.Binary, "0x1F", F.None),
                (K.Number, "1.5e-3", F.None),
                (K.Number, ".5", F.None),
                (K.Number, "$10", F.None));

        [Fact]
        public void S6_13_double_colon_dot_operator() =>
            TokenAssert.Tokens("a::b a.b a<>b",
                (K.Word, "a", NL),
                (K.DoubleColon, "::", F.None),
                (K.Word, "b", F.None),
                (K.Word, "a", F.None),
                (K.Dot, ".", F.None),
                (K.Word, "b", F.None),
                (K.Word, "a", F.None),
                (K.Operator, "<>", F.None),
                (K.Word, "b", F.None));

        [Fact]
        public void S6_14_non_ascii_letters_are_plain_words()
        {
            TokenAssert.Tokens("Stra\u00DFe gr\u00F6\u00DFe",
                (K.Word, "Stra\u00DFe", NL),
                (K.Word, "gr\u00F6\u00DFe", F.None));
            TokenAssert.KeywordAt("Stra\u00DFe gr\u00F6\u00DFe", 0, Keyword.None);
            TokenAssert.KeywordAt("Stra\u00DFe gr\u00F6\u00DFe", 1, Keyword.None);
        }

        [Theory]
        [InlineData("tr-TR")]
        [InlineData("de-DE")]
        public void S6_15_P13_keyword_lookup_is_culture_independent(string culture)
        {
            CultureInfo old = Thread.CurrentThread.CurrentCulture;
            CultureInfo oldUi = Thread.CurrentThread.CurrentUICulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                Thread.CurrentThread.CurrentUICulture = new CultureInfo(culture);
                TokenAssert.Tokens("select", (K.Word, "select", R | NL));
                TokenAssert.KeywordAt("select", 0, Keyword.SELECT);
                TokenAssert.KeywordAt("insert", 0, Keyword.INSERT);
                TokenAssert.KeywordAt("identity", 0, Keyword.IDENTITY);
                TokenAssert.KeywordAt("INSERT", 0, Keyword.INSERT);
                TokenAssert.KeywordAt("IDENTITY", 0, Keyword.IDENTITY);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = old;
                Thread.CurrentThread.CurrentUICulture = oldUi;
            }
        }

        // ---- Section 2 token table: positive cases ----

        [Fact]
        public void S2_line_comment_excludes_newline() =>
            TokenAssert.Tokens("-- hi\nx",
                (K.LineComment, "-- hi", NL),
                (K.Word, "x", NL));

        [Fact]
        public void S2_line_comment_to_eof() =>
            TokenAssert.Tokens("x -- tail", (K.Word, "x", NL), (K.LineComment, "-- tail", F.None));

        [Fact]
        public void S2_block_comment_simple() =>
            TokenAssert.Tokens("/* a */", (K.BlockComment, "/* a */", NL));

        [Fact]
        public void S2_block_comment_spans_lines() =>
            TokenAssert.Tokens("/* a\nb */ x", (K.BlockComment, "/* a\nb */", NL), (K.Word, "x", F.None));

        [Fact]
        public void S2_unicode_string_lowercase_prefix() =>
            TokenAssert.Tokens("n'x'", (K.UnicodeString, "n'x'", F.NationalPrefix | NL));

        [Fact]
        public void S2_string_with_escape() =>
            TokenAssert.Tokens("'a''b'", (K.String, "'a''b'", NL));

        [Fact]
        public void S2_empty_string() =>
            TokenAssert.Tokens("''", (K.String, "''", NL));

        [Fact]
        public void S2_string_spans_lines() =>
            TokenAssert.Tokens("'a\nb' x", (K.String, "'a\nb'", NL), (K.Word, "x", F.None));

        [Fact]
        public void S2_quoted_identifier_simple() =>
            TokenAssert.Tokens("[a b]", (K.QuotedIdentifier, "[a b]", NL));

        [Fact]
        public void S2_quoted_identifier_allows_newline() =>
            TokenAssert.Tokens("[a\nb]", (K.QuotedIdentifier, "[a\nb]", NL));

        [Fact]
        public void S2_double_quoted_identifier() =>
            TokenAssert.Tokens("\"a\"", (K.QuotedIdentifier, "\"a\"", F.DoubleQuoted | NL));

        [Fact]
        public void S2_double_quoted_identifier_with_escape() =>
            TokenAssert.Tokens("\"a\"\"b\"", (K.QuotedIdentifier, "\"a\"\"b\"", F.DoubleQuoted | NL));

        [Fact]
        public void S2_sqlcmd_variable() =>
            TokenAssert.Tokens("$(Db)", (K.SqlCmdVariable, "$(Db)", NL));

        [Fact]
        public void S2_sqlcmd_command_with_arguments() =>
            TokenAssert.Tokens(":r file.sql", (K.SqlCmdCommand, ":r file.sql", NL));

        [Fact]
        public void S2_sqlcmd_command_connect() =>
            TokenAssert.Tokens("x\n:connect srv\ny",
                (K.Word, "x", NL),
                (K.SqlCmdCommand, ":connect srv", NL),
                (K.Word, "y", NL));

        [Fact]
        public void S2_sqlcmd_command_after_indentation() =>
            TokenAssert.Tokens("  :setvar x 1", (K.SqlCmdCommand, ":setvar x 1", NL));

        [Fact]
        public void S2_system_variable() =>
            TokenAssert.Tokens("@@VERSION", (K.SystemVariable, "@@VERSION", NL));

        [Fact]
        public void S2_variable() =>
            TokenAssert.Tokens("@id_1", (K.Variable, "@id_1", NL));

        [Fact]
        public void S2_lone_at_is_variable() =>
            TokenAssert.Tokens("@", (K.Variable, "@", NL));

        [Fact]
        public void S2_temp_table() =>
            TokenAssert.Tokens("#tmp", (K.Word, "#tmp", F.TempTable | NL));

        [Fact]
        public void S2_global_temp_table() =>
            TokenAssert.Tokens("##tmp", (K.Word, "##tmp", F.GlobalTempTable | NL));

        [Fact]
        public void S2_word_with_underscore_and_trailing_special_chars() =>
            TokenAssert.Tokens("_a1@#$ x", (K.Word, "_a1@#$", NL), (K.Word, "x", F.None));

        [Fact]
        public void S2_keyword_sets_keyword_and_reserved_flag()
        {
            TokenAssert.Tokens("select", (K.Word, "select", R | NL));
            TokenAssert.KeywordAt("select", 0, Keyword.SELECT);
        }

        [Fact]
        public void S2_non_reserved_keyword_has_no_reserved_flag()
        {
            TokenAssert.Tokens("APPLY", (K.Word, "APPLY", NL));
            TokenAssert.KeywordAt("APPLY", 0, Keyword.APPLY);
        }

        [Fact]
        public void S2_binary_literal() =>
            TokenAssert.Tokens("0XaB", (K.Binary, "0XaB", NL));

        [Fact]
        public void S2_integer_number() =>
            TokenAssert.Tokens("42", (K.Number, "42", NL));

        [Fact]
        public void S2_decimal_number() =>
            TokenAssert.Tokens("3.14", (K.Number, "3.14", NL));

        [Fact]
        public void S2_exponent_number() =>
            TokenAssert.Tokens("1e5 2E+3", (K.Number, "1e5", NL), (K.Number, "2E+3", F.None));

        [Fact]
        public void S2_money_number() =>
            TokenAssert.Tokens("$12.50", (K.Number, "$12.50", NL));

        [Fact]
        public void S2_double_colon() =>
            TokenAssert.Tokens("::", (K.DoubleColon, "::", NL));

        [Fact]
        public void S2_dot_not_followed_by_digit() =>
            TokenAssert.Tokens("a.b", (K.Word, "a", NL), (K.Dot, ".", F.None), (K.Word, "b", F.None));

        [Theory]
        [InlineData(",", K.Comma)]
        [InlineData(";", K.Semicolon)]
        [InlineData("(", K.OpenParen)]
        [InlineData(")", K.CloseParen)]
        [InlineData("*", K.Star)]
        [InlineData("=", K.Equals)]
        public void S2_single_char_punctuation(string text, K kind) =>
            TokenAssert.Tokens(text, (kind, text, NL));

        [Theory]
        [InlineData("<>")]
        [InlineData("!=")]
        [InlineData("<=")]
        [InlineData(">=")]
        [InlineData("!<")]
        [InlineData("!>")]
        [InlineData("+=")]
        [InlineData("-=")]
        [InlineData("*=")]
        [InlineData("/=")]
        [InlineData("%=")]
        [InlineData("&=")]
        [InlineData("|=")]
        [InlineData("^=")]
        [InlineData("||")]
        public void S2_two_char_operators_longest_match(string op) =>
            TokenAssert.Tokens(op, (K.Operator, op, NL));

        [Theory]
        [InlineData("+")]
        [InlineData("-")]
        [InlineData("/")]
        [InlineData("%")]
        [InlineData("&")]
        [InlineData("|")]
        [InlineData("^")]
        [InlineData("~")]
        [InlineData("<")]
        [InlineData(">")]
        [InlineData("!")]
        public void S2_single_char_operators(string op) =>
            TokenAssert.Tokens(op, (K.Operator, op, NL));

        [Theory]
        [InlineData("?")]
        [InlineData("`")]
        [InlineData("\0")]
        public void S2_invalid_single_char(string text) =>
            TokenAssert.Tokens(text, (K.Invalid, text, NL));

        [Fact]
        public void S2_colon_mid_line_is_not_a_sqlcmd_command() =>
            TokenAssert.Tokens("SELECT 1 :setvar",
                (K.Word, "SELECT", R | NL),
                (K.Number, "1", F.None),
                (K.Invalid, ":", F.None),
                (K.Word, "setvar", F.None));

        [Fact]
        public void S2_empty_text_has_no_tokens() => TokenAssert.Tokens("");

        [Fact]
        public void S2_whitespace_only_has_no_tokens() => TokenAssert.Tokens(" \t\r\n  ");

        [Fact]
        public void S2_whitespace_is_not_stored() =>
            TokenAssert.Tokens("a   \t b", (K.Word, "a", NL), (K.Word, "b", F.None));

        // ---- Section 2 token table: Unterminated cases ----

        [Fact]
        public void S2_unterminated_block_comment() =>
            TokenAssert.Tokens("/* a", (K.BlockComment, "/* a", F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_unicode_string() =>
            TokenAssert.Tokens("N'abc", (K.UnicodeString, "N'abc", F.NationalPrefix | F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_string_ending_in_escaped_quote() =>
            TokenAssert.Tokens("'a''", (K.String, "'a''", F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_quoted_identifier() =>
            TokenAssert.Tokens("[abc", (K.QuotedIdentifier, "[abc", F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_quoted_identifier_runs_through_newlines() =>
            TokenAssert.Tokens("[abc\nSELECT", (K.QuotedIdentifier, "[abc\nSELECT", F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_double_quoted_identifier() =>
            TokenAssert.Tokens("\"abc", (K.QuotedIdentifier, "\"abc", F.DoubleQuoted | F.Unterminated | NL));

        [Fact]
        public void S2_unterminated_sqlcmd_variable_ends_at_line_end() =>
            TokenAssert.Tokens("$(Db\nx",
                (K.SqlCmdVariable, "$(Db", F.Unterminated | NL),
                (K.Word, "x", NL));

        // ---- PrecededByNewline rules ----

        [Fact]
        public void NL_first_token_has_flag() =>
            TokenAssert.Tokens("a", (K.Word, "a", NL));

        [Fact]
        public void NL_first_token_has_flag_even_after_leading_spaces() =>
            TokenAssert.Tokens("   a", (K.Word, "a", NL));

        [Fact]
        public void NL_same_line_token_has_no_flag() =>
            TokenAssert.Tokens("a b", (K.Word, "a", NL), (K.Word, "b", F.None));

        [Fact]
        public void NL_lf() =>
            TokenAssert.Tokens("a\nb", (K.Word, "a", NL), (K.Word, "b", NL));

        [Fact]
        public void NL_cr_alone() =>
            TokenAssert.Tokens("a\rb", (K.Word, "a", NL), (K.Word, "b", NL));

        [Fact]
        public void NL_crlf() =>
            TokenAssert.Tokens("a\r\nb", (K.Word, "a", NL), (K.Word, "b", NL));

        [Fact]
        public void NL_blank_lines_and_indent() =>
            TokenAssert.Tokens("a\n\n   b", (K.Word, "a", NL), (K.Word, "b", NL));

        [Fact]
        public void NL_newline_inside_block_comment_does_not_flag_following_token() =>
            TokenAssert.Tokens("a /* x\ny */ b",
                (K.Word, "a", NL),
                (K.BlockComment, "/* x\ny */", F.None),
                (K.Word, "b", F.None));

        [Fact]
        public void NL_token_after_line_comment_is_flagged() =>
            TokenAssert.Tokens("a -- c\nb",
                (K.Word, "a", NL),
                (K.LineComment, "-- c", F.None),
                (K.Word, "b", NL));

        // ---- GO-line rules ----

        [Fact]
        public void GO_plain() =>
            TokenAssert.Tokens("GO", (K.BatchSeparator, "GO", NL));

        [Fact]
        public void GO_lowercase_with_count() =>
            TokenAssert.Tokens("go 3", (K.BatchSeparator, "go 3", NL));

        [Fact]
        public void GO_with_trailing_comment() =>
            TokenAssert.Tokens("GO -- c",
                (K.BatchSeparator, "GO", NL),
                (K.LineComment, "-- c", F.None));

        [Fact]
        public void GO_indented() =>
            TokenAssert.Tokens("  GO", (K.BatchSeparator, "GO", NL));

        [Fact]
        public void GO_followed_by_semicolon_is_not_a_separator() =>
            TokenAssert.Tokens("GO;",
                (K.Word, "GO", NL),
                (K.Semicolon, ";", F.None));

        [Fact]
        public void GO_after_select_is_not_a_separator() =>
            TokenAssert.Tokens("SELECT GO",
                (K.Word, "SELECT", R | NL),
                (K.Word, "GO", F.None));

        [Fact]
        public void GO_followed_by_word_is_not_a_separator() =>
            TokenAssert.Tokens("GO x",
                (K.Word, "GO", NL),
                (K.Word, "x", F.None));

        [Fact]
        public void GO_on_its_own_line_between_statements() =>
            TokenAssert.Tokens("SELECT 1\nGO\nSELECT 2",
                (K.Word, "SELECT", R | NL),
                (K.Number, "1", F.None),
                (K.BatchSeparator, "GO", NL),
                (K.Word, "SELECT", R | NL),
                (K.Number, "2", F.None));

        [Fact]
        public void GO_is_not_a_keyword()
        {
            TokenAssert.KeywordAt("SELECT 1\nGO", 2, Keyword.None);
        }

        [Fact]
        public void GO_with_crlf_line_endings() =>
            TokenAssert.Tokens("a\r\nGO\r\nb",
                (K.Word, "a", NL),
                (K.BatchSeparator, "GO", NL),
                (K.Word, "b", NL));

        [Fact]
        public void GO_after_block_comment_on_same_line_is_not_first_on_line() =>
            TokenAssert.Tokens("/* c */ GO",
                (K.BlockComment, "/* c */", NL),
                (K.Word, "GO", F.None));

        // ---- sqlcmd command only at line start ----

        [Fact]
        public void SqlCmd_at_text_start() =>
            TokenAssert.Tokens(":setvar a b", (K.SqlCmdCommand, ":setvar a b", NL));

        [Fact]
        public void SqlCmd_not_after_a_token_on_the_same_line() =>
            TokenAssert.Tokens("x :r f",
                (K.Word, "x", NL),
                (K.Invalid, ":", F.None),
                (K.Word, "r", F.None),
                (K.Word, "f", F.None));

        [Fact]
        public void SqlCmd_command_ends_at_line_end()
        {
            TokenAssert.Tokens(":r a.sql\nSELECT 1",
                (K.SqlCmdCommand, ":r a.sql", NL),
                (K.Word, "SELECT", R | NL),
                (K.Number, "1", F.None));
        }

        // ---- Keyword flags ----

        [Fact]
        public void Keyword_SELECT_is_reserved()
        {
            TokenAssert.Tokens("SELECT", (K.Word, "SELECT", R | NL));
            TokenAssert.KeywordAt("SELECT", 0, Keyword.SELECT);
        }

        [Fact]
        public void Keyword_APPLY_is_not_reserved()
        {
            TokenAssert.Tokens("APPLY", (K.Word, "APPLY", NL));
            TokenAssert.KeywordAt("APPLY", 0, Keyword.APPLY);
        }

        [Fact]
        public void Keyword_non_keyword_word_has_none()
        {
            TokenAssert.Tokens("Orders", (K.Word, "Orders", NL));
            TokenAssert.KeywordAt("Orders", 0, Keyword.None);
        }

        [Fact]
        public void Keyword_longer_than_32_chars_is_not_a_keyword()
        {
            string word = new string('a', 40);
            TokenAssert.Tokens(word, (K.Word, word, NL));
            TokenAssert.KeywordAt(word, 0, Keyword.None);
        }

        [Fact]
        public void Keyword_prefix_of_keyword_is_not_a_keyword()
        {
            TokenAssert.Tokens("selec selects", (K.Word, "selec", NL), (K.Word, "selects", F.None));
            TokenAssert.KeywordAt("selec selects", 0, Keyword.None);
            TokenAssert.KeywordAt("selec selects", 1, Keyword.None);
        }
    }
}
