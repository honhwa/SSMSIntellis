using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace SsmsIntelis.Corpus
{
    /// <summary>
    /// P-03: GetCompletions must report no ErrorSink error when a script is cut at every token boundary and at every 7th offset.
    /// While CORE-005..007 are not done, failures here are NotImplementedException from the engine (the message says so).
    /// </summary>
    [Collection("Corpus")]
    public class TruncationFuzzTests
    {
        private readonly ITestOutputHelper _out;
        public TruncationFuzzTests(ITestOutputHelper output) { _out = output; }

        [Fact]
        public void Corpus_has_at_least_40_repo_scripts()
        {
            Assert.True(CorpusFiles.RepoScripts().Count >= 40, "Found " + CorpusFiles.RepoScripts().Count + " scripts under Scripts/.");
        }

        [Fact]
        public void P03_truncation_at_every_token_and_every_7th_offset_repo_scripts()
        {
            Run("repo Scripts/", CorpusFiles.RepoScripts(), int.MaxValue);
        }

        [SystemCorpusFact]
        public void P03_truncation_at_every_token_and_every_7th_offset_system_modules()
        {
            // The system corpus is large (thousands of modules, some > 100 KB). Sample it deterministically:
            // INTELIS_CORPUS_MAX_FILES (default 200) files, INTELIS_CORPUS_MAX_OFFSETS (default 300) offsets per file.
            // Set either to 0 for no limit.
            var all = CorpusFiles.SystemScripts();
            int maxFiles = EnvInt("INTELIS_CORPUS_MAX_FILES", 200);
            int maxOffsets = EnvInt("INTELIS_CORPUS_MAX_OFFSETS", 300);
            var files = new List<string>();
            if (maxFiles <= 0 || all.Count <= maxFiles) files.AddRange(all);
            else for (int i = 0; i < maxFiles; i++) files.Add(all[(int)((long)i * all.Count / maxFiles)]);
            Run("artifacts/corpus (" + files.Count + " of " + all.Count + " files, max " + maxOffsets + " offsets each)", files, maxOffsets <= 0 ? int.MaxValue : maxOffsets);
        }

        private static int EnvInt(string name, int fallback)
        {
            return int.TryParse(Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;
        }

        private static List<int> Cap(IEnumerable<int> offsets, int max)
        {
            var list = new List<int>(offsets);
            if (list.Count <= max) return list;
            var r = new List<int>(max);
            for (int i = 0; i < max; i++) r.Add(list[(int)((long)i * list.Count / max)]);
            return r;
        }

        private void Run(string corpus, IReadOnlyList<string> files, int maxOffsets)
        {
            Assert.NotEmpty(files);
            var errors = new ErrorCollector();
            var timings = new Timings();
            var catalog = Fixture.IntelisTest;
            int caretCalls = 0;

            // Warm up (JIT) so the 50 ms limit does not trip on first-call cost.
            Warmup(catalog);

            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                string name = Path.GetFileName(file);
                var offsets = Cap(OffsetSet(text), maxOffsets);
                foreach (int offset in offsets)
                {
                    // Truncation: the script is cut at 'offset' and the caret sits at the end.
                    CallOnce(text.Substring(0, offset), offset, catalog, errors, timings, name + " truncated@" + offset);
                    caretCalls++;
                }
                // Caret inside the full text at the same offsets (document built once).
                using (var doc = new DocumentState(new StringTextSource(text)))
                {
                    foreach (int offset in offsets)
                    {
                        Call(doc, offset, catalog, errors, timings, name + " caret@" + offset);
                        caretCalls++;
                    }
                }
            }

            string summary = timings.Summary(corpus) + " files=" + files.Count;
            _out.WriteLine(summary);
            Console.Error.WriteLine(summary);

            var failures = new List<string>();
            if (errors.Total > 0)
                failures.Add(errors.Total + " ErrorSink error(s) over " + caretCalls + " calls." + Environment.NewLine + errors.Describe());
            // Wall-clock outliers (GC pauses while other test projects run in parallel) are tolerated up to 3
            // unless INTELIS_PERF_ASSERT=1, which keeps the strict zero-outlier rule.
            int slowAllowed = Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1" ? 0 : 3;
            if (timings.SlowCount > slowAllowed)
                failures.Add(timings.SlowCount + " call(s) exceeded " + Timings.SlowLimitMs + " ms; first: " + timings.SlowSample);
            if (Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1" && timings.Percentile(0.99) > 10.0)
                failures.Add("INTELIS_PERF_ASSERT=1: p99 " + timings.Percentile(0.99).ToString("F3") + " ms > 10 ms.");
            if (failures.Count > 0)
                Assert.Fail(summary + Environment.NewLine + string.Join(Environment.NewLine, failures));
        }

        private static SortedSet<int> OffsetSet(string text)
        {
            var set = new SortedSet<int> { 0, text.Length };
            using (var doc = new DocumentState(new StringTextSource(text)))
            {
                for (int i = 0; i < doc.Tokens.Count; i++)
                {
                    set.Add(doc.Tokens[i].Start);
                    set.Add(doc.Tokens[i].End);
                }
            }
            for (int o = 0; o <= text.Length; o += 7) set.Add(o);
            return set;
        }

        private static void Warmup(Core.Catalog.ISchemaCatalog catalog)
        {
            var sink = new ErrorCollector();
            var t = new Timings();
            string sample = "SELECT o.OrderId FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId WHERE ";
            for (int i = 0; i < 20; i++)
                CallOnce(sample.Substring(0, sample.Length - i * 3), sample.Length - i * 3, catalog, sink, t, "warmup");
        }

        private static void CallOnce(string prefix, int caret, Core.Catalog.ISchemaCatalog catalog, ErrorCollector errors, Timings timings, string where)
        {
            using (var doc = new DocumentState(new StringTextSource(prefix)))
                Call(doc, caret, catalog, errors, timings, where);
        }

        private static void Call(DocumentState doc, int caret, Core.Catalog.ISchemaCatalog catalog, ErrorCollector errors, Timings timings, string where)
        {
            var options = new CompletionOptions();
            options.ErrorSink = ex => errors.Add(ex, where);
            long t0 = Stopwatch.GetTimestamp();
            CompletionEngine.GetCompletions(doc, caret, catalog, options);
            long t1 = Stopwatch.GetTimestamp();
            timings.Add((t1 - t0) * 1000.0 / Stopwatch.Frequency, where);
        }
    }
}
