using System;
using System.Diagnostics;
using System.IO;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.Metadata.Tests.Snapshot;
using Xunit;
using Xunit.Abstractions;

namespace SsmsIntelis.Metadata.Tests.Cache
{
    /// <summary>Budgets are asserted only with INTELIS_PERF_ASSERT=1 on net48; otherwise the numbers are just printed.</summary>
    [Trait("Category", "Perf")]
    public class PerfTests
    {
        private readonly ITestOutputHelper _out;
        public PerfTests(ITestOutputHelper o) { _out = o; }

        private static bool Assert1 =>
#if NET48
            Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1";
#else
            false;
#endif

        private static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;

        [Fact]
        public void Build_memory_cache_and_lookup_budgets_100k_columns()
        {
            SyntheticCatalog.Build(100, 10); // warm up JIT
            long before = GC.GetTotalMemory(true);
            var feed = SyntheticCatalog.Feed(2000, 50);
            var sw = Stopwatch.StartNew();
            var snap = feed.Build();
            sw.Stop();
            double buildMs = Ms(sw);
            feed = null;
            long retained = GC.GetTotalMemory(true) - before;
            GC.KeepAlive(snap);
            Assert.Equal(100000, snap.Stamp.ColumnCount);

            string root = Path.Combine(Path.GetTempPath(), "intelis-perf-" + Guid.NewGuid().ToString("N"));
            try
            {
                var cache = new DiskCache(root);
                sw.Restart();
                Assert.True(cache.Write("s", "d", "p", snap));
                double writeMs = Ms(sw);
                sw.Restart();
                Assert.True(cache.TryRead("s", "d", "p", out var back));
                double readMs = Ms(sw);
                Assert.Equal(2000, back.Objects.Count);

                // Lookup: warm, then measure time and allocation.
                snap.TryGetObject("s3", "Table_1003", out var o);
                snap.GetColumns(o.Id);
                const int N = 100000;
                long a0 = Alloc.Bytes();
                sw.Restart();
                int hits = 0;
                for (int i = 0; i < N; i++) if (snap.TryGetObject("S3", "table_1003", out _)) hits++;
                double lookupUs = Ms(sw) * 1000.0 / N;
                long lookupBytes = Alloc.Bytes() - a0;
                a0 = Alloc.Bytes();
                for (int i = 0; i < N; i++) snap.GetColumns(o.Id);
                long colBytes = Alloc.Bytes() - a0;
                Assert.Equal(N, hits);

                _out.WriteLine($"build {buildMs:F1} ms, retained {retained / 1048576.0:F1} MB, write {writeMs:F1} ms, read {readMs:F1} ms, TryGetObject {lookupUs:F3} us/{lookupBytes} B, GetColumns {colBytes} B");
                if (Assert1)
                {
                    Assert.True(buildMs <= 250, "build " + buildMs);
                    Assert.True(retained <= 80L * 1048576, "retained " + retained);
                    Assert.True(writeMs <= 300, "write " + writeMs);
                    Assert.True(readMs <= 150, "read " + readMs);
                    Assert.True(lookupUs <= 1.0, "lookup us " + lookupUs);
                    Assert.Equal(0, lookupBytes);
                    Assert.Equal(0, colBytes);
                }
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        }
    }

    internal static class Alloc
    {
        public static long Bytes()
        {
#if NET48
            if (!AppDomain.MonitoringIsEnabled) AppDomain.MonitoringIsEnabled = true;
            return AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
#else
            return GC.GetAllocatedBytesForCurrentThread();
#endif
        }
    }
}
