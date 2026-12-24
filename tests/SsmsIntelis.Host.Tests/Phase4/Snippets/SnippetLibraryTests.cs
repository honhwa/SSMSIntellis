using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Host.Completion;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Snippets;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Snippets
{
    internal sealed class FakeFs : ISnippetFileSystem
    {
        public readonly ConcurrentDictionary<string, string> Files = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly ConcurrentBag<int> Threads = new ConcurrentBag<int>();
        public readonly HashSet<string> Unreadable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int ListCalls;

        public bool DirectoryExists(string folder) { Threads.Add(Environment.CurrentManagedThreadId); return Dirs.Contains(folder); }

        public IReadOnlyList<string> GetJsonFiles(string folder)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            Interlocked.Increment(ref ListCalls);
            string prefix = folder.TrimEnd('\\') + "\\";
            return Files.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                                         && k.IndexOf('\\', prefix.Length) < 0 && k.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public string ReadAllText(string path)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            if (Unreadable.Contains(path)) throw new IOException("locked");
            return Files[path];
        }
    }

    internal sealed class FakeWatcher : IFolderWatcher
    {
        public event Action Changed;
        public IReadOnlyList<string> Watched = new string[0];
        public int WatchCalls;
        public bool Disposed;
        public void Watch(IReadOnlyList<string> folders) { Watched = folders; Interlocked.Increment(ref WatchCalls); }
        public void Raise() => Changed?.Invoke();
        public void Dispose() => Disposed = true;
        public bool HasHandlers => Changed != null;
    }

    public class SnippetLibraryTests
    {
        private const string Team = @"C:\team";
        private const string User = @"C:\user";

        private static string One(string name, string body) =>
            "[{\"name\":\"" + name + "\",\"description\":\"d\",\"body\":\"" + body + "\"}]";

        private static IntelisOptions Opts(bool enabled = true, string team = Team, string user = User) =>
            new IntelisOptions(snippetsEnabled: enabled, teamSnippetFolder: team, userSnippetFolder: user);

        private static SnippetLibrary Make(FakeFs fs, FakeWatcher w, List<string> errors, int debounce = 20)
        {
            return new SnippetLibrary(fs, w, m => { lock (errors) errors.Add(m); }, debounce);
        }

        private static void WaitFor(Func<bool> cond)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(10);
            while (!cond() && DateTime.UtcNow < end) Thread.Sleep(5);
            Assert.True(cond(), "condition not reached");
        }

        private static SnippetCatalog Load(SnippetLibrary lib, IntelisOptions o)
        {
            var done = new ManualResetEventSlim();
            lib.Reloaded += _ => done.Set();
            lib.Configure(o);
            Assert.True(done.Wait(10000));
            return lib.Current;
        }

        [Fact]
        public void Current_is_empty_before_configure()
        {
            using (var lib = Make(new FakeFs(), new FakeWatcher(), new List<string>()))
                Assert.Same(SnippetCatalog.Empty, lib.Current);
        }

        [Fact]
        public void Defaults_load_when_no_folder_exists()
        {
            var fs = new FakeFs();
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("ssf", out Snippet s));
                Assert.Contains("SELECT * FROM", s.Body);
                Assert.Equal(SnippetCatalog.Default.Items.Count, c.Items.Count);
            }
        }

        [Fact]
        public void User_file_overrides_default_ssf()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\mine.json"] = One("ssf", "SELECT 1");
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("ssf", out Snippet s));
                Assert.Equal("SELECT 1", s.Body);
            }
        }

        [Fact]
        public void User_beats_team_beats_default()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User); fs.Dirs.Add(Team);
            fs.Files[Team + @"\t.json"] = One("ssf", "TEAM") ;
            fs.Files[Team + @"\only.json"] = One("tonly", "T");
            fs.Files[User + @"\u.json"] = One("ssf", "USER");
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("ssf", out Snippet s));
                Assert.Equal("USER", s.Body);
                Assert.True(c.TryGet("tonly", out _));
            }
        }

        [Fact]
        public void Team_overrides_default_when_user_has_no_entry()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(Team);
            fs.Files[Team + @"\t.json"] = One("ssf", "TEAM");
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("ssf", out Snippet s));
                Assert.Equal("TEAM", s.Body);
            }
        }

        [Fact]
        public void Broken_json_in_team_folder_keeps_defaults_and_user()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User); fs.Dirs.Add(Team);
            fs.Files[Team + @"\bad.json"] = "{ not json";
            fs.Files[User + @"\ok.json"] = One("uonly", "U");
            var errors = new List<string>();
            using (var lib = Make(fs, new FakeWatcher(), errors))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("ssf", out _));
                Assert.True(c.TryGet("uonly", out _));
                Assert.NotEmpty(errors);
                Assert.Contains(errors, e => e.Contains("bad.json"));
            }
        }

        [Fact]
        public void Unreadable_file_goes_to_sink_and_other_files_still_load()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\a.json"] = One("aaa", "A");
            fs.Files[User + @"\b.json"] = One("bbb", "B");
            fs.Unreadable.Add(User + @"\a.json");
            var errors = new List<string>();
            using (var lib = Make(fs, new FakeWatcher(), errors))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.False(c.TryGet("aaa", out _));
                Assert.True(c.TryGet("bbb", out _));
                Assert.Contains(errors, e => e.Contains("a.json") && e.Contains("locked"));
            }
        }

        [Fact]
        public void Only_json_files_of_the_folder_itself_are_read()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\a.json"] = One("aaa", "A");
            fs.Files[User + @"\a.txt"] = One("txt", "X");
            fs.Files[User + @"\sub\b.json"] = One("sub", "S");
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts());
                Assert.True(c.TryGet("aaa", out _));
                Assert.False(c.TryGet("txt", out _));
                Assert.False(c.TryGet("sub", out _));
            }
        }

        [Fact]
        public void Disabled_reads_no_folder_and_watches_nothing()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\a.json"] = One("aaa", "A");
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>()))
            {
                SnippetCatalog c = Load(lib, Opts(enabled: false));
                Assert.Equal(0, fs.ListCalls);
                Assert.False(c.TryGet("aaa", out _));
                Assert.Empty(w.Watched);
            }
        }

        [Fact]
        public void Watcher_gets_the_folders()
        {
            var fs = new FakeFs();
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>()))
            {
                Load(lib, Opts());
                Assert.Equal(new[] { Team, User }, w.Watched.ToArray());
            }
        }

        [Fact]
        public void Empty_team_folder_is_not_watched_or_read()
        {
            var fs = new FakeFs();
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>()))
            {
                Load(lib, Opts(team: ""));
                Assert.Equal(new[] { User }, w.Watched.ToArray());
            }
        }

        [Fact]
        public void Five_rapid_watcher_events_cause_one_reload()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>(), debounce: 150))
            {
                Load(lib, Opts());
                int before = fs.ListCalls;
                int reloads = 0;
                lib.Reloaded += _ => Interlocked.Increment(ref reloads);
                fs.Files[User + @"\n.json"] = One("newone", "N");
                for (int i = 0; i < 5; i++) { w.Raise(); Thread.Sleep(10); }
                WaitFor(() => reloads >= 1);
                Thread.Sleep(400);
                Assert.Equal(1, reloads);
                Assert.Equal(before + 1, fs.ListCalls);
                Assert.True(lib.Current.TryGet("newone", out _));
            }
        }

        [Fact]
        public void Deleted_file_disappears_after_reload()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\a.json"] = One("aaa", "A");
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>(), debounce: 10))
            {
                Assert.True(Load(lib, Opts()).TryGet("aaa", out _));
                var done = new ManualResetEventSlim();
                lib.Reloaded += _ => done.Set();
                fs.Files.TryRemove(User + @"\a.json", out _);
                w.Raise();
                Assert.True(done.Wait(10000));
                Assert.False(lib.Current.TryGet("aaa", out _));
                Assert.True(lib.Current.TryGet("ssf", out _));
            }
        }

        [Fact]
        public void Configure_with_same_folders_does_not_reload()
        {
            var fs = new FakeFs();
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                Load(lib, Opts());
                int reloads = 0;
                lib.Reloaded += _ => Interlocked.Increment(ref reloads);
                lib.Configure(Opts());
                Thread.Sleep(150);
                Assert.Equal(0, reloads);
            }
        }

        [Fact]
        public void Configure_with_new_folder_reloads()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(@"C:\other");
            fs.Files[@"C:\other\o.json"] = One("oth", "O");
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                Load(lib, Opts());
                Assert.False(lib.Current.TryGet("oth", out _));
                var done = new ManualResetEventSlim();
                lib.Reloaded += _ => done.Set();
                lib.Configure(Opts(user: @"C:\other"));
                Assert.True(done.Wait(10000));
                Assert.True(lib.Current.TryGet("oth", out _));
            }
        }

        [Fact]
        public void No_file_io_on_the_calling_thread()
        {
            var fs = new FakeFs();
            fs.Dirs.Add(User);
            fs.Files[User + @"\a.json"] = One("aaa", "A");
            var w = new FakeWatcher();
            using (var lib = Make(fs, w, new List<string>(), debounce: 10))
            {
                int me = Environment.CurrentManagedThreadId;
                Load(lib, Opts());
                var done = new ManualResetEventSlim();
                lib.Reloaded += _ => done.Set();
                w.Raise();
                lib.Reload();
                lib.Configure(Opts(user: @"C:\x"));
                Assert.True(done.Wait(10000));
                Thread.Sleep(100);
                Assert.DoesNotContain(me, fs.Threads);
                Assert.NotEmpty(fs.Threads);
            }
        }

        [Fact]
        public void Library_never_creates_folders()
        {
            string dir = Path.Combine(Path.GetTempPath(), "intelis-nofolder-" + Guid.NewGuid().ToString("N"));
            using (var lib = new SnippetLibrary(new PhysicalSnippetFileSystem(), null, null, 10))
            {
                Load(lib, new IntelisOptions(userSnippetFolder: dir, teamSnippetFolder: ""));
                Assert.False(Directory.Exists(dir));
                Assert.True(lib.Current.TryGet("ssf", out _));
            }
        }

        [Fact]
        public void Physical_file_system_reads_json_non_recursively()
        {
            string dir = Path.Combine(Path.GetTempPath(), "intelis-snip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            try
            {
                File.WriteAllText(Path.Combine(dir, "a.json"), One("zzz", "Z"));
                File.WriteAllText(Path.Combine(dir, "b.txt"), "x");
                File.WriteAllText(Path.Combine(dir, "sub", "c.json"), One("deep", "D"));
                using (var lib = new SnippetLibrary(new PhysicalSnippetFileSystem(), null, null, 10))
                {
                    SnippetCatalog c = Load(lib, new IntelisOptions(userSnippetFolder: dir, teamSnippetFolder: ""));
                    Assert.True(c.TryGet("zzz", out _));
                    Assert.False(c.TryGet("deep", out _));
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Dispose_detaches_watcher_and_stops_reloads()
        {
            var fs = new FakeFs();
            var w = new FakeWatcher();
            var lib = Make(fs, w, new List<string>(), debounce: 10);
            Load(lib, Opts());
            lib.Dispose();
            Assert.True(w.Disposed);
            Assert.False(w.HasHandlers);
            int calls = fs.ListCalls;
            lib.Reload();
            lib.Configure(Opts(user: @"C:\x"));
            w.Raise();
            Thread.Sleep(100);
            Assert.Equal(calls, fs.ListCalls);
        }

        [Fact]
        public void Variables_provider_values()
        {
            var v = SnippetVariables.Create("MyDb", () => new DateTime(2026, 12, 23, 14, 5, 9), "bob", "PC1");
            Assert.Equal("2026-12-23", v("DATE"));
            Assert.Equal("14:05:09", v("TIME"));
            Assert.Equal("bob", v("USER"));
            Assert.Equal("PC1", v("MACHINE"));
            Assert.Equal("MyDb", v("DBNAME"));
            Assert.Equal("", v("OTHER"));
            Assert.Equal("", SnippetVariables.Create(null)("DBNAME"));
        }

        [Fact]
        public void Controller_passes_snippets_and_variables_to_the_engine()
        {
            var fs = new FakeFs();
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                Load(lib, Opts());
                using (var c = new CompletionController())
                {
                    c.Snippets = lib;
                    var text = new SsmsIntelis.Core.Text.StringTextSource("ssf");
                    PresentedListHolder.AssertHasSnippet(c.Compute(text, null, 3, null));
                }
            }
        }

        [Fact]
        public void Controller_without_library_offers_no_snippets()
        {
            using (var c = new CompletionController())
            {
                var text = new SsmsIntelis.Core.Text.StringTextSource("ssf");
                Assert.DoesNotContain(c.Compute(text, null, 3, null).Items, i => i.Kind == CompletionItemKind.Snippet);
            }
        }

        [Fact]
        public void Controller_with_snippets_disabled_offers_none()
        {
            var fs = new FakeFs();
            using (var lib = Make(fs, new FakeWatcher(), new List<string>()))
            {
                Load(lib, Opts());
                using (var c = new CompletionController(new IntelisOptions(snippetsEnabled: false)))
                {
                    c.Snippets = lib;
                    var text = new SsmsIntelis.Core.Text.StringTextSource("ssf");
                    Assert.DoesNotContain(c.Compute(text, null, 3, null).Items, i => i.Kind == CompletionItemKind.Snippet);
                }
            }
        }
    }

    internal static class PresentedListHolder
    {
        public static void AssertHasSnippet(SsmsIntelis.Host.Completion.PresentedList list)
        {
            var item = list.Items.FirstOrDefault(i => i.Kind == CompletionItemKind.Snippet && i.DisplayText == "ssf");
            Assert.NotNull(item);
            Assert.True(item.CommitTabOnly);
            Assert.NotNull(item.Plan);
            Assert.Equal("SELECT * FROM ", item.InsertText);
            Assert.Equal("Snippet", item.GlyphId);
        }
    }
}
