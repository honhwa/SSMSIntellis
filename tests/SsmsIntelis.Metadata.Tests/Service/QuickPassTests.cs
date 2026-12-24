using System;
using System.Collections.Concurrent;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using SsmsIntelis.Metadata.Snapshot;
using Xunit;
using static SsmsIntelis.Metadata.Tests.Service.Harness;

namespace SsmsIntelis.Metadata.Tests.Service
{
    // Owner server 2026-12-24: procedure text of 2,330 modules took 17.8 s to transfer; the rest of the load ~1 s.
    public class QuickPassTests
    {
        private sealed class QuickSource : IMetadataSource, IQuickMetadataSource
        {
            public readonly ConcurrentQueue<string> Passes = new ConcurrentQueue<string>();
            public Task<LoadResult> LoadAsync(DbConnection c, CancellationToken ct) { Passes.Enqueue("full"); return Task.FromResult(FakeSource.Result(FakeSource.Snap("db", 4), LoadStatus.Complete)); }
            public Task<LoadResult> LoadQuickAsync(DbConnection c, CancellationToken ct) { Passes.Enqueue("quick"); return Task.FromResult(FakeSource.Result(FakeSource.Snap("db", 3), LoadStatus.Complete)); }
            public Task<ChangeStamp?> ProbeStampAsync(DbConnection c, CancellationToken ct, int n) => Task.FromResult<ChangeStamp?>(FakeSource.Stamp);
        }

        [Fact]
        public async Task Cold_load_publishes_quick_snapshot_then_full()
        {
            string root = Path.Combine(Path.GetTempPath(), "intelis-quick-" + Guid.NewGuid().ToString("N"));
            var src = new QuickSource();
            var logs = new ConcurrentQueue<string>();
            var clock = new FakeClock();
            using (var svc = new MetadataService(new DiskCache(root), src, null, logs.Enqueue, () => clock.Now, startEvictionTimer: false))
            {
                var k = Key();
                svc.Activate(k, Factory);
                await Until(() => src.Passes.Count >= 2);
                await Until(() => svc.TryGetCatalog(k)?.Objects.Count == 4);
                await Task.Delay(100);
                Assert.Equal(new[] { "quick", "full" }, src.Passes.ToArray());

                // Already loaded: a forced refresh is one full pass, no quick pass.
                svc.Refresh(k, force: true);
                await Until(() => src.Passes.Count >= 3);
                await Task.Delay(100);
                Assert.Equal(new[] { "quick", "full", "full" }, src.Passes.ToArray());
            }

            try { Directory.Delete(root, true); } catch { }
        }

        [Fact]
        public void Quick_query_has_no_procedure_text_and_full_uses_bounded_nvarchar()
        {
            var caps = new ServerCapabilities(16, 3, false, true, true, true);
            string quick = MetadataQueryBuilder.Build(caps, null, parameterText: false);
            string full = MetadataQueryBuilder.Build(caps);
            Assert.DoesNotContain("sql_modules", quick);
            Assert.Contains("CAST(NULL AS nvarchar(4000))", quick);
            Assert.Contains("sql_modules", full);
            Assert.Contains("AS nvarchar(4000))", full);
            Assert.DoesNotContain("nvarchar(max)", full, StringComparison.OrdinalIgnoreCase);
        }
    }
}
