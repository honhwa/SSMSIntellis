using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;
using Xunit.Abstractions;

namespace SsmsIntelis.Corpus
{
    /// <summary>
    /// TEST-006 / Phase 4: for every truncation point of every corpus script (every token boundary and every 7th offset),
    /// every returned item that has an <see cref="InsertPlan"/> must have valid spans and caret, resolving it must not throw,
    /// and it must take less than 10 ms. All expanders and the default snippets are on.
    /// </summary>
    [Collection("Corpus")]
    public class Phase4PlanFuzzTests
    {
        private const double PlanLimitMs = 10.0;
        private readonly ITestOutputHelper _out;
        public Phase4PlanFuzzTests(ITestOutputHelper output) { _out = output; }

        [Fact]
        public void Phase4_plans_are_valid_at_every_truncation_point_of_repo_scripts()
        {
            Run("repo Scripts/", CorpusFiles.RepoScripts());
        }

        private sealed class Stats
        {
            public int Calls, Items, Plans, Slow;
            public string SlowSample;
            public readonly List<string> Failures = new List<string>();
            public void Fail(string msg) { if (Failures.Count < 20) Failures.Add(msg); else Failures.Add(null); }
        }

        private void Run(string corpus, IReadOnlyList<string> files)
        {
            Assert.NotEmpty(files);
            var catalog = Fixture.IntelisTest;
            var stats = new Stats();
            Func<string, string> vars = n => "V";

            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                string name = Path.GetFileName(file);
                var offsets = OffsetSet(text);
                foreach (int offset in offsets)
                {
                    using (var doc = new DocumentState(new StringTextSource(text.Substring(0, offset))))
                        Check(doc, offset, catalog, vars, stats, name + " truncated@" + offset);
                }
                using (var doc = new DocumentState(new StringTextSource(text)))
                {
                    foreach (int offset in offsets)
                        Check(doc, offset, catalog, vars, stats, name + " caret@" + offset);
                }
            }

            string summary = "[" + corpus + "] Phase4 plans: calls=" + stats.Calls + " items=" + stats.Items + " withPlan=" + stats.Plans + " slow(>" + PlanLimitMs + "ms)=" + stats.Slow + " files=" + files.Count;
            _out.WriteLine(summary);
            Console.Error.WriteLine(summary);

            Assert.True(stats.Plans > 0, "No item with a Plan was produced over the whole corpus; the check proved nothing. " + summary);
            // Wall-clock outliers (GC pauses while other test projects run in parallel) are tolerated up to 3 unless INTELIS_PERF_ASSERT=1.
            int slowAllowed = Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1" ? 0 : 3;
            if (stats.Slow > slowAllowed) stats.Failures.Add(stats.Slow + " plan resolution(s) took more than " + PlanLimitMs + " ms; first: " + stats.SlowSample);
            if (stats.Failures.Count > 0)
                Assert.Fail(summary + Environment.NewLine + string.Join(Environment.NewLine, stats.Failures.FindAll(f => f != null)));
        }

        private static void Check(DocumentState doc, int caret, SsmsIntelis.Core.Catalog.ISchemaCatalog catalog, Func<string, string> vars, Stats stats, string where)
        {
            var options = new CompletionOptions();
            options.Snippets = SnippetCatalog.Default;
            options.SnippetVariable = vars;
            options.ErrorSink = ex => stats.Fail("ErrorSink at " + where + ": " + ex);
            CompletionResult result;
            try
            {
                result = CompletionEngine.GetCompletions(doc, caret, catalog, options);
            }
            catch (Exception ex)
            {
                stats.Fail("GetCompletions threw at " + where + ": " + ex);
                return;
            }

            stats.Calls++;
            for (int i = 0; i < result.Items.Count; i++)
            {
                CompletionItem item = result.Items[i];
                stats.Items++;
                InsertPlan plan;
                long t0 = Stopwatch.GetTimestamp();
                try
                {
                    plan = item.Plan;
                }
                catch (Exception ex)
                {
                    stats.Fail("Plan threw for '" + item.DisplayText + "' at " + where + ": " + ex);
                    continue;
                }
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (plan == null) continue;
                stats.Plans++;
                if (ms > PlanLimitMs)
                {
                    stats.Slow++;
                    if (stats.SlowSample == null) stats.SlowSample = ms.ToString("F1") + " ms for '" + item.DisplayText + "' at " + where;
                }

                string problem = Validate(item, plan, result.Context.ReplaceSpan, doc.Text.Length);
                if (problem != null) stats.Fail(problem + " for '" + item.DisplayText + "' at " + where);
            }
        }

        private static string Validate(CompletionItem item, InsertPlan plan, TextSpan replace, int docLength)
        {
            if (plan.Text == null) return "Plan.Text is null";
            if (!string.Equals(item.InsertText, plan.Text, StringComparison.Ordinal)) return "InsertText != Plan.Text";
            if (plan.Text.IndexOf('\r') >= 0) return "Plan.Text contains CR";
            if (plan.CaretOffset < 0 || plan.CaretOffset > plan.Text.Length) return "CaretOffset " + plan.CaretOffset + " outside 0.." + plan.Text.Length;
            if (replace.Start < 0 || replace.Length < 0 || replace.Start + replace.Length > docLength) return "ReplaceSpan " + replace.Start + "+" + replace.Length + " outside the document (" + docLength + ")";
            int prevEnd = 0;
            for (int k = 0; k < plan.Placeholders.Count; k++)
            {
                PlaceholderSpan s = plan.Placeholders[k];
                if (s.Start < 0 || s.Length < 0 || s.Start + s.Length > plan.Text.Length) return "placeholder " + k + " (" + s.Start + "+" + s.Length + ") outside Text of length " + plan.Text.Length;
                if (s.Start < prevEnd) return "placeholder " + k + " overlaps or is not ascending";
                if (string.IsNullOrEmpty(s.Name)) return "placeholder " + k + " has no name";
                prevEnd = s.Start + s.Length;
            }

            // Newline normalization must keep every offset valid.
            InsertPlan crlf = plan.NormalizeNewlines("\r\n");
            if (crlf.CaretOffset < 0 || crlf.CaretOffset > crlf.Text.Length) return "CRLF CaretOffset outside Text";
            int prev = 0;
            for (int k = 0; k < crlf.Placeholders.Count; k++)
            {
                PlaceholderSpan s = crlf.Placeholders[k];
                if (s.Start < prev || s.Start + s.Length > crlf.Text.Length) return "CRLF placeholder " + k + " invalid";
                prev = s.Start + s.Length;
            }
            return null;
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
    }
}
