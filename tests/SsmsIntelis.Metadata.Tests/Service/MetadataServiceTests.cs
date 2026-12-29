using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using SsmsIntelis.Metadata.Snapshot;
using Xunit;
using static SsmsIntelis.Metadata.Tests.Service.Harness;

namespace SsmsIntelis.Metadata.Tests.Service
{
    public class MetadataServiceTests
    {
        [Fact]
        public async Task ForcedRefreshesAreSingleFlight()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Source.Gate = new TaskCompletionSource<bool>();
                h.Svc.Activate(k, Factory);
                Parallel.For(0, 50, _ => h.Svc.Refresh(k, true));
                await Until(() => h.Source.Started >= 1);
                h.Source.Gate.SetResult(true);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                await Task.Delay(100);
                Assert.Equal(1, h.Source.Completed);
                Assert.Single(h.Events);
            }
        }

        [Fact]
        public async Task ProbeIsDebouncedAndOnlyChangedStampLoads()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                await Until(() => h.Source.Completed == 1);
                h.Svc.Activate(k, Factory);
                await Task.Delay(100);
                Assert.Equal(0, h.Source.Probes); // inside 60 s of the load

                h.Clock.Advance(TimeSpan.FromSeconds(61));
                h.Svc.Activate(k, Factory);
                h.Svc.Activate(k, Factory);
                await Until(() => h.Source.Probes >= 1);
                await Task.Delay(150);
                Assert.Equal(1, h.Source.Probes);
                Assert.Equal(1, h.Source.Started); // unchanged stamp: no load

                h.Clock.Advance(TimeSpan.FromSeconds(61));
                h.Source.ProbeStamp = new ChangeStamp(2, 4, 0);
                h.Svc.Activate(k, Factory);
                await Until(() => h.Source.Completed == 2);
                Assert.Equal(2, h.Source.Probes);
                Assert.Equal(2, h.Source.Started);
            }
        }

        [Fact]
        public async Task FailedAndPartialKeepGoodSnapshot()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                var good = h.Svc.TryGetCatalog(k);
                int n = h.Events.Count;

                h.Source.Next = () => FakeSource.Failed();
                h.Svc.Refresh(k, true);
                await Until(() => h.Events.Count == n + 1);
                Assert.Same(good, h.Svc.TryGetCatalog(k));
                Assert.Equal(LoadStatus.Failed, h.Events.Last().Item2);

                h.Source.Next = () => FakeSource.Result(FakeSource.Snap("db1", 9), LoadStatus.Partial);
                h.Svc.Refresh(k, true);
                await Until(() => h.Events.Count == n + 2);
                Assert.Same(good, h.Svc.TryGetCatalog(k));
                Assert.Equal(LoadStatus.Partial, h.Events.Last().Item2);
            }
        }

        [Fact]
        public async Task PartialIsPublishedWhenNothingPresent()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Source.Next = () => FakeSource.Result(FakeSource.Snap("db1", 2), LoadStatus.Partial);
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
            }
        }

        [Fact]
        public async Task OpenPopupHoldsPublication()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                var old = h.Svc.TryGetCatalog(k);
                var next = FakeSource.Snap("db1", 7);
                h.Source.Next = () => FakeSource.Result(next, LoadStatus.Complete);
                h.Svc.PopupOpen = true;
                int done = h.Source.Completed;
                h.Svc.Refresh(k, true);
                await Until(() => h.Source.Completed == done + 1);
                await Task.Delay(100);
                Assert.Same(old, h.Svc.TryGetCatalog(k));
                h.Svc.PopupOpen = false;
                await Until(() => ReferenceEquals(h.Svc.TryGetCatalog(k), next));
            }
        }

        [Fact]
        public async Task DiskWarmStartPublishesBeforeNetworkLoad()
        {
            using (var h = new Harness())
            {
                var k = Key();
                Assert.True(h.Cache.Write(k.Server, k.Database, k.Principal, FakeSource.Snap("db1", 5)));
                h.Source.Gate = new TaskCompletionSource<bool>();
                h.Source.ProbeStamp = new ChangeStamp(99, 99, 0); // differs: a load follows
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                await Until(() => h.Source.Started == 1);
                Assert.Equal(5, h.Svc.TryGetCatalog(k).Objects.Count);
                Assert.Equal(0, h.Source.Completed);
                h.Source.Gate.SetResult(true);
                await Until(() => h.Source.Completed == 1);
            }
        }

        [Fact]
        public async Task CorruptCacheFallsBackToNetworkLoad()
        {
            using (var h = new Harness())
            {
                var k = Key();
                Directory.CreateDirectory(h.Root);
                File.WriteAllBytes(h.Cache.GetPath(k.Server, k.Database, k.Principal), new byte[] { 1, 2, 3, 4, 5 });
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                Assert.Equal(1, h.Source.Completed);
                Assert.Equal(0, h.Source.Probes);
            }
        }

        [Fact]
        public async Task IdleSnapshotsAreEvictedAfter30Minutes()
        {
            using (var h = new Harness())
            {
                var a = Key("db1"); var b = Key("db2");
                h.Svc.Activate(a, Factory);
                await Until(() => h.Svc.TryGetCatalog(a) != null);
                h.Clock.Advance(TimeSpan.FromMinutes(29));
                h.Svc.EvictExpired();
                Assert.NotNull(h.Svc.TryGetCatalog(a)); // this read counts as use (minute 29)
                h.Clock.Advance(TimeSpan.FromMinutes(31));
                h.Svc.Activate(b, Factory); // eviction also runs on activation
                Assert.Null(h.Svc.TryGetCatalog(a));
                await Until(() => h.Svc.TryGetCatalog(b) != null);
                await Until(() => File.Exists(h.Cache.GetPath(a.Server, a.Database, a.Principal))); // disk file stays
            }
        }

        [Fact]
        public async Task ReadsKeepASnapshotAliveWithoutActivation()
        {
            // Owner repro 2026-12-29: one window stayed on one database for 30+ minutes; Activate only runs on a database
            // switch, so the snapshot in use was evicted. Reads (typing, status bar) must count as use.
            using (var h = new Harness())
            {
                var a = Key("db1");
                h.Svc.Activate(a, Factory);
                await Until(() => h.Svc.TryGetCatalog(a) != null);
                for (int i = 0; i < 6; i++)
                {
                    h.Clock.Advance(TimeSpan.FromMinutes(20));
                    Assert.NotNull(h.Svc.TryGetCatalog(a));
                    h.Svc.EvictExpired();
                }
                Assert.NotNull(h.Svc.TryGetCatalog(a));
                h.Clock.Advance(TimeSpan.FromMinutes(31));
                h.Svc.EvictExpired();
                Assert.Null(h.Svc.TryGetCatalog(a));
                // After eviction Refresh has no state; Activate re-creates it from disk.
                h.Svc.Activate(a, Factory);
                await Until(() => h.Svc.TryGetCatalog(a) != null);
            }
        }

        [Fact]
        public async Task FilteredKeyNeverLoads()
        {
            using (var h = new Harness(new ConnectionFilter(excludeDatabases: new[] { "db1" })))
            {
                var k = Key("db1");
                h.Svc.Activate(k, Factory);
                h.Svc.Refresh(k, true);
                await Task.Delay(200);
                Assert.Equal(0, h.Source.Started);
                Assert.Null(h.Svc.TryGetCatalog(k));
            }
        }

        [Fact]
        public async Task EmptyDatabaseNeverLoadsThenLoadsWithDatabase()
        {
            using (var h = new Harness())
            {
                var empty = Key("");
                h.Svc.Activate(empty, Factory);
                await Task.Delay(200);
                Assert.Equal(0, h.Source.Started);
                Assert.Null(h.Svc.TryGetCatalog(empty));
                var k = Key("db1");
                h.Svc.Activate(k, Factory);
                await Until(() => h.Svc.TryGetCatalog(k) != null);
                Assert.True(h.Svc.GetDatabases(Key("db2")).Count >= 2); // list is shared per server and principal
            }
        }

        [Fact]
        public async Task BatchDdlTriggersReloadWithoutDebounce()
        {
            using (var h = new Harness())
            {
                var k = Key();
                h.Svc.Activate(k, Factory);
                await Until(() => h.Source.Completed == 1);
                h.Svc.NotifyBatchExecuted(k, "SELECT 1");
                await Task.Delay(100);
                Assert.Equal(1, h.Source.Started);
                h.Svc.NotifyBatchExecuted(k, "create table dbo.x (a int)");
                await Until(() => h.Source.Completed == 2);
            }
        }

        [Fact]
        public async Task StressRandomOperations()
        {
            using (var h = new Harness())
            {
                var keys = Enumerable.Range(0, 10).Select(i => Key("db" + i)).ToArray();
                int seq = 0;
                h.Source.Next = () =>
                {
                    int n = Interlocked.Increment(ref seq);
                    var s = FakeSource.Snap("dbX", 1 + n % 5);
                    return n % 7 == 0 ? FakeSource.Failed() : FakeSource.Result(s, n % 5 == 0 ? LoadStatus.Partial : LoadStatus.Complete);
                };
                var errors = new ConcurrentBag<Exception>();
                var sw = Stopwatch.StartNew();
                var threads = Enumerable.Range(0, 8).Select(t => new Thread(() =>
                {
                    var rnd = new Random(t);
                    try
                    {
                        for (int i = 0; i < 1000; i++)
                        {
                            var k = keys[rnd.Next(keys.Length)];
                            switch (rnd.Next(7))
                            {
                                case 0: h.Svc.Activate(k, Factory); break;
                                case 1: h.Svc.Refresh(k, rnd.Next(2) == 0); break;
                                case 2: h.Svc.NotifyBatchExecuted(k, rnd.Next(2) == 0 ? "DROP TABLE t" : "select 1"); break;
                                case 3: h.Svc.PopupOpen = rnd.Next(2) == 0; break;
                                case 4: h.Clock.Advance(TimeSpan.FromMinutes(rnd.Next(0, 3))); h.Svc.EvictExpired(); break;
                                default:
                                    var c = h.Svc.TryGetCatalog(k);
                                    if (c != null) { Assert.True(c.Objects.Count >= 1 && c.Objects.Count <= 5); Assert.Equal("dbX", c.DatabaseName); }
                                    break;
                            }
                        }
                    }
                    catch (Exception e) { errors.Add(e); }
                })).ToList();
                threads.ForEach(t => t.Start());
                Assert.True(threads.All(t => t.Join(10000)), "deadlock");
                Assert.Empty(errors);
                Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10));
                h.Svc.PopupOpen = false;
            }
        }
    }

    public class DdlDetectorTests
    {
        [Theory]
        [InlineData("CREATE TABLE dbo.t (a int)", true)]
        [InlineData("alter view v as select 1", true)]
        [InlineData("DROP PROCEDURE p", true)]
        [InlineData("-- DROP TABLE t", false)]
        [InlineData("/* create table t */ select 1", false)]
        [InlineData("select 'DROP TABLE t'", false)]
        [InlineData("SELECT * INTO #t FROM a", false)]
        [InlineData("SELECT * INTO dbo.t FROM a", true)]
        [InlineData("select a into [dbo].[t2] from b", true)]
        [InlineData("EXEC sp_rename 'a','b'", true)]
        [InlineData("execute sys.sp_rename 'a','b'", true)]
        [InlineData("EXEC sp_help 'a'", false)]
        [InlineData("INSERT INTO t SELECT * FROM a", false)]
        [InlineData("SELECT 1; ALTER TABLE t ADD c int", true)]
        [InlineData("CREATE TABLE #tmp (a int)", false)]
        [InlineData("DROP TABLE #tmp", false)]
        [InlineData("SELECT @a = 1", false)]
        [InlineData("", false)]
        [InlineData("IF 1=1 DROP INDEX i ON t", true)]
        public void Detects(string sql, bool expected) => Assert.Equal(expected, DdlDetector.ChangesSchema(sql));
    }

    public class ConnectionKeyTests
    {
        [Fact]
        public void EqualityIgnoresCaseAndToStringHasNoSecret()
        {
            var a = new ConnectionKey("SRV", "Db", "sa"); var b = new ConnectionKey("srv", "DB", "SA");
            Assert.Equal(a, b); Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.DoesNotContain("pass", a.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Trait("Category", "Sql")]
    [Collection(SsmsIntelis.Metadata.Tests.AwCollection.Name)]
    public class MetadataServiceIntegrationTests
    {
        [Tests.Loading.SqlFact]
        public async Task ActivateLoadsThenSecondInstanceWarmStartsFromDisk()
        {
            string root = Path.Combine(Path.GetTempPath(), "intelis-svc-int-" + Guid.NewGuid().ToString("N"));
            var key = new ConnectionKey("localhost", "IntelisMeta_Aw", "windows:" + Environment.UserDomainName + "\\" + Environment.UserName);
            Func<CancellationToken, Task<System.Data.Common.DbConnection>> factory = ct => Task.FromResult(
                SqlConnectionFactory.Create(new ConnectionOptions { Server = "localhost", Database = "IntelisMeta_Aw", TrustServerCertificate = true }));
            try
            {
                var cache = new SsmsIntelis.Metadata.Cache.DiskCache(root);
                using (var s1 = new MetadataService(cache, startEvictionTimer: false))
                {
                    var sw = Stopwatch.StartNew();
                    s1.Activate(key, factory);
                    await Until(() => s1.TryGetCatalog(key) != null, 10000);
                    Assert.True(sw.ElapsedMilliseconds < 2000 || Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") != "1", "load " + sw.ElapsedMilliseconds + " ms");
                    await Until(() => File.Exists(cache.GetPath(key.Server, key.Database, key.Principal)), 10000);
                }
                using (var s2 = new MetadataService(cache, startEvictionTimer: false))
                {
                    var sw = Stopwatch.StartNew();
                    s2.Activate(key, factory);
                    await Until(() => s2.TryGetCatalog(key) != null, 10000);
                    long ms = sw.ElapsedMilliseconds;
#if NET48
                    if (Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1") Assert.True(ms <= 150, "disk warm start " + ms + " ms");
#endif
                }
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        }
    }
}
