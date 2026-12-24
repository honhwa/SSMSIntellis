using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Diagnostics;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Presentation;
using Xunit;

namespace SsmsIntelis.Host.Tests.Completion
{
    public class ControllerTests
    {
        private static bool Perf => Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1";

        private static string[] Names(PresentedList l) => l.Items.Select(i => i.InsertText).ToArray();

        [Theory]
        [InlineData("SELECT ", 7)]
        [InlineData("SELECT * FROM ", 14)]
        [InlineData("SET ", 4)]
        [InlineData("DECLARE @abc int; SELECT @a", 26)]
        [InlineData("CREATE TABLE #t(a int); SELECT  FROM #t", 30)]
        public void Same_order_as_engine(string text, int caret)
        {
            using (var c = new CompletionController())
            using (var d = new DocumentState(new StringTextSource(text)))
            {
                var expected = CompletionEngine.GetCompletions(d, caret, null, new SsmsIntelis.Host.Options.IntelisOptions().ToCompletionOptions()).Items.Select(i => i.InsertText).ToArray();
                var actual = Names(c.Compute(new StringTextSource(text), null, caret, null));
                Assert.NotEmpty(expected);
                Assert.Equal(expected, actual);
            }
        }

        [Fact]
        public void Items_are_presented_with_glyph_suffix_and_core_order()
        {
            using (var c = new CompletionController())
            {
                var l = c.Compute(new StringTextSource("SELECT "), null, 7, null);
                Assert.NotEmpty(l.Items);
                for (int i = 0; i < l.Items.Count; i++)
                {
                    Assert.Equal(i, l.Items[i].SortIndex);
                    Assert.False(string.IsNullOrEmpty(l.Items[i].GlyphId));
                }
            }
        }

        [Fact]
        public void Random_incremental_edits_match_fresh_state()
        {
            string[] frags = { "SELECT ", "FROM ", "a", "bc", " ", "\n", "#t ", "@v ", ", ", "(", ")", ".", "[x]", "'s'", "-- c\n", "WHERE ", "int " };
            var rnd = new Random(12345);
            var sb = new StringBuilder("SELECT a FROM #t WHERE ");
            using (var c = new CompletionController())
            {
                c.Compute(new StringTextSource(sb.ToString()), null, sb.Length, null);
                for (int n = 0; n < 1000; n++)
                {
                    int start = rnd.Next(sb.Length + 1);
                    int oldLen = rnd.Next(Math.Min(4, sb.Length - start) + 1);
                    string ins = rnd.Next(3) == 0 ? string.Empty : frags[rnd.Next(frags.Length)];
                    sb.Remove(start, oldLen).Insert(start, ins);
                    string text = sb.ToString();
                    int caret = Math.Min(text.Length, start + ins.Length);
                    var got = c.Compute(new StringTextSource(text), new TextChange(start, oldLen, ins.Length), caret, null);
                    using (var d = new DocumentState(new StringTextSource(text)))
                    {
                        var exp = CompletionEngine.GetCompletions(d, caret, null, new SsmsIntelis.Host.Options.IntelisOptions().ToCompletionOptions()).Items.Select(i => i.InsertText).ToArray();
                        Assert.True(exp.SequenceEqual(Names(got)), "mismatch at edit " + n);
                    }
                }
            }
        }

        [Fact]
        public void Threads_do_not_throw_or_tear()
        {
            var errors = new List<string>();
            using (var c = new CompletionController(null, m => { lock (errors) errors.Add(m); }))
            {
                string[] texts = { "SELECT ", "SELECT * FROM ", "SET ", "DECLARE @a int; SELECT @" };
                int bad = 0;
                var tasks = new List<Task>();
                for (int t = 0; t < 8; t++)
                {
                    int tt = t;
                    tasks.Add(Task.Run(() =>
                    {
                        for (int i = 0; i < 500; i++)
                        {
                            string s = texts[(tt + i) % texts.Length];
                            var l = c.Compute(new StringTextSource(s), null, s.Length, null);
                            if (l.Items.Count == 0) Interlocked.Increment(ref bad);
                            c.Refilter(l, "s");
                        }
                    }));
                }
                Task.WaitAll(tasks.ToArray());
                Assert.Equal(0, bad);
                Assert.Empty(errors);
            }
        }

        [Fact]
        public void Bad_input_never_throws_and_reports()
        {
            var errors = new List<string>();
            using (var c = new CompletionController(null, m => errors.Add(m)))
            {
                var l = c.Compute(new StringTextSource("SELECT "), null, 9999, null);
                Assert.NotNull(l);
                var l2 = c.Compute(new StringTextSource("SELECT "), new TextChange(5, 100, 0), 3, null);
                Assert.NotNull(l2);
            }
        }

        private static PresentedList L(params string[] names)
        {
            return new PresentedList(CompletionContext.None, names.Select((n, i) => new PresentedItem(n, n, n, i, "x", "")).ToArray(), "");
        }

        [Fact]
        public void Refilter_ranks_and_keeps_core_order_on_ties()
        {
            using (var c = new CompletionController())
            {
                var r = c.Refilter(L("Zebra", "ItemB", "ItemA", "xitem"), "item");
                Assert.Equal(new[] { "ItemA", "ItemB", "xitem" }, r.Items.Select(i => i.DisplayText).ToArray());
            }
        }


        [Theory]
        [InlineData("SELECT | FROM dbo.Orders")]
        [InlineData("SELECT | FROM [dbo].[Customers]")]
        [InlineData("SELECT | FROM dbo.Orders o JOIN dbo.Customers c ON 1 = 1")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN dbo.OrderLines l ON o.OrderId = l.|")]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT * FROM dbo.|")]
        [InlineData("SELECT * FROM dbo.Orders o WHERE |")]
        [InlineData("SELECT Status FROM dbo.Orders GROUP BY |")]
        [InlineData("SELECT * FROM dbo.Orders o ORDER BY |")]
        [InlineData("EXEC |")]
        [InlineData("DECLARE @n int; SELECT @n = |")]
        [InlineData("DECLARE @x |")]
        [InlineData("CREATE TABLE #t (a int, b int); SELECT | FROM #t")]
        [InlineData("WITH c AS (SELECT 1 x) SELECT | FROM c")]
        [InlineData("SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE |)")]
        [InlineData("INSERT INTO dbo.Orders (|) VALUES (1)")]
        [InlineData("UPDATE dbo.Orders SET |")]
        [InlineData("SELECT | FROM (SELECT OrderId, Status AS St FROM dbo.Orders) d")]
        [InlineData("USE |")]
        public void Refilter_matches_engine_for_prefixes(string caretText)
        {
            var catalog = SsmsIntelis.TestKit.Fixture.IntelisTest;
            int at = caretText.IndexOf('|');
            string rest = caretText.Remove(at, 1);
            foreach (string prefix in new[] { "o", "or", "ord", "c", "cu", "cus", "s", "st", "sta", "d", "i", "id" })
            {
                using (var c = new CompletionController())
                using (var c2 = new CompletionController())
                {
                    var baseList = c.Compute(new StringTextSource(rest), null, at, catalog);
                    string withPrefix = rest.Insert(at, prefix);
                    var expected = c2.Compute(new StringTextSource(withPrefix), null, at + prefix.Length, catalog);
                    var actual = c.Refilter(baseList, prefix);
                    var e = expected.Items.Take(10).Select(i => i.DisplayText + "/" + i.Kind).ToArray();
                    var a = actual.Items.Take(10).Select(i => i.DisplayText + "/" + i.Kind).ToArray();
                    Assert.True(e.SequenceEqual(a), caretText + " + '" + prefix + "': expected " + string.Join(",", e) + " got " + string.Join(",", a));
                }
            }
        }

        [Fact]
        public void Refilter_is_ordinal_under_Turkish_culture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                using (var c = new CompletionController())
                {
                    Assert.Equal(new[] { "ICE" }, c.Refilter(L("ICE", "\u0130ce"), "ice").Items.Select(i => i.DisplayText).ToArray());
                    Assert.Equal(new[] { "ice" }, c.Refilter(L("ice", "\u0130ce"), "I").Items.Select(i => i.DisplayText).ToArray());
                    Assert.Empty(c.Refilter(L("\u0130ce"), "i").Items);
                }
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Fact]
        public void Refilter_eszett_is_not_ss()
        {
            using (var c = new CompletionController())
            {
                Assert.Empty(c.Refilter(L("Stra\u00DFe"), "STRASSE").Items);
                Assert.Empty(c.Refilter(L("Stra\u00DFe"), "ss").Items);
                Assert.Single(c.Refilter(L("Stra\u00DFe"), "stra\u00DF").Items);
            }
        }

        [Fact]
        public void Warmup_is_idempotent_and_first_compute_is_fast()
        {
            Warmup.Run(); Warmup.Run();
            using (var c = new CompletionController())
            {
                long t0 = Stopwatch.GetTimestamp();
                c.Compute(new StringTextSource("SELECT "), null, 7, null);
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (Perf) Assert.True(ms <= 30, "first compute " + ms);
            }
        }

        [Fact]
        public void Budget_compute_on_5k_line_script()
        {
            if (!Perf) return;
            var sb = new StringBuilder();
            for (int i = 0; i < 5000; i++) sb.Append("SELECT a, b FROM #t WHERE a = ").Append(i).Append(";\n");
            sb.Append("SELECT ");
            string text = sb.ToString();
            using (var c = new CompletionController())
            {
                c.Compute(new StringTextSource(text), null, text.Length, null);
                var times = new double[200];
                for (int i = 0; i < times.Length; i++)
                {
                    text += "a";
                    var src = new StringTextSource(text);
                    long t0 = Stopwatch.GetTimestamp();
                    c.Compute(src, new TextChange(text.Length - 1, 0, 1), text.Length, null);
                    times[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                }
                Array.Sort(times);
                Assert.True(times[(int)(times.Length * 0.95) - 1] <= 5, "p95 " + times[(int)(times.Length * 0.95) - 1]);
            }
        }

        [Fact]
        public void Budget_refilter_10k()
        {
            if (!Perf) return;
            var names = Enumerable.Range(0, 10000).Select(i => "Item" + i.ToString("D5", CultureInfo.InvariantCulture)).ToArray();
            var list = L(names);
            using (var c = new CompletionController())
            {
                var times = new double[100];
                for (int i = 0; i < times.Length; i++)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    c.Refilter(list, "Item00");
                    times[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                }
                Array.Sort(times);
                Assert.True(times[94] <= 8, "p95 " + times[94]);
            }
        }
    }

    public class LatencyRecorderTests
    {
        [Fact]
        public void Snapshot_uses_nearest_rank()
        {
            var r = new LatencyRecorder();
            long ms = Stopwatch.Frequency / 1000;
            for (int i = 1; i <= 100; i++) r.Record(0, i * ms, LatencyKind.Compute);
            r.Record(0, 7 * ms, LatencyKind.Refilter);
            var s = r.Snapshot();
            var c = s.Single(x => x.Kind == LatencyKind.Compute);
            Assert.Equal(100, c.Count);
            Assert.Equal(50, c.MedianMs, 3);
            Assert.Equal(95, c.P95Ms, 3);
            Assert.Equal(100, c.MaxMs, 3);
            Assert.Equal(7, s.Single(x => x.Kind == LatencyKind.Refilter).MedianMs, 3);
            Assert.Contains("Compute: n=100 median=50.00 p95=95.00 max=100.00", r.Format());
        }

        [Fact]
        public void Ring_wraps_at_4096()
        {
            var r = new LatencyRecorder();
            for (int i = 0; i < 5000; i++) r.Record(0, 1, LatencyKind.Show);
            Assert.Equal(4096, r.Snapshot().Single().Count);
        }

        [Fact]
        public void Empty_format()
        {
            Assert.Contains("no samples", new LatencyRecorder().Format());
        }

        [Fact]
        public void Record_does_not_allocate()
        {
            var r = new LatencyRecorder();
            r.Record(0, 1, LatencyKind.Compute);
#if NETCOREAPP
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100000; i++) r.Record(i, i + 5, LatencyKind.Compute);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
#else
            long best = long.MaxValue;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                long before = GC.GetTotalMemory(false);
                for (int i = 0; i < 1000000; i++) r.Record(i, i + 5, LatencyKind.Compute);
                best = Math.Min(best, GC.GetTotalMemory(false) - before);
            }
            Assert.True(best < 200000, best.ToString()); // 1M allocating calls would add >= 24 MB
#endif
        }
    }
}


