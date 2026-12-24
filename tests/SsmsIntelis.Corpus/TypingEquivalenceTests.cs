using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace SsmsIntelis.Corpus
{
    /// <summary>
    /// Typing a script char by char through ApplyChange (plus 200 seeded random edits) must keep the incremental
    /// token buffer equal to a fresh LexAll (checked every 50 edits), and completion at the end must not report errors.
    /// </summary>
    [Collection("Corpus")]
    public class TypingEquivalenceTests
    {
        private const int RandomEdits = 200;
        private const int CheckEvery = 50;
        private static readonly string[] Snippets =
        {
            "SELECT ", " FROM ", "'", "N'", "/*", "*/", "--", "\r\n", "\n", " GO\n", "[", "]", "\"", "(", ")", "$(x)", ":setvar a b\n",
            "@v", "#t", ".", ",", ";", "0x1F", "1.5e3", "ü", "\t",
        };

        private readonly ITestOutputHelper _out;
        public TypingEquivalenceTests(ITestOutputHelper output) { _out = output; }

        [Fact]
        public void Typing_equivalence_repo_scripts()
        {
            Run("repo Scripts/", CorpusFiles.RepoScripts());
        }

        [SystemCorpusFact]
        public void Typing_equivalence_system_modules()
        {
            // Char-by-char typing of large system modules is quadratic; the card says "every repo script", so only a sample (<= 25 files of <= 20 KB) is typed.
            var all = CorpusFiles.SystemScripts();
            var sample = new List<string>();
            for (int i = 0; i < all.Count && sample.Count < 25; i += Math.Max(1, all.Count / 100))
                if (new FileInfo(all[i]).Length <= 20000) sample.Add(all[i]);
            Run("artifacts/corpus (sample)", sample);
        }

        private void Run(string corpus, IReadOnlyList<string> files)
        {
            Assert.NotEmpty(files);
            var failures = new List<string>();
            var errors = new ErrorCollector();
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                string text = File.ReadAllText(file);
                try { OneScript(name, text, failures, errors); }
                catch (Exception ex) when (!(ex is Xunit.Sdk.XunitException))
                {
                    failures.Add(name + ": exception outside the facade: " + ex);
                }
            }
            _out.WriteLine("[" + corpus + "] typed " + files.Count + " script(s); failures=" + failures.Count + " completion errors=" + errors.Total);
            if (failures.Count > 0 || errors.Total > 0)
            {
                var sb = new StringBuilder();
                if (failures.Count > 0)
                {
                    sb.AppendLine(failures.Count + " token-equivalence failure(s):");
                    for (int i = 0; i < Math.Min(failures.Count, 10); i++) sb.AppendLine("  " + failures[i]);
                }
                if (errors.Total > 0)
                    sb.AppendLine(errors.Total + " ErrorSink error(s) from GetCompletions at end of text:" + Environment.NewLine + errors.Describe());
                Assert.Fail(sb.ToString());
            }
        }

        private static void OneScript(string name, string text, List<string> failures, ErrorCollector errors)
        {
            var catalog = Fixture.IntelisTest;
            string current = "";
            using (var doc = new DocumentState(new StringTextSource(current)))
            {
                int edits = 0;
                // Phase 1: type char by char.
                for (int i = 0; i < text.Length; i++)
                {
                    string next = current + text[i];
                    doc.ApplyChange(new StringTextSource(next), new TextChange(current.Length, 0, 1));
                    current = next;
                    edits++;
                    if (edits % CheckEvery == 0 && !Check(name, "typing edit " + edits, doc, current, failures)) return;
                }
                if (!Check(name, "after typing", doc, current, failures)) return;
                Complete(name, doc, current, catalog, errors);

                // Phase 2: seeded random deletes / inserts.
                var rnd = new Random(Seed.From(name));
                for (int k = 1; k <= RandomEdits; k++)
                {
                    int start, oldLen, newLen;
                    string next;
                    if (current.Length > 0 && rnd.Next(2) == 0)
                    {
                        start = rnd.Next(current.Length);
                        oldLen = Math.Min(current.Length - start, 1 + rnd.Next(12));
                        newLen = 0;
                        next = current.Remove(start, oldLen);
                    }
                    else
                    {
                        start = rnd.Next(current.Length + 1);
                        oldLen = 0;
                        string ins = Snippets[rnd.Next(Snippets.Length)];
                        newLen = ins.Length;
                        next = current.Insert(start, ins);
                    }
                    doc.ApplyChange(new StringTextSource(next), new TextChange(start, oldLen, newLen));
                    current = next;
                    edits++;
                    if (edits % CheckEvery == 0 && !Check(name, "random edit " + k + " (start=" + start + ", old=" + oldLen + ", new=" + newLen + ")", doc, current, failures)) return;
                }
                if (!Check(name, "after random edits", doc, current, failures)) return;
                Complete(name, doc, current, catalog, errors);
            }
        }

        private static bool Check(string name, string when, DocumentState doc, string current, List<string> failures)
        {
            string diff = TokenCompare.Diff(doc.Tokens, current);
            if (diff == null) return true;
            failures.Add(name + " at " + when + ": " + diff);
            return false;
        }

        private static void Complete(string name, DocumentState doc, string current, Core.Catalog.ISchemaCatalog catalog, ErrorCollector errors)
        {
            var options = new CompletionOptions();
            options.ErrorSink = ex => errors.Add(ex, name + " completion at end (len " + current.Length + ")");
            CompletionEngine.GetCompletions(doc, current.Length, catalog, options);
        }
    }
}
