using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;
using Xunit;

namespace SsmsIntelis.TestKit
{
    /// <summary>Caret-marker assertions over <see cref="CompletionEngine"/> (test-kit.md section 3).</summary>
    public static class CompletionAssert
    {
        /// <summary>Runs completion at the caret. Fails the test if the engine reports any error through ErrorSink (E5).</summary>
        /// <param name="textWithCaret">Text containing one marker.</param>
        /// <param name="catalog">null selects <see cref="Fixture.IntelisTest"/>; pass <see cref="Fixture.ScriptLocal"/> for script-local mode.</param>
        /// <param name="options">Options; ErrorSink is wrapped, an existing sink still gets called.</param>
        /// <param name="marker">Caret marker char.</param>
        public static CompletionResult Run(string textWithCaret, ISchemaCatalog catalog = null, CompletionOptions options = null, char marker = '|')
        {
            var (text, caret) = CaretText.Parse(textWithCaret, marker);
            ISchemaCatalog engineCatalog = catalog == null ? Fixture.IntelisTest
                : ReferenceEquals(catalog, Fixture.ScriptLocal) ? null : catalog;

            var errors = new List<Exception>();
            var opts = options ?? new CompletionOptions();
            var userSink = opts.ErrorSink;
            opts.ErrorSink = ex => { errors.Add(ex); userSink?.Invoke(ex); };

            CompletionResult result;
            DocumentState doc = null;
            try
            {
                try
                {
                    doc = Build(text);
                }
                catch (Exception ex) when (!(ex is Xunit.Sdk.XunitException))
                {
                    throw new Xunit.Sdk.XunitException("Intelis engine error while building DocumentState for \"" + textWithCaret + "\": " + ex);
                }
                result = CompletionEngine.GetCompletions(doc, caret, engineCatalog, opts);
            }
            finally
            {
                doc?.Dispose();
                opts.ErrorSink = userSink;
            }

            if (errors.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append("Intelis engine error: ").Append(errors.Count).Append(" exception(s) reported via ErrorSink (E5) for \"")
                  .Append(textWithCaret).Append("\".");
                foreach (var e in errors) sb.AppendLine().Append(e);
                throw new Xunit.Sdk.XunitException(sb.ToString());
            }
            return result;
        }

        /// <summary>All expected display texts are present (Ordinal).</summary>
        public static void Contains(string textWithCaret, params string[] expectedDisplayTexts) => Contains(textWithCaret, null, expectedDisplayTexts);

        /// <inheritdoc cref="Contains(string,string[])" />
        public static void Contains(string textWithCaret, ISchemaCatalog catalog, params string[] expectedDisplayTexts)
        {
            var names = Names(Run(textWithCaret, catalog));
            var missing = new List<string>();
            foreach (var e in expectedDisplayTexts)
                if (!names.Contains(e)) missing.Add(e);
            if (missing.Count > 0)
                Assert.Fail(Describe(textWithCaret, "missing item(s): " + string.Join(", ", missing), names));
        }

        /// <summary>None of the given display texts is present (Ordinal).</summary>
        public static void DoesNotContain(string textWithCaret, params string[] unexpected) => DoesNotContain(textWithCaret, null, unexpected);

        /// <inheritdoc cref="DoesNotContain(string,string[])" />
        public static void DoesNotContain(string textWithCaret, ISchemaCatalog catalog, params string[] unexpected)
        {
            var names = Names(Run(textWithCaret, catalog));
            var found = new List<string>();
            foreach (var u in unexpected)
                if (names.Contains(u)) found.Add(u);
            if (found.Count > 0)
                Assert.Fail(Describe(textWithCaret, "unexpected item(s) present: " + string.Join(", ", found), names));
        }

        /// <summary>The result has no items.</summary>
        public static void Empty(string textWithCaret) => Empty(textWithCaret, null);

        /// <inheritdoc cref="Empty(string)" />
        public static void Empty(string textWithCaret, ISchemaCatalog catalog)
        {
            var r = Run(textWithCaret, catalog);
            if (r.Items.Count != 0)
                Assert.Fail(Describe(textWithCaret, "expected no items", Names(r)));
        }

        /// <summary>The first item has this display text (Ordinal).</summary>
        public static void First(string textWithCaret, string expectedFirst) => First(textWithCaret, null, expectedFirst);

        /// <inheritdoc cref="First(string,string)" />
        public static void First(string textWithCaret, ISchemaCatalog catalog, string expectedFirst)
        {
            var r = Run(textWithCaret, catalog);
            if (r.Items.Count == 0 || !string.Equals(r.Items[0].DisplayText, expectedFirst, StringComparison.Ordinal))
                Assert.Fail(Describe(textWithCaret, "expected first item '" + expectedFirst + "'", Names(r)));
        }

        /// <summary>Every given item is present and they appear in this relative order.</summary>
        public static void Order(string textWithCaret, params string[] relativeOrder) => Order(textWithCaret, null, relativeOrder);

        /// <inheritdoc cref="Order(string,string[])" />
        public static void Order(string textWithCaret, ISchemaCatalog catalog, params string[] relativeOrder)
        {
            var r = Run(textWithCaret, catalog);
            int previous = -1;
            string previousName = null;
            foreach (var name in relativeOrder)
            {
                int index = -1;
                for (int i = 0; i < r.Items.Count; i++)
                    if (string.Equals(r.Items[i].DisplayText, name, StringComparison.Ordinal)) { index = i; break; }
                if (index < 0)
                    Assert.Fail(Describe(textWithCaret, "item '" + name + "' missing", Names(r)));
                if (index < previous)
                    Assert.Fail(Describe(textWithCaret, "'" + name + "' must come after '" + previousName + "'", Names(r)));
                previous = index;
                previousName = name;
            }
        }

        /// <summary>The analyzed context kind equals <paramref name="kind"/>.</summary>
        public static void ContextIs(string textWithCaret, ContextKind kind) => ContextIs(textWithCaret, null, kind);

        /// <inheritdoc cref="ContextIs(string,ContextKind)" />
        public static void ContextIs(string textWithCaret, ISchemaCatalog catalog, ContextKind kind)
        {
            var actual = Run(textWithCaret, catalog).Context.Kind;
            if (actual != kind)
                Assert.Fail("Caret text \"" + textWithCaret + "\": expected context " + kind + " but was " + actual + ".");
        }

        /// <summary>The context allows all of <paramref name="mustHave"/> and none of <paramref name="mustNotHave"/>.</summary>
        public static void Allows(string textWithCaret, CandidateKinds mustHave, CandidateKinds mustNotHave = CandidateKinds.None) => Allows(textWithCaret, null, mustHave, mustNotHave);

        /// <inheritdoc cref="Allows(string,CandidateKinds,CandidateKinds)" />
        public static void Allows(string textWithCaret, ISchemaCatalog catalog, CandidateKinds mustHave, CandidateKinds mustNotHave = CandidateKinds.None)
        {
            var allowed = Run(textWithCaret, catalog).Context.Allowed;
            if ((allowed & mustHave) != mustHave)
                Assert.Fail("Caret text \"" + textWithCaret + "\": allowed " + allowed + " lacks " + (mustHave & ~allowed) + ".");
            if ((allowed & mustNotHave) != CandidateKinds.None)
                Assert.Fail("Caret text \"" + textWithCaret + "\": allowed " + allowed + " must not include " + (allowed & mustNotHave) + ".");
        }

        /// <summary>The text covered by the context's ReplaceSpan equals <paramref name="expectedReplacedText"/>.</summary>
        public static void ReplaceText(string textWithCaret, string expectedReplacedText) => ReplaceText(textWithCaret, null, expectedReplacedText);

        /// <inheritdoc cref="ReplaceText(string,string)" />
        public static void ReplaceText(string textWithCaret, ISchemaCatalog catalog, string expectedReplacedText)
        {
            var (text, _) = CaretText.Parse(textWithCaret);
            var span = Run(textWithCaret, catalog).Context.ReplaceSpan;
            if (span.Start < 0 || span.End > text.Length)
                Assert.Fail("Caret text \"" + textWithCaret + "\": ReplaceSpan " + span.Start + "+" + span.Length + " is outside the text.");
            string actual = text.Substring(span.Start, span.Length);
            if (!string.Equals(actual, expectedReplacedText, StringComparison.Ordinal))
                Assert.Fail("Caret text \"" + textWithCaret + "\": expected replaced text '" + expectedReplacedText + "' but was '" + actual + "'.");
        }

        /// <summary>The item with this display text has the given detail.</summary>
        public static void ItemDetail(string textWithCaret, string displayText, string expectedDetail) => ItemDetail(textWithCaret, null, displayText, expectedDetail);

        /// <inheritdoc cref="ItemDetail(string,string,string)" />
        public static void ItemDetail(string textWithCaret, ISchemaCatalog catalog, string displayText, string expectedDetail)
        {
            var item = FindItem(textWithCaret, catalog, displayText);
            if (!string.Equals(item.Detail, expectedDetail, StringComparison.Ordinal))
                Assert.Fail("Caret text \"" + textWithCaret + "\": item '" + displayText + "' detail expected '" + expectedDetail + "' but was '" + item.Detail + "'.");
        }

        /// <summary>The item with this display text inserts the given text.</summary>
        public static void ItemInsertText(string textWithCaret, string displayText, string expectedInsertText) => ItemInsertText(textWithCaret, null, displayText, expectedInsertText);

        /// <inheritdoc cref="ItemInsertText(string,string,string)" />
        public static void ItemInsertText(string textWithCaret, ISchemaCatalog catalog, string displayText, string expectedInsertText)
        {
            var item = FindItem(textWithCaret, catalog, displayText);
            if (!string.Equals(item.InsertText, expectedInsertText, StringComparison.Ordinal))
                Assert.Fail("Caret text \"" + textWithCaret + "\": item '" + displayText + "' insert text expected '" + expectedInsertText + "' but was '" + item.InsertText + "'.");
        }

        private static CompletionItem FindItem(string textWithCaret, ISchemaCatalog catalog, string displayText)
        {
            var r = Run(textWithCaret, catalog);
            foreach (var item in r.Items)
                if (string.Equals(item.DisplayText, displayText, StringComparison.Ordinal)) return item;
            Assert.Fail(Describe(textWithCaret, "item '" + displayText + "' missing", Names(r)));
            return null;
        }

        private static HashSet<string> Names(CompletionResult r)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in r.Items) set.Add(item.DisplayText);
            return set;
        }

        private static string Describe(string textWithCaret, string problem, HashSet<string> names)
        {
            const int Max = 25;
            var shown = new List<string>();
            foreach (var n in names)
            {
                if (shown.Count == Max) { shown.Add("..."); break; }
                shown.Add(n);
            }
            return "Caret text \"" + textWithCaret + "\": " + problem + ". Items (" + names.Count + "): " + string.Join(", ", shown);
        }

        private static DocumentState Build(string text)
        {
            if (Environment.GetEnvironmentVariable("INTELIS_TEST_INCREMENTAL") != "1")
                return new DocumentState(new StringTextSource(text));

            // Incremental mode: type the text char by char, then compare with a fresh full lex.
            var doc = new DocumentState(new StringTextSource(string.Empty));
            try
            {
                for (int i = 0; i < text.Length; i++)
                    doc.ApplyChange(new StringTextSource(text.Substring(0, i + 1)), new TextChange(i, 0, 1));

                using (var fresh = new TokenBuffer())
                {
                    Lexer.LexAll(new StringTextSource(text), fresh);
                    Assert.Equal(fresh.Count, doc.Tokens.Count);
                    for (int i = 0; i < fresh.Count; i++)
                    {
                        ref readonly Token a = ref fresh[i];
                        ref readonly Token b = ref doc.Tokens[i];
                        if (a.Start != b.Start || a.Length != b.Length || a.Kind != b.Kind || a.Flags != b.Flags || a.Keyword != b.Keyword)
                            Assert.Fail("Incremental token " + i + " differs from full lex: (" + b.Start + "," + b.Length + "," + b.Kind + ") vs (" + a.Start + "," + a.Length + "," + a.Kind + ").");
                    }
                }
                return doc;
            }
            catch
            {
                doc.Dispose();
                throw;
            }
        }
    }
}
