using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    public class ContractsTests
    {
        private static Token Tok(int start, int length, TokenKind kind = TokenKind.Word, TokenFlags flags = TokenFlags.None)
            => new Token(start, length, kind, flags, Keyword.None);

        [Fact]
        public void Token_is_12_bytes()
        {
            Assert.Equal(12, Marshal.SizeOf<Token>());
        }

        [Fact]
        public void TextSpan_basics()
        {
            var s = new TextSpan(2, 3);
            Assert.Equal(5, s.End);
            Assert.True(s.Contains(2));
            Assert.False(s.Contains(5));
            Assert.True(s.ContainsOrTouches(5));
            Assert.False(s.ContainsOrTouches(6));
            Assert.Equal(new TextSpan(2, 3), s);
            Assert.True(new TextSpan(1, 1) != s);
            Assert.Throws<ArgumentOutOfRangeException>(() => new TextSpan(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TextSpan(0, -1));
        }

        [Fact]
        public void StringTextSource_and_TextChange()
        {
            var src = new StringTextSource("hello");
            Assert.Equal(5, src.Length);
            Assert.Equal('e', src[1]);
            var buf = new char[3];
            src.CopyTo(1, buf, 0, 3);
            Assert.Equal("ell", new string(buf));
            Assert.Equal(-2, new TextChange(0, 3, 1).Delta);
        }

        [Fact]
        public void CharFold_is_culture_independent()
        {
            Assert.Equal('I', CharFold.ToUpperAscii('i'));
            Assert.Equal('1', CharFold.ToUpperAscii('1'));
            Assert.Equal('\u00C9', CharFold.ToUpperAscii('\u00E9'));
            Assert.True(CharFold.EqualsIgnoreCase('a', 'A'));
            Assert.False(CharFold.EqualsIgnoreCase('a', 'b'));
        }

        [Fact]
        public void TokenText_unquotes_and_unescapes()
        {
            var a = new StringTextSource("[a]]b]");
            var ta = Tok(0, 6, TokenKind.QuotedIdentifier);
            Assert.Equal("a]b", TokenText.GetIdentifierName(a, ta));
            Assert.Equal("[a]]b]", TokenText.GetString(a, ta));

            var b = new StringTextSource("\"x\"\"y\"");
            var tb = Tok(0, 6, TokenKind.QuotedIdentifier, TokenFlags.DoubleQuoted);
            Assert.Equal("x\"y", TokenText.GetIdentifierName(b, tb));

            var c = new StringTextSource("foo");
            Assert.Equal("foo", TokenText.GetIdentifierName(c, Tok(0, 3)));

            var d = new StringTextSource("[abc");
            Assert.Equal("abc", TokenText.GetIdentifierName(d, Tok(0, 4, TokenKind.QuotedIdentifier, TokenFlags.Unterminated)));
        }

        [Fact]
        public void TokenText_EqualsIgnoreCase()
        {
            var src = new StringTextSource("Foo [Ba]]r]");
            Assert.True(TokenText.EqualsIgnoreCase(src, Tok(0, 3), "fOO"));
            Assert.False(TokenText.EqualsIgnoreCase(src, Tok(0, 3), "fo"));
            var q = Tok(4, 7, TokenKind.QuotedIdentifier);
            Assert.True(TokenText.EqualsIgnoreCase(src, q, "ba]r"));
            Assert.False(TokenText.EqualsIgnoreCase(src, q, "ba]]r"));
            Assert.False(TokenText.EqualsIgnoreCase(src, q, "ba]"));
        }

        [Fact]
        public void MultiPartName_quotes_when_needed()
        {
            Assert.Equal("[My]]Db].dbo", new MultiPartName(new[] { "My]Db", "dbo" }).ToString());
            Assert.Equal("db..obj", new MultiPartName(new[] { "db", "", "obj" }).ToString());
            Assert.Equal("[order].[my table]", new MultiPartName(new[] { "order", "my table" }).ToString());
            Assert.Equal("[1a]", new MultiPartName(new[] { "1a" }).ToString());
            var n = new MultiPartName(new[] { "a", "b" });
            Assert.Equal(2, n.Count);
            Assert.Equal("b", n.Last);
            Assert.Equal(string.Empty, new MultiPartName(new string[0]).Last);
        }

        [Fact]
        public void TokenBuffer_add_find_and_index()
        {
            using (var buf = new TokenBuffer())
            {
                for (int i = 0; i < 3000; i++) buf.Add(Tok(i * 10, 4));
                Assert.Equal(3000, buf.Count);
                Assert.Equal(-1, new TokenBuffer().FindIndexAtOrBefore(0));
                Assert.Equal(0, buf.FindIndexAtOrBefore(0));
                Assert.Equal(0, buf.FindIndexAtOrBefore(9));
                Assert.Equal(1, buf.FindIndexAtOrBefore(10));
                Assert.Equal(2999, buf.FindIndexAtOrBefore(int.MaxValue));
                Assert.Equal(20, buf[2].Start);
                Assert.Throws<ArgumentOutOfRangeException>(() => buf[3000]);
                buf.Clear();
                Assert.Equal(0, buf.Count);
                Assert.Equal(-1, buf.FindIndexAtOrBefore(5));
            }
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(1, 3)]
        [InlineData(3, 1)]
        [InlineData(0, 0)]
        public void TokenBuffer_splice_replaces_and_shifts_tail(int removeCount, int insertCount)
        {
            using (var buf = new TokenBuffer())
            {
                for (int i = 0; i < 5; i++) buf.Add(Tok(i * 10, 2));
                var ins = new Token[insertCount];
                for (int i = 0; i < insertCount; i++) ins[i] = Tok(100 + i, 1);

                buf.Splice(1, removeCount, ins, 7);

                int tailFrom = 1 + removeCount;
                Assert.Equal(5 - removeCount + insertCount, buf.Count);
                Assert.Equal(0, buf[0].Start);
                for (int i = 0; i < insertCount; i++) Assert.Equal(100 + i, buf[1 + i].Start);
                for (int i = tailFrom; i < 5; i++) Assert.Equal((i * 10) + 7, buf[1 + insertCount + (i - tailFrom)].Start);
            }
        }

        [Fact]
        public void TokenBuffer_splice_grows()
        {
            using (var buf = new TokenBuffer())
            {
                buf.Add(Tok(0, 1));
                var ins = new Token[5000];
                for (int i = 0; i < ins.Length; i++) ins[i] = Tok(i, 1);
                buf.Splice(0, 0, ins, 0);
                Assert.Equal(5001, buf.Count);
                Assert.Equal(4999, buf[4999].Start);
            }
        }

        [Fact]
        public void CompletionContext_None_and_builder()
        {
            var none = CompletionContext.None;
            Assert.Equal(ContextKind.None, none.Kind);
            Assert.Equal(string.Empty, none.Filter);
            Assert.Empty(none.UsedNames);
            Assert.Empty(none.AllowedKeywords);
            Assert.Null(none.Qualifier);

            var b = new CompletionContext.Builder
            {
                Kind = ContextKind.Member,
                Allowed = CandidateKinds.Columns,
                Filter = "x",
                Qualifier = new MultiPartName(new[] { "o" }),
                CaretTokenIndex = 3,
            };
            var ctx = b.Build();
            Assert.Equal(ContextKind.Member, ctx.Kind);
            Assert.Equal(CandidateKinds.Columns, ctx.Allowed);
            Assert.Equal("o", ctx.Qualifier.ToString());
            Assert.Equal(3, ctx.CaretTokenIndex);
        }

        [Fact]
        public void CompletionOptions_defaults()
        {
            var o = CompletionOptions.Default;
            Assert.True(o.Ranked);
            Assert.Equal(500, o.MaxItems);
            Assert.Null(o.ErrorSink);
        }

        [Fact]
        public void DocumentState_lexes_and_relexes()
        {
            using (var doc = new DocumentState(new StringTextSource("SELECT 1")))
            {
                Assert.Equal(2, doc.Tokens.Count);
                doc.ApplyChange(new StringTextSource("SELECT 12"), new TextChange(8, 0, 1));
                Assert.Equal(2, doc.Tokens.Count);
                Assert.Equal(2, doc.Tokens[1].Length);
                Assert.Equal(1, doc.Version);
            }
        }

        private sealed class ThrowingCatalog : SsmsIntelis.Core.Catalog.ISchemaCatalog
        {
            public string DatabaseName => "db";
            public string DefaultSchema => "dbo";
            public IReadOnlyList<string> Databases => throw new InvalidOperationException("boom");
            public IReadOnlyList<string> Schemas => throw new InvalidOperationException("boom");
            public IReadOnlyList<SsmsIntelis.Core.Catalog.CatalogObject> Objects => throw new InvalidOperationException("boom");
            public bool TryGetObject(string schemaOrNull, string name, out SsmsIntelis.Core.Catalog.CatalogObject obj) => throw new InvalidOperationException("boom");
            public IReadOnlyList<SsmsIntelis.Core.Catalog.CatalogColumn> GetColumns(int objectId) => throw new InvalidOperationException("boom");
            public IReadOnlyList<SsmsIntelis.Core.Catalog.CatalogParameter> GetParameters(int objectId) => throw new InvalidOperationException("boom");
            public IReadOnlyList<SsmsIntelis.Core.Catalog.CatalogForeignKey> GetForeignKeys(int objectId) => throw new InvalidOperationException("boom");
        }

        [Fact]
        public void Facade_returns_empty_and_reports_once_when_the_catalog_throws()
        {
            var errors = new List<Exception>();
            var options = new CompletionOptions { ErrorSink = errors.Add };
            using (var doc = new DocumentState(new StringTextSource("SELECT * FROM ")))
            {
                var result = CompletionEngine.GetCompletions(doc, 14, new ThrowingCatalog(), options);
                Assert.Same(CompletionResult.Empty, result);
            }

            Assert.Single(errors);
            Assert.IsType<InvalidOperationException>(errors[0]);
        }

        [Fact]
        public void Facade_survives_null_options_and_throwing_sink()
        {
            Assert.Same(CompletionResult.Empty, CompletionEngine.GetCompletions(null, 0, null, null));
            var options = new CompletionOptions { ErrorSink = e => throw new InvalidOperationException() };
            Assert.Same(CompletionContext.None, CompletionEngine.Analyze(null, 0, options));
        }
    }
}
