using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Presentation;
using SsmsIntelis.Host.Usage;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Host.Tests.Usage
{
    public class UsageStoreTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "intelis-usage-" + Guid.NewGuid().ToString("N"));
        private DateTime _now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private readonly List<string> _log = new List<string>();

        public void Dispose()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { }
        }

        private string Folder => Path.Combine(_root, "usage");

        private UsageStore Store(int debounceMs = 60000, int max = UsageStore.MaxEntriesPerDatabase, string folder = null) =>
            new UsageStore(folder ?? Folder, () => _now, _log.Add, debounceMs, max);

        private static UsageRef Obj(string schema, string name, string db = "Shop") => new UsageRef(UsageGroup.Object, db, schema, name, null);

        private static UsageRef Col(string schema, string table, string column, string db = "Shop") => new UsageRef(UsageGroup.Column, db, schema, table, column);

        private static void Rec(UsageStore s, UsageRef u, string server = "SRV1", string db = "Shop") => s.Record(server, db, u);

        private double Score(UsageStore s, string name, string server = "SRV1", string db = "Shop") =>
            s.DecayedScore(server, db, UsageGroup.Object, "dbo", name, null);

        // ------------------------------------------------------------------ decay

        [Fact]
        public void Decay_halves_every_14_days_and_a_pick_adds_one()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                Assert.Equal(1.0, Score(s, "Orders"), 6);
                _now = _now.AddDays(14);
                Assert.Equal(0.5, Score(s, "Orders"), 6);
                Rec(s, Obj("dbo", "Orders"));
                Assert.Equal(1.5, Score(s, "Orders"), 6);
                _now = _now.AddDays(28);
                Assert.Equal(0.375, Score(s, "Orders"), 6);
                _now = _now.AddDays(7);
                Assert.Equal(0.375 * Math.Pow(0.5, 0.5), Score(s, "Orders"), 6);
            }
        }

        [Fact]
        public void A_clock_that_goes_backwards_does_not_inflate_the_score()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                _now = _now.AddDays(-5);
                Rec(s, Obj("dbo", "Orders"));
                Assert.Equal(2.0, Score(s, "Orders"), 6);
            }
        }

        [Fact]
        public void Keys_ignore_case_and_separate_objects_from_columns()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                Rec(s, Obj("DBO", "ORDERS"));
                Rec(s, Col("dbo", "Orders", "Id"));
                Rec(s, Col("DBO", "orders", "ID"));
                Assert.Equal(2, s.EntryCount("SRV1", "Shop"));
                Assert.Equal(2.0, Score(s, "Orders"), 6);
                Assert.Equal(2.0, s.DecayedScore("srv1", "SHOP", UsageGroup.Column, "dbo", "Orders", "id"), 6);
            }
        }

        [Fact]
        public void Empty_or_invalid_picks_are_ignored()
        {
            using (var s = Store())
            {
                s.Record("", "Shop", Obj("dbo", "Orders"));
                s.Record("SRV1", "", Obj("dbo", "Orders"));
                s.Record("SRV1", "Shop", Obj("", "Orders"));
                s.Record("SRV1", "Shop", Obj("dbo", ""));
                s.Record("SRV1", "Shop", new UsageRef(UsageGroup.Column, "Shop", "dbo", "Orders", null));
                s.Record("SRV1", "Shop", default(UsageRef));
                Assert.Equal(0, s.EntryCount("SRV1", "Shop"));
                s.Flush();
                Assert.False(Directory.Exists(Folder));
            }
        }

        // ------------------------------------------------------------------ snapshot, isolation

        [Fact]
        public void Snapshot_reports_levels_that_follow_the_decayed_score()
        {
            using (var s = Store())
            {
                for (int i = 0; i < 10; i++) Rec(s, Obj("dbo", "Hot"));
                Rec(s, Obj("dbo", "Cold"));
                Rec(s, Col("dbo", "Hot", "Id"));
                IDatabaseUsage snap = s.Snapshot("SRV1", "Shop");
                Assert.Equal(3, snap.Count);
                Assert.Equal(2, snap.ObjectCount);
                Assert.True(snap.ObjectLevel("DBO", "hot") > snap.ObjectLevel("dbo", "Cold"));
                Assert.True(snap.ObjectLevel("dbo", "Cold") > 0);
                Assert.Equal(0, snap.ObjectLevel("dbo", "Nope"));
                Assert.True(snap.ColumnLevel("dbo", "hot", "ID") > 0);
                Assert.Equal(0, snap.ColumnLevel("dbo", "Cold", "Id"));
                var seen = new HashSet<string>();
                for (int i = 0; i < snap.ObjectCount; i++)
                {
                    snap.GetObject(i, out string schema, out string name, out int level);
                    Assert.Equal(snap.ObjectLevel(schema, name), level);
                    seen.Add(name);
                }

                Assert.True(seen.SetEquals(new[] { "Hot", "Cold" }));
                Assert.Equal(UsageBoost.LevelOf(UsageStoreScore(s, "Hot")), snap.ObjectLevel("dbo", "Hot"));
                // A new pick shows up in the next snapshot; the old one stays unchanged (immutable).
                Rec(s, Obj("dbo", "Newer"));
                Assert.Equal(0, snap.ObjectLevel("dbo", "Newer"));
                Assert.True(s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Newer") > 0);
            }
        }

        private double UsageStoreScore(UsageStore s, string name) => Score(s, name);

        [Fact]
        public void Levels_age_with_the_clock_without_a_new_pick()
        {
            using (var s = Store())
            {
                for (int i = 0; i < 8; i++) Rec(s, Obj("dbo", "Orders"));
                int fresh = s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders");
                _now = _now.AddDays(56);
                int aged = s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders");
                Assert.True(aged < fresh && aged > 0, fresh + " -> " + aged);
                _now = _now.AddDays(400);
                Assert.Equal(0, s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders"));
            }
        }

        [Fact]
        public void Databases_and_servers_are_isolated()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"), "SRV1", "Shop");
                Rec(s, Obj("dbo", "Other"), "SRV1", "Arch");
                Rec(s, Obj("dbo", "Third"), "SRV2", "Shop");
                IUsageScores srv1 = s.ForServer("srv1");
                Assert.Same(srv1, s.ForServer("SRV1"));
                Assert.True(srv1.ForDatabase("shop").ObjectLevel("dbo", "Orders") > 0);
                Assert.Equal(0, srv1.ForDatabase("Shop").ObjectLevel("dbo", "Other"));
                Assert.True(srv1.ForDatabase("Arch").ObjectLevel("dbo", "Other") > 0);
                Assert.Equal(0, srv1.ForDatabase("Arch").ObjectLevel("dbo", "Orders"));
                Assert.Equal(0, s.ForServer("SRV2").ForDatabase("Shop").ObjectLevel("dbo", "Orders"));
                Assert.True(s.ForServer("SRV2").ForDatabase("Shop").ObjectLevel("dbo", "Third") > 0);
                Assert.Equal(0, s.ForServer("SRV3").ForDatabase("Shop").Count);
                Assert.Equal(0, s.ForServer("SRV1").ForDatabase("Unknown").ObjectCount);
            }
        }

        // ------------------------------------------------------------------ pruning

        [Fact]
        public void Pruning_keeps_the_limit_drops_the_lowest_decayed_scores_and_keeps_the_new_pick()
        {
            using (var s = Store(max: 20))
            {
                for (int i = 0; i < 30; i++) Rec(s, Obj("dbo", "Favourite"));
                for (int i = 0; i < 12; i++) Rec(s, Obj("dbo", "Old" + i));
                _now = _now.AddDays(60);
                for (int i = 0; i < 40; i++)
                {
                    Rec(s, Obj("dbo", "New" + i));
                    Assert.True(s.EntryCount("SRV1", "Shop") <= 20);
                    Assert.True(Score(s, "New" + i) > 0.99, "the pick just made must survive");
                }

                Assert.True(Score(s, "Favourite") > 0, "a high score outlives a flood of single picks");
                for (int i = 0; i < 12; i++) Assert.Equal(0.0, Score(s, "Old" + i));
            }
        }

        [Fact]
        public void The_default_limit_is_2000_entries()
        {
            using (var s = Store())
            {
                for (int i = 0; i < 2300; i++) Rec(s, Obj("dbo", "T" + i));
                int n = s.EntryCount("SRV1", "Shop");
                Assert.InRange(n, 1500, 2000);
            }
        }

        // ------------------------------------------------------------------ persistence

        [Fact]
        public void Nothing_is_created_on_disk_until_there_is_something_to_save()
        {
            using (var s = Store())
            {
                Assert.Equal(0, s.Snapshot("SRV1", "Shop").Count);
                s.Flush();
                s.Clear();
            }

            Assert.False(Directory.Exists(Folder));
        }

        [Fact]
        public void Round_trip_through_a_file_with_a_hashed_name()
        {
            using (var s = Store())
            {
                for (int i = 0; i < 3; i++) Rec(s, Obj("dbo", "Orders"));
                Rec(s, Col("sales", "Orders", "Total"));
                s.Flush();
            }

            string[] files = Directory.GetFiles(Folder);
            Assert.Single(files);
            string file = Path.GetFileName(files[0]);
            Assert.Matches(new Regex("^[0-9a-f]{32}\\.usage$"), file);
            Assert.Equal(UsageStore.FileNameFor("srv1", "SHOP"), file);
            Assert.DoesNotContain("orders", file, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("srv", file, StringComparison.OrdinalIgnoreCase);

            _now = _now.AddDays(14);
            using (var s2 = Store())
            {
                Assert.Equal(2, s2.EntryCount("SRV1", "Shop"));
                Assert.Equal(1.5, Score(s2, "Orders"), 6);
                Assert.Equal(0.5, s2.DecayedScore("SRV1", "Shop", UsageGroup.Column, "sales", "Orders", "Total"), 6);
                Assert.Equal(0, s2.EntryCount("SRV1", "Arch"));
                Assert.True(s2.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders") > 0);
            }

            Assert.Contains(_log, l => l.StartsWith("Usage: loaded 2 entries", StringComparison.Ordinal));
        }

        [Fact]
        public void A_file_belongs_to_one_server_and_database_only()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                Rec(s, Obj("dbo", "Orders"), "SRV2", "Shop");
                Rec(s, Obj("dbo", "Orders"), "SRV1", "Arch");
                s.Flush();
            }

            Assert.Equal(3, Directory.GetFiles(Folder, "*.usage").Length);
            Assert.Empty(Directory.GetFiles(Folder, "*.tmp"));
        }

        [Fact]
        public void Entries_forgotten_after_months_are_not_written()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Ancient"));
                s.Flush();
                _now = _now.AddDays(300);
                Rec(s, Obj("dbo", "Fresh"));
                s.Flush();
            }

            using (var s2 = Store())
            {
                Assert.Equal(1, s2.EntryCount("SRV1", "Shop"));
                Assert.Equal(0.0, Score(s2, "Ancient"));
            }
        }

        public static IEnumerable<object[]> CorruptFiles()
        {
            yield return new object[] { new byte[] { 1, 2, 3 } };
            yield return new object[] { new byte[0] };
            yield return new object[] { Encoding.UTF8.GetBytes("this is not a usage file, but it is long enough to read three ints and more") };
            yield return new object[] { Header(version: 99, count: 1) };
            yield return new object[] { Header(version: 1, count: 5) };       // announces entries that are not there
            yield return new object[] { Header(version: 1, count: -3) };
            yield return new object[] { Header(version: 1, count: 1, tail: new byte[] { 1 }) };
        }

        private static byte[] Header(int version, int count, byte[] tail = null)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(0x31555349);
                w.Write(version);
                w.Write(count);
                if (tail != null) w.Write(tail);
                w.Flush();
                return ms.ToArray();
            }
        }

        [Theory]
        [MemberData(nameof(CorruptFiles))]
        public void A_corrupt_or_unknown_file_is_ignored_with_one_info_line_and_replaced_on_the_next_save(byte[] content)
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, UsageStore.FileNameFor("SRV1", "Shop"));
            File.WriteAllBytes(path, content);
            using (var s = Store())
            {
                Assert.Equal(0, s.EntryCount("SRV1", "Shop"));
                Assert.Equal(0, s.Snapshot("SRV1", "Shop").Count);
                Assert.Single(_log, l => l.StartsWith("Usage: ignored", StringComparison.Ordinal));
                Assert.All(_log, l => Assert.DoesNotContain("Shop", l, StringComparison.OrdinalIgnoreCase));
                Rec(s, Obj("dbo", "Orders"));
                s.Flush();
            }

            using (var s2 = Store())
            {
                Assert.Equal(1, s2.EntryCount("SRV1", "Shop"));
            }
        }

        [Fact]
        public void A_file_with_unusable_values_is_ignored_as_a_whole()
        {
            Directory.CreateDirectory(Folder);
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(0x31555349);
                w.Write(1);
                w.Write(1);
                w.Write((byte)1);
                w.Write("dbo");
                w.Write("Orders");
                w.Write(string.Empty);
                w.Write(double.NaN);
                w.Write(DateTime.UtcNow.Ticks);
                w.Flush();
                File.WriteAllBytes(Path.Combine(Folder, UsageStore.FileNameFor("SRV1", "Shop")), ms.ToArray());
            }

            using (var s = Store())
            {
                Assert.Equal(0, s.EntryCount("SRV1", "Shop"));
                Assert.Single(_log, l => l.StartsWith("Usage: ignored", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void The_write_is_debounced_and_happens_after_the_last_pick()
        {
            using (var s = Store(debounceMs: 300))
            {
                Rec(s, Obj("dbo", "Orders"));
                Assert.False(Directory.Exists(Folder), "no write right after the pick");
                Rec(s, Obj("dbo", "Orders"));
                string path = Path.Combine(Folder, UsageStore.FileNameFor("SRV1", "Shop"));
                var deadline = DateTime.UtcNow.AddSeconds(10);
                while (!File.Exists(path) && DateTime.UtcNow < deadline) Thread.Sleep(25);
                Assert.True(File.Exists(path), "the debounce timer must write the file");
            }
        }

        [Fact]
        public void Dispose_flushes_pending_picks_and_later_picks_are_ignored()
        {
            var s = Store(debounceMs: 600000);
            Rec(s, Obj("dbo", "Orders"));
            Assert.False(Directory.Exists(Folder));
            s.Dispose();
            Assert.Single(Directory.GetFiles(Folder, "*.usage"));
            Rec(s, Obj("dbo", "Later"));
            s.Dispose();
            using (var s2 = Store())
            {
                Assert.Equal(1, s2.EntryCount("SRV1", "Shop"));
            }
        }

        [Fact]
        public void Flush_without_changes_does_not_rewrite_the_file()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                s.Flush();
                string path = Path.Combine(Folder, UsageStore.FileNameFor("SRV1", "Shop"));
                File.SetLastWriteTimeUtc(path, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                s.Flush();
                Assert.Equal(2000, File.GetLastWriteTimeUtc(path).Year);
            }
        }

        [Fact]
        public void Clear_removes_memory_and_files()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                Rec(s, Obj("dbo", "Orders"), "SRV2", "Arch");
                s.Flush();
                IDatabaseUsage before = s.Snapshot("SRV1", "Shop");
                Assert.Equal(1, before.ObjectCount);
                s.Clear();
                Assert.Empty(Directory.GetFiles(Folder));
                Assert.Equal(0, s.EntryCount("SRV1", "Shop"));
                Assert.Equal(0, s.Snapshot("SRV1", "Shop").Count);
                Assert.Equal(0, s.Snapshot("SRV2", "Arch").Count);
                Rec(s, Obj("dbo", "Again"));
                Assert.Equal(1, s.EntryCount("SRV1", "Shop"));
                Assert.Equal(1.0, Score(s, "Again"), 6);
                s.Flush();
            }

            using (var s2 = Store())
            {
                Assert.Equal(1, s2.EntryCount("SRV1", "Shop"));
                Assert.Equal(0, s2.EntryCount("SRV2", "Arch"));
            }
        }

        [Fact]
        public void Clear_also_removes_files_of_databases_not_touched_in_this_session()
        {
            using (var s = Store())
            {
                Rec(s, Obj("dbo", "Orders"));
                s.Flush();
            }

            using (var s2 = Store())
            {
                s2.Clear();
                Assert.Empty(Directory.GetFiles(Folder));
                Assert.Equal(0, s2.Snapshot("SRV1", "Shop").Count);
            }
        }

        [Fact]
        public void A_store_without_a_folder_works_in_memory_only()
        {
            using (var s = new UsageStore("", () => _now, _log.Add, 0))
            {
                Rec(s, Obj("dbo", "Orders"));
                s.Flush();
                Assert.True(s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders") > 0);
            }

            Assert.False(Directory.Exists(Folder));
        }

        [Fact]
        public void A_failing_save_is_logged_and_does_not_throw()
        {
            Directory.CreateDirectory(_root);
            string blocker = Path.Combine(_root, "file");
            File.WriteAllText(blocker, "x");
            using (var s = Store(folder: Path.Combine(blocker, "usage")))
            {
                Rec(s, Obj("dbo", "Orders"));
                s.Flush();
                Assert.Contains(_log, l => l.StartsWith("Usage: save failed", StringComparison.Ordinal));
                Assert.True(s.Snapshot("SRV1", "Shop").ObjectLevel("dbo", "Orders") > 0);
            }
        }

        [Fact]
        public void Thread_safety_smoke_test()
        {
            using (var s = Store(debounceMs: 20))
            {
                var errors = new List<Exception>();
                var tasks = new List<Task>();
                for (int t = 0; t < 6; t++)
                {
                    int id = t;
                    tasks.Add(Task.Run(() =>
                    {
                        try
                        {
                            for (int i = 0; i < 1500; i++)
                            {
                                Rec(s, Obj("dbo", "T" + (i % 60)), "SRV" + (id % 2), "Db" + (i % 3));
                                Rec(s, Col("dbo", "T" + (i % 60), "C" + (i % 5)), "SRV" + (id % 2), "Db" + (i % 3));
                            }
                        }
                        catch (Exception ex) { lock (errors) errors.Add(ex); }
                    }));
                }

                for (int t = 0; t < 3; t++)
                {
                    tasks.Add(Task.Run(() =>
                    {
                        try
                        {
                            for (int i = 0; i < 3000; i++)
                            {
                                IDatabaseUsage d = s.ForServer("SRV" + (i % 2)).ForDatabase("Db" + (i % 3));
                                d.ObjectLevel("dbo", "T" + (i % 60));
                                d.ColumnLevel("dbo", "T" + (i % 60), "C1");
                                for (int k = 0; k < d.ObjectCount && k < 5; k++) d.GetObject(k, out _, out _, out _);
                                if (i % 500 == 0) s.Flush();
                            }
                        }
                        catch (Exception ex) { lock (errors) errors.Add(ex); }
                    }));
                }

                Assert.True(Task.WaitAll(tasks.ToArray(), TimeSpan.FromSeconds(60)));
                Assert.Empty(errors);
                s.Flush();
                // Per server and database: 20 tables (i % 60 fixes i % 3), each with one object entry and one column entry.
                for (int srv = 0; srv < 2; srv++)
                {
                    for (int db = 0; db < 3; db++) Assert.Equal(40, s.EntryCount("SRV" + srv, "Db" + db));
                }

                // No pick is lost: 3 threads per server, 1500 picks each (the clock is fixed, so nothing decays).
                double total = 0;
                for (int i = 0; i < 60; i++)
                    for (int db = 0; db < 3; db++)
                        total += s.DecayedScore("SRV0", "Db" + db, UsageGroup.Object, "dbo", "T" + i, null);
                Assert.Equal(3 * 1500.0, total, 3);
            }
        }

        // ------------------------------------------------------------------ options and controller

        [Fact]
        public void UsageRanking_option_defaults_to_true_and_maps_to_the_engine_options()
        {
            Assert.True(new IntelisOptions().UsageRanking);
            Assert.True(IntelisOptions.Default.Validate().UsageRanking);
            Assert.False(new IntelisOptions(usageRanking: false).Validate().UsageRanking);
            Assert.False(new IntelisOptions(usageRanking: false).WithEnabled(true).UsageRanking);
            using (var s = Store())
            {
                IUsageScores scores = s.ForServer("SRV1");
                Assert.Same(scores, new IntelisOptions().ToCompletionOptions(null, null, null, scores).Usage);
                Assert.Null(new IntelisOptions(usageRanking: false).ToCompletionOptions(null, null, null, scores).Usage);
                Assert.Null(new IntelisOptions().ToCompletionOptions().Usage);
            }
        }

        private static InMemorySchemaCatalog Shop()
        {
            var c = new InMemorySchemaCatalog("Shop");
            foreach (string t in new[] { "Alpha", "Beta", "Gamma", "SubTable", "MySubTable" }) c.AddObject("dbo", t, ObjectKinds.Table);
            int orders = c.AddObject("dbo", "Orders", ObjectKinds.Table);
            foreach (string col in new[] { "OrderId", "Amount", "Note" }) c.AddColumn(orders, col, "int");
            return c;
        }

        private static string[] Tables(PresentedList l) =>
            l.Items.Where(i => i.Kind == CompletionItemKind.Table).Select(i => i.DisplayText).ToArray();

        [Fact]
        public void Controller_records_commits_and_ranks_used_rows_first_then_keeps_match_quality_on_refilter()
        {
            var cat = Shop();
            using (var store = Store())
            using (var c = new CompletionController { Usage = store })
            {
                string sql = "SELECT * FROM ";
                PresentedList plain = c.Compute(new StringTextSource(sql), null, sql.Length, cat, "SRV1");
                string[] baseOrder = Tables(plain);
                Assert.Equal("Beta", baseOrder[0]); // shortest name first today
                PresentedItem gamma = plain.Items.First(i => i.DisplayText == "Gamma");
                PresentedItem mySub = plain.Items.First(i => i.DisplayText == "MySubTable");
                Assert.True(gamma.TryGetUsage(out UsageRef u));
                Assert.Equal("Shop", u.Database);

                c.RecordUsage("SRV1", gamma);
                for (int i = 0; i < 6; i++) c.RecordUsage("SRV1", mySub);
                Assert.Equal(2, store.Snapshot("SRV1", "Shop").ObjectCount);

                PresentedList used = c.Compute(new StringTextSource(sql), null, sql.Length, cat, "SRV1");
                Assert.Equal(new[] { "MySubTable", "Gamma" }, Tables(used).Take(2).ToArray());
                // Typing "Sub" afterwards (refilter of the same pool): the prefix match stays first.
                PresentedList typed = c.Refilter(used, "Sub");
                Assert.Equal(new[] { "SubTable", "MySubTable" }, Tables(typed).ToArray());
                // And back to nothing typed: used rows lead again.
                Assert.Equal("MySubTable", Tables(c.Refilter(typed, ""))[0]);
                // A fresh compute with the typed filter agrees with the refilter.
                string sub = "SELECT * FROM Sub";
                Assert.Equal(Tables(typed), Tables(c.Compute(new StringTextSource(sub), null, sub.Length, cat, "SRV1")));
            }
        }

        [Fact]
        public void Controller_records_columns_and_leaves_off_and_unkeyed_requests_alone()
        {
            var cat = Shop();
            using (var store = Store())
            using (var c = new CompletionController { Usage = store })
            {
                string sql = "SELECT o. FROM dbo.Orders o";
                int caret = "SELECT o.".Length;
                PresentedList l = c.Compute(new StringTextSource(sql), null, caret, cat, "SRV1");
                PresentedItem note = l.Items.First(i => i.DisplayText == "Note");
                Assert.True(note.TryGetUsage(out UsageRef u));
                Assert.Equal(UsageGroup.Column, u.Group);
                c.RecordUsage("SRV1", note);
                Assert.Equal("Note", c.Compute(new StringTextSource(sql), null, caret, cat, "SRV1").Items[0].DisplayText);

                // No server key: plain order, no identity, nothing recorded.
                PresentedList nokey = c.Compute(new StringTextSource(sql), null, caret, cat);
                Assert.Equal(l.Items.Select(i => i.DisplayText), nokey.Items.Select(i => i.DisplayText));
                Assert.False(nokey.Items[0].TryGetUsage(out _));
                c.RecordUsage(null, note);
                c.RecordUsage("SRV1", null);
                c.RecordUsage("SRV1", nokey.Items[0]);

                // Option off: no bonus, nothing recorded.
                c.Options = new IntelisOptions(usageRanking: false);
                PresentedList off = c.Compute(new StringTextSource(sql), null, caret, cat, "SRV1");
                Assert.Equal(l.Items.Select(i => i.DisplayText), off.Items.Select(i => i.DisplayText));
                Assert.False(off.Items[0].TryGetUsage(out _));
                double before = store.DecayedScore("SRV1", "Shop", UsageGroup.Column, "dbo", "Orders", "Note");
                c.RecordUsage("SRV1", note);
                Assert.Equal(before, store.DecayedScore("SRV1", "Shop", UsageGroup.Column, "dbo", "Orders", "Note"));
            }
        }
    }
}
