using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Host.Tests.Connections;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using Xunit;

namespace SsmsIntelis.Host.Tests.CrossDb
{
    public sealed class DbCatalog : ISchemaCatalog
    {
        private readonly string[] _dbs;
        public DbCatalog(string name, params string[] dbs) { DatabaseName = name; _dbs = dbs; }
        public string DatabaseName { get; }
        public string DefaultSchema => "dbo";
        public IReadOnlyList<string> Databases => _dbs;
        public IReadOnlyList<string> Schemas => new string[0];
        public IReadOnlyList<CatalogObject> Objects => new CatalogObject[0];
        public bool TryGetObject(string s, string n, out CatalogObject o) { o = default(CatalogObject); return false; }
        public IReadOnlyList<CatalogColumn> GetColumns(int id) => new CatalogColumn[0];
        public IReadOnlyList<CatalogParameter> GetParameters(int id) => new CatalogParameter[0];
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int id) => new CatalogForeignKey[0];
    }

    public class CrossDatabaseTests
    {
        private static readonly ConnectionKey Cur = new ConnectionKey("srv", "Cur", @"windows:D\me");
        private FakeGateway _gw;
        private ConnectionTracker _tr;
        private List<string> _log;
        private List<string> _ready;
        private DbCatalog _cur;

        private void Setup(int max = 8, Func<string, string, bool> allowed = null, params string[] extra)
        {
            _gw = new FakeGateway();
            _log = new List<string>();
            _ready = new List<string>();
            var dbs = new[] { "Cur", "Other", "Third" }.Concat(extra).ToArray();
            _cur = new DbCatalog("Cur", dbs);
            _gw.Catalogs[Cur] = _cur;
            _tr = new ConnectionTracker(_gw, null, a => a(), (f, k) => ct => Task.FromResult<DbConnection>(null), max, allowed,
                m => { lock (_log) _log.Add(m); });
            _tr.ReferencedDatabaseReady += (fr, db) => { lock (_ready) _ready.Add(fr + ":" + db); };
            Connect("f1");
        }

        private void Connect(string frame)
        {
            _tr.OnFacts(new ConnectionFacts { FrameId = frame, Server = "srv", Database = "Cur", Source = FactSource.EditorEvent,
                SourceFrameId = frame, AuthKind = AuthKind.Windows, UserName = @"D\me" });
        }

        private ICrossDatabaseCatalog Cross(string frame = "f1") => (ICrossDatabaseCatalog)_tr.CatalogFor(frame);
        private static ConnectionKey K(string db) => new ConnectionKey("srv", db, @"windows:D\me");
        private int ActivationsFor(string db) { lock (_gw.Activations) return _gw.Activations.Count(k => k.Database == db); }
        private void MakeReady(string db) { lock (_gw.Catalogs) _gw.Catalogs[K(db)] = new DbCatalog(db); _gw.Raise(K(db), LoadStatus.Complete); }

        [Fact]
        public void CatalogFor_wraps_current_catalog_and_delegates()
        {
            Setup();
            var c = _tr.CatalogFor("f1");
            Assert.IsType<CrossDatabaseCatalog>(c);
            Assert.IsAssignableFrom<ICrossDatabaseCatalog>(c);
            Assert.Equal("Cur", c.DatabaseName);
            Assert.Equal("dbo", c.DefaultSchema);
            Assert.Same(_cur.Databases, c.Databases);
            Assert.Same(c, _tr.CatalogFor("f1"));
        }

        [Fact]
        public void CatalogFor_returns_new_wrapper_when_snapshot_changes()
        {
            Setup();
            var a = _tr.CatalogFor("f1");
            _gw.Catalogs[Cur] = new DbCatalog("Cur", "Cur", "Other");
            Assert.NotSame(a, _tr.CatalogFor("f1"));
        }

        [Fact]
        public void First_call_requests_load_second_does_not()
        {
            Setup();
            Assert.False(Cross().TryGetDatabase("Other", out var c));
            Assert.Null(c);
            Assert.Equal(1, ActivationsFor("Other"));
            Assert.False(Cross().TryGetDatabase("Other", out _));
            Assert.Equal(1, ActivationsFor("Other"));
        }

        [Fact]
        public void Ready_raises_event_once_then_true()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            MakeReady("Other");
            Assert.Equal(new[] { "f1:Other" }, _ready);
            Assert.True(Cross().TryGetDatabase("Other", out var c));
            Assert.Equal("Other", c.DatabaseName);
            _gw.Raise(K("Other"), LoadStatus.Complete);
            Assert.Single(_ready);
        }

        [Fact]
        public void Name_is_ignore_case()
        {
            Setup();
            Cross().TryGetDatabase("OTHER", out _);
            MakeReady("Other");
            Assert.True(Cross().TryGetDatabase("other", out _));
            Assert.Equal(1, ActivationsFor("Other"));
        }

        [Fact]
        public void Unknown_database_is_false_without_activate()
        {
            Setup();
            Assert.False(Cross().TryGetDatabase("Nope", out _));
            Assert.Empty(_gw.Activations.Where(k => k.Database == "Nope"));
        }

        [Fact]
        public void Current_database_is_false_without_activate()
        {
            Setup();
            int before = _gw.Activations.Count;
            Assert.False(Cross().TryGetDatabase("cur", out _));
            Assert.Equal(before, _gw.Activations.Count);
        }

        [Fact]
        public void Filtered_database_is_false_without_activate()
        {
            Setup(8, (s, d) => d != "Other");
            Assert.False(Cross().TryGetDatabase("Other", out _));
            Assert.Equal(0, ActivationsFor("Other"));
            Assert.False(Cross().TryGetDatabase("Third", out _));
            Assert.Equal(1, ActivationsFor("Third"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Empty_name_is_false(string name)
        {
            Setup();
            Assert.False(Cross().TryGetDatabase(name, out var c));
            Assert.Null(c);
        }

        [Fact]
        public void Key_uses_server_and_principal_of_the_frame()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            Assert.Contains(_gw.Activations, k => k.Equals(K("Other")));
        }

        [Fact]
        public void Factory_changes_database_inside_the_factory_task()
        {
            Setup();
            var conn = new FakeConn();
            _tr = new ConnectionTracker(_gw, null, a => a(), (f, k) => ct => Task.FromResult<DbConnection>(conn));
            Connect("f2");
            _gw.Catalogs[Cur] = _cur;
            var x = (ICrossDatabaseCatalog)_tr.CatalogFor("f2");
            x.TryGetDatabase("Other", out _);
            Assert.Empty(conn.Changed);
            var f = _gw.Factories[K("Other")];
            var got = f(CancellationToken.None).GetAwaiter().GetResult();
            Assert.Same(conn, got);
            Assert.Equal(new[] { "Other" }, conn.Changed);
        }

        [Fact]
        public void Ninth_database_evicts_least_recently_used()
        {
            Setup(8, null, "D1", "D2", "D3", "D4", "D5", "D6", "D7");
            string[] names = { "Other", "Third", "D1", "D2", "D3", "D4", "D5", "D6" };
            foreach (var n in names) Cross().TryGetDatabase(n, out _);
            Assert.Empty(_gw.Evictions);
            Cross().TryGetDatabase("D7", out _);
            Assert.Single(_gw.Evictions);
            Assert.Equal("Other", _gw.Evictions[0].Database);
        }

        [Fact]
        public void Use_refreshes_lru_order()
        {
            Setup(3, null, "D1", "D2");
            MakeReady("Other");
            foreach (var n in new[] { "Other", "Third", "D1" }) Cross().TryGetDatabase(n, out _);
            Cross().TryGetDatabase("Other", out _); // touch
            Cross().TryGetDatabase("D2", out _);
            Assert.Single(_gw.Evictions);
            Assert.Equal("Third", _gw.Evictions[0].Database);
        }

        [Fact]
        public void Evicted_entry_is_requested_again()
        {
            Setup(1);
            Cross().TryGetDatabase("Other", out _);
            Cross().TryGetDatabase("Third", out _);
            Assert.Equal("Other", _gw.Evictions[0].Database);
            Cross().TryGetDatabase("Other", out _);
            Assert.Equal(2, ActivationsFor("Other"));
        }

        [Fact]
        public void Current_database_of_another_frame_is_never_evicted()
        {
            Setup(1);
            _gw.Catalogs[K("Other")] = new DbCatalog("Other");
            _tr.OnFacts(new ConnectionFacts { FrameId = "f2", Server = "srv", Database = "Other", Source = FactSource.EditorEvent,
                SourceFrameId = "f2", AuthKind = AuthKind.Windows, UserName = @"D\me" });
            Cross().TryGetDatabase("Other", out _);
            Cross().TryGetDatabase("Third", out _);
            Assert.DoesNotContain(_gw.Evictions, k => k.Database == "Other");
        }

        [Fact]
        public void Failed_load_is_unavailable_until_refresh()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            _gw.Raise(K("Other"), LoadStatus.Failed);
            Assert.Empty(_ready);
            Assert.False(Cross().TryGetDatabase("Other", out _));
            Assert.False(Cross().TryGetDatabase("Other", out _));
            Assert.Equal(1, ActivationsFor("Other"));
            Assert.Contains(_log, l => l.StartsWith("cross-db unavailable db=Other"));
            _tr.Refresh("f1");
            Assert.Contains(K("Other"), _gw.Refreshes);
            MakeReady("Other");
            Assert.True(Cross().TryGetDatabase("Other", out _));
            Assert.Equal(new[] { "f1:Other" }, _ready);
        }

        [Fact]
        public void Failed_does_not_hide_a_ready_snapshot()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            MakeReady("Other");
            _gw.Raise(K("Other"), LoadStatus.Failed); // reload failed, old kept
            Assert.True(Cross().TryGetDatabase("Other", out _));
        }

        [Fact]
        public void Refresh_force_refreshes_referenced_keys_of_the_frame()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            MakeReady("Other");
            Cross().TryGetDatabase("Third", out _);
            _tr.Refresh("f1");
            Assert.Contains(K("Other"), _gw.Refreshes);
            Assert.Contains(K("Third"), _gw.Refreshes);
            Assert.Contains(Cur, _gw.Refreshes);
        }

        [Fact]
        public void Refresh_of_other_frame_does_not_touch_these_keys()
        {
            Setup();
            Connect("f2");
            Cross().TryGetDatabase("Other", out _);
            _tr.Refresh("f2");
            Assert.DoesNotContain(K("Other"), _gw.Refreshes);
        }

        [Fact]
        public void Two_frames_share_one_load_and_both_are_notified()
        {
            Setup();
            Connect("f2");
            Cross("f1").TryGetDatabase("Other", out _);
            Cross("f2").TryGetDatabase("Other", out _);
            Assert.Equal(1, ActivationsFor("Other"));
            MakeReady("Other");
            Assert.Equal(new[] { "f1:Other", "f2:Other" }, _ready.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Log_lines_request_and_ready_without_secrets()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            MakeReady("Other");
            Assert.Contains("cross-db request db=Other", _log);
            Assert.Contains("cross-db ready db=Other", _log);
            Assert.All(_log, l => Assert.DoesNotContain("me", l.Replace("db=", "")));
        }

        [Fact]
        public void Already_loaded_database_logs_ready_once_without_request()
        {
            Setup();
            lock (_gw.Catalogs) _gw.Catalogs[K("Other")] = new DbCatalog("Other");
            Assert.True(Cross().TryGetDatabase("Other", out _));
            Assert.True(Cross().TryGetDatabase("Other", out _));
            Assert.Equal(1, _log.Count(l => l == "cross-db ready db=Other source=loaded"));
            Assert.DoesNotContain(_log, l => l.StartsWith("cross-db request"));
        }

        [Fact]
        public void Frame_without_connection_has_no_catalog()
        {
            Setup();
            Assert.Null(_tr.CatalogFor("nope"));
        }

        [Fact]
        public void New_key_resets_references()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            var before = _tr.CatalogFor("f1");
            var k2 = new ConnectionKey("srv", "Third", @"windows:D\me");
            _gw.Catalogs[k2] = new DbCatalog("Third", "Cur", "Third", "Other");
            _tr.OnFacts(new ConnectionFacts { FrameId = "f1", Server = "srv", Database = "Third", Source = FactSource.EditorEvent,
                SourceFrameId = "f1", AuthKind = AuthKind.Windows, UserName = @"D\me" });
            Assert.NotSame(before, _tr.CatalogFor("f1"));
            Assert.Equal("Third", _tr.CatalogFor("f1").DatabaseName);
        }

        [Fact]
        public void Gateway_exception_does_not_escape()
        {
            Setup();
            var cat = new DbCatalog("Cur", "Cur", "Other");
            _gw.Catalogs[Cur] = cat;
            Assert.False(Cross().TryGetDatabase("Other", out _));
        }

        [Fact]
        public void Concurrent_calls_with_ready_events_one_activate_per_key()
        {
            Setup(8, null, "D1", "D2", "D3");
            string[] names = { "Other", "Third", "D1", "D2", "D3" };
            var errors = new List<Exception>();
            var start = new ManualResetEventSlim();
            var threads = Enumerable.Range(0, 8).Select(t => new Thread(() =>
            {
                try
                {
                    start.Wait();
                    for (int i = 0; i < 500; i++) Cross().TryGetDatabase(names[(i + t) % names.Length], out _);
                }
                catch (Exception e) { lock (errors) errors.Add(e); }
            })).ToList();
            var raiser = new Thread(() =>
            {
                try
                {
                    start.Wait();
                    foreach (var n in names) { Thread.Sleep(1); MakeReady(n); }
                }
                catch (Exception e) { lock (errors) errors.Add(e); }
            });
            threads.ForEach(t => t.Start());
            raiser.Start();
            start.Set();
            threads.ForEach(t => t.Join());
            raiser.Join();
            Assert.Empty(errors);
            foreach (var n in names) Assert.Equal(1, ActivationsFor(n));
            foreach (var n in names) Assert.True(Cross().TryGetDatabase(n, out _));
        }

        [Fact]
        public void Ready_path_allocates_nothing_and_is_fast()
        {
            Setup();
            Cross().TryGetDatabase("Other", out _);
            MakeReady("Other");
            var c = Cross();
            for (int i = 0; i < 1000; i++) c.TryGetDatabase("Other", out _);
            long before = Alloc();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100000; i++) c.TryGetDatabase("Other", out _);
            sw.Stop();
            long bytes = Alloc() - before;
            if (bytes >= 0) Assert.True(bytes < 4096, "allocated " + bytes);
            Assert.True(sw.Elapsed.TotalMilliseconds / 100000 * 1000 < 20, "mean us " + sw.Elapsed.TotalMilliseconds * 10);
        }

        // ---- ShouldRestartAfterLoad ----

        [Theory]
        [InlineData("SELECT * FROM Other.", "Other", true)]
        [InlineData("SELECT * FROM Other.", "other", true)]
        [InlineData("SELECT * FROM Other.", "Third", false)]
        [InlineData("SELECT * FROM Other.dbo.T t WHERE t.", "Other", true)]
        [InlineData("SELECT * FROM [Other].dbo.T t WHERE ", "Other", true)]
        [InlineData("SELECT * FROM dbo.T t WHERE t.", "Other", false)]
        [InlineData("SELECT ", "Other", false)]
        public void ShouldRestartAfterLoad_cases(string text, string db, bool expected)
        {
            using (var c = new CompletionController())
                Assert.Equal(expected, c.ShouldRestartAfterLoad(new StringTextSource(text), text.Length, db));
        }

        [Fact]
        public void ShouldRestartAfterLoad_never_throws()
        {
            using (var c = new CompletionController())
            {
                Assert.False(c.ShouldRestartAfterLoad(null, 0, "Other"));
                Assert.False(c.ShouldRestartAfterLoad(new StringTextSource("x"), 99, "Other"));
                Assert.False(c.ShouldRestartAfterLoad(new StringTextSource("x"), 0, null));
            }
        }

        [Fact]
        public void ShouldRestartAfterLoad_after_dispose_is_false()
        {
            var c = new CompletionController();
            c.Dispose();
            Assert.False(c.ShouldRestartAfterLoad(new StringTextSource("SELECT * FROM Other."), 20, "Other"));
        }

        // ---- glyphs ----

        [Fact]
        public void Every_kind_has_a_glyph()
        {
            foreach (CompletionItemKind k in Enum.GetValues(typeof(CompletionItemKind)))
                Assert.NotEqual("Misc", ItemPresenter.GlyphFor(k));
        }

        [Theory]
        [InlineData(CompletionItemKind.Trigger, "Event")]
        [InlineData(CompletionItemKind.Snippet, "Snippet")]
        [InlineData(CompletionItemKind.StarExpansion, "SelectAll")]
        public void New_kinds_glyphs(CompletionItemKind k, string id) => Assert.Equal(id, ItemPresenter.GlyphFor(k));

        private static long Alloc()
        {
#if NET48
            return -1;
#else
            return GC.GetAllocatedBytesForCurrentThread();
#endif
        }

        private sealed class FakeConn : DbConnection
        {
            public readonly List<string> Changed = new List<string>();
            public override string ConnectionString { get; set; }
            public override string Database => "";
            public override string DataSource => "";
            public override string ServerVersion => "";
            public override ConnectionState State => ConnectionState.Open;
            public override void ChangeDatabase(string databaseName) { Changed.Add(databaseName); }
            public override void Close() { }
            public override void Open() { }
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }
    }

}
