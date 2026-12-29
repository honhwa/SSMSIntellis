using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using Xunit;

namespace SsmsIntelis.Host.Tests.Connections
{
    public sealed class FakeGateway : IMetadataGateway
    {
        public readonly List<ConnectionKey> Activations = new List<ConnectionKey>();
        public readonly List<ConnectionKey> Refreshes = new List<ConnectionKey>();
        public readonly List<ConnectionKey> Evictions = new List<ConnectionKey>();
        public readonly Dictionary<ConnectionKey, Func<CancellationToken, Task<DbConnection>>> Factories = new Dictionary<ConnectionKey, Func<CancellationToken, Task<DbConnection>>>();
        public readonly List<string> Executed = new List<string>();
        public readonly Dictionary<ConnectionKey, ISchemaCatalog> Catalogs = new Dictionary<ConnectionKey, ISchemaCatalog>();
        public bool Popup;
        public event Action<ConnectionKey, LoadStatus> SnapshotChanged;
        public bool PopupOpen { set { Popup = value; } }
        public ISchemaCatalog TryGetCatalog(ConnectionKey k) { lock (Catalogs) { return Catalogs.TryGetValue(k, out var c) ? c : null; } }
        public readonly HashSet<ConnectionKey> Known = new HashSet<ConnectionKey>();
        public bool Filtered;
        public bool HasState(ConnectionKey k) { lock (Known) return Known.Contains(k); }
        public void Activate(ConnectionKey k, Func<CancellationToken, Task<DbConnection>> f) { lock (Activations) { Activations.Add(k); Factories[k] = f; } if (!Filtered) lock (Known) Known.Add(k); }
        public void Evict(ConnectionKey k) { lock (Evictions) Evictions.Add(k); lock (Known) Known.Remove(k); lock (Catalogs) Catalogs.Remove(k); }
        /// <summary>Simulates MetadataService idle eviction (no Evict call from the tracker).</summary>
        public void IdleEvict(ConnectionKey k) { lock (Known) Known.Remove(k); lock (Catalogs) Catalogs.Remove(k); }
        public void Refresh(ConnectionKey k, bool force) { Assert.True(force); lock (Refreshes) Refreshes.Add(k); }
        public void NotifyBatchExecuted(ConnectionKey k, string t) { lock (Executed) Executed.Add(t); }
        public void Raise(ConnectionKey k, LoadStatus s) { SnapshotChanged?.Invoke(k, s); }
    }

    public sealed class FakeCatalog : ISchemaCatalog
    {
        public string DatabaseName => "db";
        public string DefaultSchema => "dbo";
        public IReadOnlyList<string> Databases => new string[0];
        public IReadOnlyList<string> Schemas => new string[0];
        public IReadOnlyList<CatalogObject> Objects => new CatalogObject[7];
        public bool TryGetObject(string s, string n, out CatalogObject o) { o = default(CatalogObject); return false; }
        public IReadOnlyList<CatalogColumn> GetColumns(int id) => new CatalogColumn[0];
        public IReadOnlyList<CatalogParameter> GetParameters(int id) => new CatalogParameter[0];
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int id) => new CatalogForeignKey[0];
    }

    public class ConnectionTrackerTests
    {
        private DateTime _t = new DateTime(2026, 12, 19, 23, 43, 0, DateTimeKind.Utc);
        private FakeGateway _gw;

        private ConnectionTracker Make(bool inline = true)
        {
            _gw = new FakeGateway();
            return new ConnectionTracker(_gw, () => _t, inline ? (Action<Action>)(a => a()) : null,
                (f, k) => ct => Task.FromResult<DbConnection>(null));
        }

        private static ConnectionFacts F(string frame, string server, string db, FactSource src = FactSource.EditorEvent,
            string srcFrame = null, bool? connected = null, AuthKind auth = AuthKind.Windows, string user = @"D\me") =>
            new ConnectionFacts { FrameId = frame, Server = server, Database = db, Source = src, SourceFrameId = srcFrame ?? frame,
                IsConnected = connected, AuthKind = auth, UserName = user };

        [Fact]
        public void Spike003_Replay()
        {
            var tr = Make();
            tr.OnFacts(F("q8", "localhost", "IntelisA", FactSource.ServiceEvent));            // S1
            tr.OnFacts(F("q8", "localhost", "IntelisB"));                                      // S2
            tr.OnFacts(F("q8", "localhost", "IntelisA"));                                      // S3
            _t = _t.AddSeconds(30);
            // F3: OE connect to SQL2025 triggers a poll on q8 that reads the OE connection.
            tr.OnFacts(F("q8", @"localhost\SQL2025", "", FactSource.FocusPoll, srcFrame: "oe"));
            Assert.Equal("IntelisA", tr.KeyFor("q8").Database);
            Assert.Equal("localhost", tr.KeyFor("q8").Server);
            // S5: new tab, empty DB first
            tr.OnFacts(F("q9", @"localhost\SQL2025", "", FactSource.ServiceEvent));
            int before = _gw.Activations.Count;
            Assert.DoesNotContain(_gw.Activations, k => k.Server.Contains("SQL2025"));
            tr.OnFacts(F("q9", @"localhost\SQL2025", "master"));
            Assert.Equal(before + 1, _gw.Activations.Count);
            Assert.Equal("master", tr.KeyFor("q9").Database);
            // S7 disconnect keeps server with empty DB
            tr.OnFacts(new ConnectionFacts { FrameId = "q9", Server = @"localhost\SQL2025", Database = "", IsDisconnectEvent = true, Source = FactSource.EditorEvent, AuthKind = AuthKind.Windows });
            Assert.Equal(StatusKind.NotConnected, tr.StatusFor("q9").Kind);
            Assert.Null(tr.CatalogFor("q9"));
            // S8 reconnect
            tr.OnFacts(F("q9", @"localhost\SQL2025", "master"));
            Assert.Equal("master", tr.KeyFor("q9").Database);
            // S9 cancelled new tab: last-used server, empty DB, after a disconnect
            tr.OnFacts(F("q10", @"localhost\SQL2025", "", FactSource.ServiceEvent, connected: false));
            Assert.Equal(StatusKind.NotConnected, tr.StatusFor("q10").Kind);
            tr.OnFacts(F("q10", @"localhost\SQL2025", "", FactSource.ServiceEvent));
            Assert.Null(tr.KeyFor("q10"));
            // S10 back to q8
            _t = _t.AddSeconds(5);
            tr.OnFacts(F("q8", "localhost", "IntelisA", FactSource.FocusPoll));
            Assert.Equal("localhost/IntelisA", tr.KeyFor("q8").Server + "/" + tr.KeyFor("q8").Database);
        }

        [Fact]
        public void EditorBeatsPollWithin500ms()
        {
            var tr = Make();
            tr.OnFacts(F("a", "s", "d1"));
            _t = _t.AddMilliseconds(200);
            tr.OnFacts(F("a", "s", "d2", FactSource.FocusPoll));
            Assert.Equal("d1", tr.KeyFor("a").Database);
            _t = _t.AddMilliseconds(400);
            tr.OnFacts(F("a", "s", "d2", FactSource.FocusPoll));
            Assert.Equal("d2", tr.KeyFor("a").Database);
        }

        [Fact]
        public void IdenticalFacts_OneActivate_TabSwitchNoReload()
        {
            var tr = Make();
            for (int i = 0; i < 20; i++) tr.OnFacts(F("a", "S", "D", FactSource.ServiceEvent));
            Assert.Single(_gw.Activations);
            tr.OnFacts(F("b", "S", "E"));
            Assert.Equal(2, _gw.Activations.Count);
            for (int i = 0; i < 10; i++) { tr.OnFacts(F("a", "s", "d", FactSource.ServiceEvent)); tr.OnFacts(F("b", "S", "E", FactSource.ServiceEvent)); }
            Assert.Equal(2, _gw.Activations.Count);
        }

        [Fact]
        public void SqlAuth_PrincipalIsLogin_NoPasswordInOutput()
        {
            var tr = Make();
            var pw = new SecureString();
            foreach (char c in "Sup3rSecretPw!") pw.AppendChar(c);
            var f = F("a", "S", "D", auth: AuthKind.Sql, user: "intelis_sql");
            f.Password = pw;
            tr.OnFacts(f);
            Assert.Equal("intelis_sql", tr.KeyFor("a").Principal);
            string all = f + tr.KeyFor("a").ToString() + tr.StatusFor("a") + _gw.Activations[0];
            Assert.DoesNotContain("Sup3rSecretPw", all);
        }

        [Fact]
        public void DefaultFactory_SqlAuth_DoesNotThrowOnBuild()
        {
            _gw = new FakeGateway();
            var tr = new ConnectionTracker(_gw, () => _t, a => a());
            var pw = new SecureString(); pw.AppendChar('x');
            var f = F("a", "S", "D", auth: AuthKind.Sql, user: "u"); f.Password = pw;
            tr.OnFacts(f);
            Assert.Single(_gw.Activations);
        }

        [Theory]
        [InlineData(AuthKind.Entra)]
        [InlineData(AuthKind.Unknown)]
        public void UnsupportedAuth_ScriptLocal_NoLoad(AuthKind k)
        {
            var tr = Make();
            tr.OnFacts(F("a", "S", "D", auth: k));
            var st = tr.StatusFor("a");
            Assert.Equal(StatusKind.ScriptLocal, st.Kind);
            Assert.False(string.IsNullOrEmpty(st.Text));
            Assert.Empty(_gw.Activations);
            Assert.Null(tr.CatalogFor("a"));
        }

        [Fact]
        public void Refresh_NotConnected_NoOp_WithText()
        {
            var tr = Make();
            tr.OnFacts(F("a", "S", "D", connected: false));
            var st = tr.Refresh("a");
            Assert.Equal(StatusKind.NotConnected, st.Kind);
            Assert.False(string.IsNullOrEmpty(st.Text));
            Assert.Empty(_gw.Refreshes);
            tr.Refresh("unknown");
        }

        [Fact]
        public void Refresh_Execute_Status_Popup()
        {
            var tr = Make();
            tr.OnFacts(F("a", "S", "D"));
            Assert.Equal(StatusKind.Loading, tr.StatusFor("a").Kind);
            tr.Refresh("a");
            Assert.Single(_gw.Refreshes);
            tr.NotifyExecuted("a", "ALTER TABLE x");
            Assert.Single(_gw.Executed);
            var key = tr.KeyFor("a");
            _gw.Raise(key, LoadStatus.Failed);
            Assert.Equal(StatusKind.Failed, tr.StatusFor("a").Kind);
            _gw.Catalogs[key] = new FakeCatalog();
            _gw.Raise(key, LoadStatus.Complete);
            var s = tr.StatusFor("a");
            Assert.Equal(StatusKind.Ready, s.Kind);
            Assert.Equal(7, s.ObjectCount);
            Assert.NotNull(tr.CatalogFor("a"));

            var hold = new PopupHold(_gw);
            var h1 = hold.Begin(); var h2 = hold.Begin();
            Assert.True(_gw.Popup);
            h1.Dispose(); h1.Dispose();
            Assert.True(_gw.Popup);
            h2.Dispose();
            Assert.False(_gw.Popup);
        }

        [Fact]
        public void Stress_FourFrames_SixThreads()
        {
            var tr = Make(inline: false);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var errors = new List<Exception>();
            var threads = Enumerable.Range(0, 6).Select(t => new Thread(() =>
            {
                var r = new Random(t);
                try
                {
                    for (int i = 0; i < 8000 / 6 + 1; i++)
                    {
                        string fr = "f" + r.Next(4);
                        var f = F(fr, "S" + r.Next(2), r.Next(3) == 0 ? "" : "D" + r.Next(3), (FactSource)r.Next(4),
                            r.Next(2) == 0 ? fr : "oe", r.Next(5) == 0 ? (bool?)false : null, (AuthKind)r.Next(4));
                        tr.OnFacts(f); tr.CatalogFor(fr); tr.StatusFor(fr);
                    }
                }
                catch (Exception e) { lock (errors) errors.Add(e); }
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            Assert.Empty(errors);
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), sw.Elapsed.ToString());
        }

        [Fact]
        public void CatalogFor_Fast_And_OnFacts_Fast()
        {
            var tr = Make(inline: false);
            tr.OnFacts(F("a", "S", "D"));
            Thread.Sleep(200);
            _gw.Catalogs[tr.KeyFor("a")] = new FakeCatalog();
            for (int i = 0; i < 1000; i++) tr.CatalogFor("a");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100000; i++) tr.CatalogFor("a");
            Assert.True(sw.Elapsed.TotalMilliseconds / 100000 < 0.001, sw.Elapsed.ToString());
            var f = F("a", "S", "D", FactSource.ServiceEvent);
            tr.OnFacts(f);
            sw.Restart();
            for (int i = 0; i < 100; i++) tr.OnFacts(f);
            Assert.True(sw.Elapsed.TotalMilliseconds / 100 < 0.1, sw.Elapsed.ToString());
        }

        [Fact]
        public void Integration_Ready()
        {
            if (Environment.GetEnvironmentVariable("INTELIS_SQL_TESTS") != "1") return;
            var cache = new SsmsIntelis.Metadata.Cache.DiskCache(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intelis_host002_" + Guid.NewGuid().ToString("N")));
            using (var svc = new MetadataService(cache))
            using (var tr = new ConnectionTracker(new MetadataGateway(svc)))
            {
                var fx = F("a", "localhost", "IntelisMeta_Aw"); fx.TrustServerCertificate = true; tr.OnFacts(fx);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.Elapsed < TimeSpan.FromSeconds(2) && tr.StatusFor("a").Kind != StatusKind.Ready) Thread.Sleep(20);
                Assert.Equal(StatusKind.Ready, tr.StatusFor("a").Kind);
            }
        }

        [Fact]
        public void IdleEvicted_Snapshot_HealsOnFocusTypingStatusAndRefresh()
        {
            // Owner repro 2026-12-29: the window kept its key, the service idle-evicted the snapshot, suggestions went empty
            // and Refresh stayed "Loading" because the service had no state to reload.
            var tr = Make();
            tr.OnFacts(F("a", "S", "D"));
            var key = tr.KeyFor("a");
            Assert.Single(_gw.Activations);
            _gw.Catalogs[key] = new FakeCatalog();
            Assert.NotNull(tr.CatalogFor("a"));

            // Same-key events while state exists: no activation.
            for (int i = 0; i < 5; i++) { _t = _t.AddSeconds(10); tr.OnFacts(F("a", "S", "D", FactSource.ServiceEvent)); }
            Assert.Single(_gw.Activations);

            _gw.IdleEvict(key);
            _t = _t.AddSeconds(10);
            Assert.Null(tr.CatalogFor("a")); // typing heals
            Assert.Equal(2, _gw.Activations.Count);
            Assert.Null(tr.CatalogFor("a")); // state exists again: no repeat
            Assert.Equal(2, _gw.Activations.Count);

            _gw.IdleEvict(key);
            tr.StatusFor("a"); // within 5 s of the last heal: throttled
            Assert.Equal(2, _gw.Activations.Count);
            _t = _t.AddSeconds(6);
            tr.StatusFor("a"); // status bar poll heals
            Assert.Equal(3, _gw.Activations.Count);

            _gw.IdleEvict(key);
            _t = _t.AddSeconds(6);
            tr.OnFacts(F("a", "S", "D", FactSource.ServiceEvent)); // focus heals
            Assert.Equal(4, _gw.Activations.Count);

            _gw.IdleEvict(key);
            tr.Refresh("a"); // refresh heals without throttle, then reloads
            Assert.Equal(5, _gw.Activations.Count);
            Assert.Single(_gw.Refreshes);
            Assert.True(_gw.HasState(key));
        }

        [Fact]
        public void Heal_FilteredKey_TriedOnceUntilKeyChanges()
        {
            var tr = Make();
            _gw.Filtered = true;
            tr.OnFacts(F("a", "S", "D"));
            Assert.Single(_gw.Activations);
            for (int i = 0; i < 5; i++) { _t = _t.AddSeconds(10); tr.CatalogFor("a"); tr.StatusFor("a"); }
            Assert.Equal(2, _gw.Activations.Count); // one heal attempt, then it gives up
            _t = _t.AddSeconds(10);
            tr.OnFacts(F("a", "S", "E"));
            Assert.Equal(3, _gw.Activations.Count);
        }
    }
}
