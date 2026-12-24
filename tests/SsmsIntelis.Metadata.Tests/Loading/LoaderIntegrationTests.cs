using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.Metadata.Tests.Guards;
using Xunit;
using Xunit.Abstractions;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    public sealed class SqlFactAttribute : FactAttribute
    {
        public SqlFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("INTELIS_SQL_TESTS") != "1") Skip = "INTELIS_SQL_TESTS=1 not set";
        }
    }

    [Trait("Category", "Sql")]
    [Collection(SsmsIntelis.Metadata.Tests.AwCollection.Name)]
    public class LoaderIntegrationTests
    {
        private readonly ITestOutputHelper _out;
        public LoaderIntegrationTests(ITestOutputHelper o) { _out = o; }

        private static bool PerfAssert =>
#if NET48
            Environment.GetEnvironmentVariable("INTELIS_PERF_ASSERT") == "1";
#else
            false;
#endif

        private static IEnumerable<string> Servers() =>
            (Environment.GetEnvironmentVariable("INTELIS_SQL_SERVERS") ?? "localhost").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

        private static IEnumerable<string> DatabasesFor(string server)
        {
            var wanted = new List<string> { "IntelisMeta_Aw", "IntelisMeta_RO" };
            if (string.Equals(server, "localhost", StringComparison.OrdinalIgnoreCase)) wanted.Add("IntelisMeta_100k");
            // A server where the META-002 script has not been run is skipped (read-only existence check).
            using (var c = Connect(server, "master"))
            {
                c.Open();
                foreach (string db in wanted)
                {
                    using (var cmd = c.CreateCommand())
                    {
                        cmd.CommandText = "SELECT DB_ID('" + db + "')";
                        var id = cmd.ExecuteScalar(); if (id != null && !(id is DBNull)) yield return db;
                    }
                }
            }
        }

        private static System.Data.Common.DbConnection Connect(string server, string db) =>
            SqlConnectionFactory.Create(new ConnectionOptions { Server = server, Database = db, TrustServerCertificate = true });

        private static Dictionary<string, int> Expected(string db)
        {
            string path = Path.Combine(SqlClientConfinementTests.RepoRoot(), "tests", "SsmsIntelis.Metadata.Tests", "Sql", "expected-counts.tsv");
            var d = new Dictionary<string, int>();
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.StartsWith("#") || line.StartsWith("db\t")) continue;
                var p = line.Split('\t');
                if (p.Length == 3 && p[0] == db) d[p[1]] = int.Parse(p[2]);
            }
            return d;
        }

        private static Dictionary<string, int> Actual(SchemaSnapshot s)
        {
            int Kind(ObjectKinds k) => s.Objects.Count(o => o.Kind == k);
            var tv = s.Objects.Where(o => o.Kind == ObjectKinds.Table || o.Kind == ObjectKinds.View).ToList();
            var cols = tv.SelectMany(o => s.GetColumns(o.Id)).ToList();
            return new Dictionary<string, int>
            {
                ["schemas"] = s.Schemas.Count,
                ["Table"] = Kind(ObjectKinds.Table), ["View"] = Kind(ObjectKinds.View), ["Procedure"] = Kind(ObjectKinds.Procedure),
                ["ScalarFunction"] = Kind(ObjectKinds.ScalarFunction), ["TableFunction"] = Kind(ObjectKinds.TableFunction),
                ["Synonym"] = Kind(ObjectKinds.Synonym), ["TableType"] = Kind(ObjectKinds.TableType), ["Sequence"] = Kind(ObjectKinds.Sequence),
                ["columns"] = cols.Count,
                ["parameters"] = s.Objects.Where(o => o.Kind != ObjectKinds.Synonym).Sum(o => s.GetParameters(o.Id).Count),
                ["foreignKeys"] = s.Data.Fks.Length,
                ["hiddenColumns"] = cols.Count(c => (c.Flags & ColumnFlags.Hidden) != 0 && (c.Flags & ColumnFlags.GraphInternal) == 0),
                ["generatedAlwaysColumns"] = cols.Count(c => (c.Flags & ColumnFlags.GeneratedAlways) != 0),
                ["graphInternalColumns"] = cols.Count(c => (c.Flags & ColumnFlags.GraphInternal) != 0),
            };
        }

        [SqlFact]
        public async Task Every_database_loads_complete_and_matches_expected_counts()
        {
            foreach (string server in Servers())
                foreach (string db in DatabasesFor(server))
                {
                    using (var c = Connect(server, db))
                    {
                        var r = await new MetadataLoader().LoadAsync(c, CancellationToken.None);
                        _out.WriteLine($"{server} {db}: {r.Status} {r.Elapsed.TotalMilliseconds:F0} ms");
                        Assert.True(r.Status == LoadStatus.Complete, $"{server} {db}: {r.ErrorOrNull}");
                        var exp = Expected(db);
                        var act = Actual(r.Snapshot);
                        foreach (var kv in exp) Assert.True(act[kv.Key] == kv.Value, $"{server} {db} {kv.Key}: expected {kv.Value}, got {act[kv.Key]}");
                        Assert.Equal(r.Snapshot.Stamp, r.ServerStamp.Value);
                        Assert.Equal(r.Snapshot.Stamp, await new MetadataLoader().ProbeStampAsync(c, CancellationToken.None, r.Snapshot.Stamp.ColumnCount));
                    }
                }
        }

        [SqlFact]
        public async Task Aw_spot_checks()
        {
            foreach (string server in Servers().Where(x => DatabasesFor(x).Contains("IntelisMeta_Aw")))
                using (var c = Connect(server, "IntelisMeta_Aw"))
                {
                    var s = (await new MetadataLoader().LoadAsync(c, CancellationToken.None)).Snapshot;
                    Assert.NotNull(s);
                    Assert.True(s.TryGetObject("dbo", "kunde_\u00E4", out var kunde), "Kunde_Ä case-insensitive");
                    Assert.Equal(ObjectKinds.Table, kunde.Kind);
                    Assert.Contains(s.GetColumns(kunde.Id), x => (x.Flags & ColumnFlags.PrimaryKey) != 0);

                    Assert.True(s.TryGetObject("dbo", "SynMissing", out var syn));
                    Assert.Equal(-1, syn.SynonymTargetId);
                    Assert.True(s.TryGetObject("dbo", "SynTable", out var syn2));
                    Assert.True(s.TryGetObject("Sales", "Tbl01", out var tbl01));
                    Assert.Equal(tbl01.Id, syn2.SynonymTargetId);

                    var temporal = s.Objects.Where(o => o.Kind == ObjectKinds.Table)
                        .SelectMany(o => s.GetColumns(o.Id)).Where(x => (x.Flags & ColumnFlags.GeneratedAlways) != 0).ToList();
                    Assert.Equal(2, temporal.Count);
                    Assert.All(temporal, x => Assert.Equal(ColumnFlags.Hidden | ColumnFlags.GeneratedAlways, x.Flags & (ColumnFlags.Hidden | ColumnFlags.GeneratedAlways)));

                    Assert.True(s.TryGetObject("Production", "Usp03", out var proc));
                    var ps = s.GetParameters(proc.Id);
                    Assert.Contains(ps, p => p.IsOutput);
                    Assert.Contains(ps, p => !p.IsOutput);
                }
        }

        [SqlFact]
        public async Task Cancelled_token_fails_fast_without_snapshot()
        {
            string server = Servers().First();
            using (var c = Connect(server, "IntelisMeta_Aw"))
            {
                var cts = new CancellationTokenSource();
                cts.Cancel();
                var sw = Stopwatch.StartNew();
                var r = await new MetadataLoader().LoadAsync(c, cts.Token);
                Assert.True(sw.ElapsedMilliseconds < 1000);
                Assert.Equal(LoadStatus.Failed, r.Status);
                Assert.Null(r.Snapshot);
            }
            using (var c = Connect(server, "IntelisMeta_Aw"))
            {
                var cts = new CancellationTokenSource();
                var t = new MetadataLoader().LoadAsync(c, cts.Token);
                cts.CancelAfter(1);
                var sw = Stopwatch.StartNew();
                var r = await t;
                Assert.True(sw.ElapsedMilliseconds < 1000 + 600, "mid-flight cancel took " + sw.ElapsedMilliseconds);
                if (r.Status == LoadStatus.Failed) Assert.Null(r.Snapshot);
            }
        }

        [SqlFact]
        public async Task Failed_optional_set_gives_partial_with_required_data()
        {
            foreach (string server in Servers().Where(x => DatabasesFor(x).Contains("IntelisMeta_Aw")))
                foreach (string fault in new[] { "parameters", "foreignKeys", "databases", "primaryKeys", "triggers" })
                    using (var c = Connect(server, "IntelisMeta_Aw"))
                    {
                        var r = await new MetadataLoader { FaultSets = new HashSet<string> { fault } }.LoadAsync(c, CancellationToken.None);
                        Assert.True(r.Status == LoadStatus.Partial, $"{server} {fault}: {r.Status} {r.ErrorOrNull}");
                        var act = Actual(r.Snapshot);
                                                Assert.Equal(645, act["columns"]);
                        Assert.Equal(70, act["Table"]);
                        if (fault == "parameters") Assert.Equal(0, act["parameters"]); else Assert.Equal(65, act["parameters"]);
                        if (fault == "foreignKeys") Assert.Equal(0, act["foreignKeys"]);
                    }
        }

        [SqlFact]
        public async Task Failed_required_set_gives_failed()
        {
            using (var c = Connect(Servers().First(), "IntelisMeta_RO"))
            {
                var r = await new MetadataLoader { FaultSets = new HashSet<string> { "columns" } }.LoadAsync(c, CancellationToken.None);
                Assert.Equal(LoadStatus.Failed, r.Status);
                Assert.Null(r.Snapshot);
            }
        }

        [SqlFact]
        [Trait("Category", "Perf")]
        public async Task Perf_100k_load_and_stamp()
        {
            if (!DatabasesFor("localhost").Contains("IntelisMeta_100k")) return;
            using (var c = Connect("localhost", "IntelisMeta_100k"))
            {
                var loader = new MetadataLoader();
                await loader.LoadAsync(c, CancellationToken.None); // warm up
                var sw = Stopwatch.StartNew();
                var r = await loader.LoadAsync(c, CancellationToken.None);
                double load = sw.Elapsed.TotalMilliseconds;
                sw.Restart();
                var st = await loader.ProbeStampAsync(c, CancellationToken.None, r.Snapshot.Stamp.ColumnCount);
                double stamp = sw.Elapsed.TotalMilliseconds;
                _out.WriteLine($"100k load {load:F0} ms, stamp {stamp:F1} ms");
                Assert.Equal(LoadStatus.Complete, r.Status);
                if (PerfAssert) { Assert.True(load <= 1500, "load " + load); Assert.True(stamp <= 50, "stamp " + stamp); }
            }
            using (var c = Connect("localhost", "IntelisMeta_Aw"))
            {
                var loader = new MetadataLoader();
                await loader.LoadAsync(c, CancellationToken.None);
                var sw = Stopwatch.StartNew();
                await loader.LoadAsync(c, CancellationToken.None);
                _out.WriteLine($"Aw load {sw.Elapsed.TotalMilliseconds:F0} ms");
                if (PerfAssert) Assert.True(sw.Elapsed.TotalMilliseconds <= 300);
            }
        }
    }
}
