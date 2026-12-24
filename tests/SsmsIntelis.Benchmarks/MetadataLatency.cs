using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Metadata metrics outside BenchmarkDotNet: Complete_Member_100k p95, retained memory, live load/probe.</summary>
    public static class MetadataLatency
    {
        /// <summary>Returns metric name -> (budget key -> value).</summary>
        public static Dictionary<string, Dictionary<string, double>> Run()
        {
            var res = new Dictionary<string, Dictionary<string, double>>();
            MeasureOffline(res);
            if (Environment.GetEnvironmentVariable("INTELIS_SQL_TESTS") == "1") MeasureLive(res);
            return res;
        }

        private static void Put(Dictionary<string, Dictionary<string, double>> r, string n, string k, double v)
        {
            if (!r.TryGetValue(n, out var d)) r[n] = d = new Dictionary<string, double>();
            d[k] = v;
        }

        private static void MeasureOffline(Dictionary<string, Dictionary<string, double>> res)
        {
            MetadataData.Feed(100, 10).Build();
            long before = GC.GetTotalMemory(true);
            var feed = MetadataData.Feed(2000, 50);
            var snap = feed.Build();
            feed = null;
            long retained = GC.GetTotalMemory(true) - before;
            Put(res, "Retained_Memory_100k", "retainedMb", retained / 1048576.0);
            Console.WriteLine("METADATA synthetic retained: {0:F2} MB", retained / 1048576.0);

            var doc = new DocumentState(new StringTextSource(Workload.LoadScript()));
            var member = new DocumentState(new StringTextSource("SELECT t. FROM s03.T0421 t"));
            int mc = "SELECT t.".Length;
            int[] carets = Workload.PickCarets(doc, 7);
            Action<int> op = i => { if (i == 0) CompletionEngine.GetCompletions(member, mc, snap, null); else CompletionEngine.GetCompletions(doc, carets[i], snap, null); };
            const int Warm = 5, Rounds = 30;
            for (int r = 0; r < Warm; r++) for (int i = 0; i < carets.Length; i++) op(i);
            var samples = new double[Rounds * carets.Length];
            int k = 0; double tickMs = 1000.0 / Stopwatch.Frequency;
            for (int r = 0; r < Rounds; r++)
                for (int i = 0; i < carets.Length; i++)
                {
                    long t0 = Stopwatch.GetTimestamp(); op(i); samples[k++] = (Stopwatch.GetTimestamp() - t0) * tickMs;
                }
            Array.Sort(samples);
            double p95 = samples[(int)(samples.Length * 0.95)];
            Put(res, "Complete_Member_100k", "p95Ms", p95);
            Console.WriteLine("LATENCY Complete_Member_100k: n={0} p50={1:F3} p95={2:F3} max={3:F3} ms", samples.Length, samples[samples.Length / 2], p95, samples[samples.Length - 1]);
            doc.Dispose(); member.Dispose();

            string root = Path.Combine(Path.GetTempPath(), "intelis-bench-sz-" + Guid.NewGuid().ToString("N"));
            try
            {
                var cache = new DiskCache(root);
                cache.Write("s", "d", "p", snap);
                Console.WriteLine("METADATA cache file size (100k): {0:F2} MB", new FileInfo(cache.GetPath("s", "d", "p")).Length / 1048576.0);
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        }

        private static void MeasureLive(Dictionary<string, Dictionary<string, double>> res)
        {
            string server = (Environment.GetEnvironmentVariable("INTELIS_SQL_SERVERS") ?? "localhost").Split(';')[0];
            foreach (var spec in new[] { new[] { "IntelisMeta_100k", "Load_IntelisMeta_100k" }, new[] { "IntelisMeta_Aw", "Load_IntelisMeta_Aw" } })
            {
                try
                {
                    var loader = new MetadataLoader();
                    var times = new List<double>(); SchemaSnapshot last = null; ChangeStamp? lastStamp = null;
                    var probe = new List<double>();
                    using (var c = SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = spec[0], TrustServerCertificate = true }))
                    {
                        c.Open();
                        loader.LoadAsync(c, CancellationToken.None).GetAwaiter().GetResult(); // warm
                        for (int i = 0; i < 10; i++)
                        {
                            var sw = Stopwatch.StartNew();
                            var r = loader.LoadAsync(c, CancellationToken.None).GetAwaiter().GetResult();
                            sw.Stop();
                            if (r.Snapshot == null) throw new InvalidOperationException(r.ErrorOrNull);
                            times.Add(sw.Elapsed.TotalMilliseconds); last = r.Snapshot;
                        }
                        int known = last.Stamp.ColumnCount;
                        loader.ProbeStampAsync(c, CancellationToken.None, known).GetAwaiter().GetResult();
                        for (int i = 0; i < 10; i++)
                        {
                            var sw = Stopwatch.StartNew();
                            lastStamp = loader.ProbeStampAsync(c, CancellationToken.None, known).GetAwaiter().GetResult();
                            sw.Stop(); probe.Add(sw.Elapsed.TotalMilliseconds);
                        }
                    }
                    Report(res, spec[1], times);
                    if (spec[0] == "IntelisMeta_100k")
                    {
                        Report(res, "Probe_IntelisMeta_100k", probe);
                        var snap = last; last = null;
                        long a = GC.GetTotalMemory(true);
                        // Retained: rebuild from the live snapshot is not possible; measure a fresh load kept alive.
                        long b0 = GC.GetTotalMemory(true);
                        SchemaSnapshot kept;
                        using (var c = SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = spec[0], TrustServerCertificate = true }))
                        {
                            var r = new MetadataLoader().LoadAsync(c, CancellationToken.None).GetAwaiter().GetResult();
                            kept = r.Snapshot;
                        }
                        snap = null;
                        long retained = GC.GetTotalMemory(true) - b0;
                        GC.KeepAlive(kept);
                        Put(res, "Retained_Memory_Live_100k", "retainedMb", retained / 1048576.0);
                        Console.WriteLine("METADATA live retained (IntelisMeta_100k, {0} cols, {1} objs): {2:F2} MB", kept.Stamp.ColumnCount, kept.Stamp.ObjectCount, retained / 1048576.0);
                    }
                }
                catch (Exception e) { Console.WriteLine("METADATA live " + spec[0] + " failed: " + e.Message); }
            }
        }

        private static void Report(Dictionary<string, Dictionary<string, double>> res, string name, List<double> t)
        {
            var s = t.OrderBy(x => x).ToList();
            double med = (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2, max = s[s.Count - 1];
            Put(res, name, "medianMs", med); Put(res, name, "maxMs", max);
            Console.WriteLine("LIVE {0}: n={1} median={2:F1} ms max={3:F1} ms", name, t.Count, med, max);
        }
    }
}
