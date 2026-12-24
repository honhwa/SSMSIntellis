using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Host.Usage
{
    /// <summary>
    /// "Most picked first": counts the catalog objects and columns the user commits from the list, per server and database.
    /// A pick adds 1 to the score after decaying it by half every 14 days. Thread-safe; the completion path reads immutable
    /// snapshots (<see cref="ForServer"/>) and never waits on a disk write. Only object names are stored, never query text.
    /// </summary>
    public sealed class UsageStore : IDisposable
    {
        /// <summary>Most entries kept per database; the lowest decayed scores are pruned beyond it.</summary>
        public const int MaxEntriesPerDatabase = 2000;

        /// <summary>Half-life of a pick, in days.</summary>
        public const double HalfLifeDays = 14.0;

        /// <summary>Default delay between the last pick and the write to disk.</summary>
        public const int DefaultDebounceMs = 5000;

        private const int FormatMagic = 0x31555349; // "ISU1"
        private const int FormatVersion = 1;
        private const int MaxNameLength = 256;
        private const double ForgetBelow = 0.01;      // about 93 days after the last pick
        private const double SnapshotMaxAgeMinutes = 10;
        private const string FileExtension = ".usage";

        private readonly object _gate = new object();
        private readonly string _folder;
        private readonly Func<DateTime> _utcNow;
        private readonly Action<string>? _log;
        private readonly int _debounceMs;
        private readonly int _maxEntries;
        private readonly ConcurrentDictionary<string, ServerUsage> _servers = new ConcurrentDictionary<string, ServerUsage>(StringComparer.Ordinal);
        private readonly List<DbState> _states = new List<DbState>();
        private Timer? _timer;
        private bool _disposed;

        /// <summary>Creates a store.</summary>
        /// <param name="folder">Folder of the usage files; null selects <see cref="DefaultFolder"/>, empty disables persistence. Created only when there is something to save.</param>
        /// <param name="utcNow">Clock (tests); null selects <see cref="DateTime.UtcNow"/>.</param>
        /// <param name="log">Receives INFO lines that carry counts only, never names; may be null.</param>
        /// <param name="debounceMs">Delay between the last pick and the disk write; 0 or less writes at once.</param>
        /// <param name="maxEntriesPerDatabase">Entry limit per database (default <see cref="MaxEntriesPerDatabase"/>).</param>
        public UsageStore(string? folder = null, Func<DateTime>? utcNow = null, Action<string>? log = null, int debounceMs = DefaultDebounceMs,
            int maxEntriesPerDatabase = MaxEntriesPerDatabase)
        {
            _folder = folder ?? DefaultFolder;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = log;
            _debounceMs = debounceMs;
            _maxEntries = maxEntriesPerDatabase < 1 ? 1 : maxEntriesPerDatabase;
        }

        /// <summary><c>%LOCALAPPDATA%\SsmsIntelis\usage</c>; empty when the folder is unknown. Only builds the path.</summary>
        public static string DefaultFolder { get; } = BuildDefaultFolder();

        /// <summary>The folder this store writes to (empty = no persistence).</summary>
        public string Folder => _folder;

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Counts one commit. No-op for an empty server, database or name, or after <see cref="Dispose"/>. The write to disk is debounced.
        /// </summary>
        /// <param name="serverKey">Server name as the connection reports it (compared ignoring case).</param>
        /// <param name="database">Database the item lives in (<see cref="UsageRef.Database"/>).</param>
        /// <param name="usage">What was picked (<see cref="CompletionItem.TryGetUsage"/>).</param>
        public void Record(string serverKey, string database, UsageRef usage)
        {
            if (string.IsNullOrWhiteSpace(serverKey) || string.IsNullOrEmpty(database)) return;
            if (string.IsNullOrEmpty(usage.Schema) || string.IsNullOrEmpty(usage.Name)) return;
            bool column = usage.Group == UsageGroup.Column;
            if (usage.Group != UsageGroup.Object && !column) return;
            if (column && string.IsNullOrEmpty(usage.Column)) return;
            if (usage.Schema.Length > MaxNameLength || usage.Name.Length > MaxNameLength || (usage.Column?.Length ?? 0) > MaxNameLength) return;

            bool flushNow = false;
            lock (_gate)
            {
                if (_disposed) return;
                DbState st = GetState(serverKey, database);
                EnsureLoaded(st);
                long now = _utcNow().Ticks;
                var key = new UsageKey(usage.Schema, usage.Name, column ? usage.Column : null);
                if (st.Entries.TryGetValue(key, out Entry? e))
                {
                    e.Score = e.Score * Decay(now - e.LastTicks) + 1.0;
                    e.LastTicks = now;
                }
                else
                {
                    e = new Entry { Group = usage.Group, Schema = usage.Schema, Name = usage.Name, Column = column ? usage.Column : null, Score = 1.0, LastTicks = now };
                    st.Entries[key] = e;
                    if (st.Entries.Count > _maxEntries) Prune(st, now, key);
                }

                st.Dirty = true;
                st.Snapshot = null;
                if (_debounceMs <= 0) flushNow = true;
                else ScheduleFlush();
            }

            if (flushNow) Flush();
        }

        /// <summary>The usage of one server for the completion request (<see cref="CompletionOptions.Usage"/>). Cached per server; never null.</summary>
        /// <param name="serverKey">Server name as the connection reports it.</param>
        public IUsageScores ForServer(string serverKey) => GetServer(serverKey);

        /// <summary>The current immutable snapshot of one database (never null). Loads the file on first use.</summary>
        public IDatabaseUsage Snapshot(string serverKey, string database) => GetServer(serverKey).ForDatabase(database);

        /// <summary>Writes every changed database to disk now.</summary>
        public void Flush()
        {
            lock (_gate)
            {
                for (int i = 0; i < _states.Count; i++)
                {
                    if (_states[i].Dirty) Save(_states[i]);
                }
            }
        }

        /// <summary>Removes everything: memory and files. The next pick starts from zero.</summary>
        public void Clear()
        {
            lock (_gate)
            {
                try { _timer?.Change(Timeout.Infinite, Timeout.Infinite); } catch (ObjectDisposedException) { }
                for (int i = 0; i < _states.Count; i++)
                {
                    DbState st = _states[i];
                    st.Entries.Clear();
                    st.Loaded = true;
                    st.Dirty = false;
                    st.Snapshot = DbSnapshot.Empty;
                }

                try
                {
                    if (_folder.Length > 0 && Directory.Exists(_folder))
                    {
                        foreach (string f in Directory.GetFiles(_folder))
                        {
                            string ext = Path.GetExtension(f);
                            if (string.Equals(ext, FileExtension, StringComparison.OrdinalIgnoreCase) || string.Equals(ext, ".tmp", StringComparison.OrdinalIgnoreCase)) File.Delete(f);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("Usage: clearing the usage files failed (" + ex.GetType().Name + ")");
                }
            }
        }

        /// <summary>Writes pending changes and stops the debounce timer. Picks after this are ignored.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                for (int i = 0; i < _states.Count; i++)
                {
                    if (_states[i].Dirty) Save(_states[i]);
                }

                _disposed = true;
                _timer?.Dispose();
                _timer = null;
            }
        }

        // ------------------------------------------------------------------ test hooks

        /// <summary>Decayed score of one entry now (0 when unknown). For tests.</summary>
        internal double DecayedScore(string serverKey, string database, UsageGroup group, string schema, string name, string? column)
        {
            lock (_gate)
            {
                DbState st = GetState(serverKey, database);
                EnsureLoaded(st);
                if (!st.Entries.TryGetValue(new UsageKey(schema, name, group == UsageGroup.Column ? column : null), out Entry? e)) return 0.0;
                return e.Score * Decay(_utcNow().Ticks - e.LastTicks);
            }
        }

        /// <summary>Number of entries of one database. For tests.</summary>
        internal int EntryCount(string serverKey, string database)
        {
            lock (_gate)
            {
                DbState st = GetState(serverKey, database);
                EnsureLoaded(st);
                return st.Entries.Count;
            }
        }

        /// <summary>File name of one database (no names in it). For tests.</summary>
        internal static string FileNameFor(string serverKey, string database)
        {
            string text = Normalize(serverKey) + "|" + Normalize(database);
            byte[] hash;
            using (SHA256 sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var sb = new StringBuilder(32 + FileExtension.Length);
            for (int i = 0; i < 16; i++) sb.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return sb.Append(FileExtension).ToString();
        }

        // ------------------------------------------------------------------ state

        private sealed class Entry
        {
            public UsageGroup Group;
            public string Schema = string.Empty;
            public string Name = string.Empty;
            public string? Column;
            public double Score;
            public long LastTicks;
        }

        private sealed class DbState
        {
            public string FileName = string.Empty;
            public readonly Dictionary<UsageKey, Entry> Entries = new Dictionary<UsageKey, Entry>(KeyComparer.Instance);
            public bool Loaded;
            public bool Dirty;
            public volatile DbSnapshot? Snapshot;
        }

        // The per-server view handed to the engine. Lookups by database name allocate nothing once the database was seen.
        private sealed class ServerUsage : IUsageScores
        {
            private readonly UsageStore _store;
            private readonly string _server;
            private readonly ConcurrentDictionary<string, DbState> _dbs = new ConcurrentDictionary<string, DbState>(StringComparer.OrdinalIgnoreCase);

            public ServerUsage(UsageStore store, string server)
            {
                _store = store;
                _server = server;
            }

            public IDatabaseUsage ForDatabase(string databaseName)
            {
                if (databaseName == null) return DbSnapshot.Empty;
                if (!_dbs.TryGetValue(databaseName, out DbState? st))
                {
                    lock (_store._gate)
                    {
                        st = _store.GetState(_server, databaseName);
                        _dbs[databaseName] = st;
                    }
                }

                DbSnapshot? snap = st.Snapshot;
                if (snap != null && (ReferenceEquals(snap, DbSnapshot.Empty) || _store._utcNow() < snap.BuiltUtc.AddMinutes(SnapshotMaxAgeMinutes))) return snap;
                lock (_store._gate)
                {
                    _store.EnsureLoaded(st);
                    return _store.Rebuild(st);
                }
            }
        }

        private ServerUsage GetServer(string serverKey)
        {
            string key = Normalize(serverKey);
            if (_servers.TryGetValue(key, out ServerUsage? s)) return s;
            return _servers.GetOrAdd(key, k => new ServerUsage(this, k));
        }

        private readonly Dictionary<string, DbState> _byFullKey = new Dictionary<string, DbState>(StringComparer.Ordinal);

        // Caller holds _gate.
        private DbState GetState(string serverKey, string database)
        {
            string full = Normalize(serverKey) + "|" + Normalize(database);
            if (_byFullKey.TryGetValue(full, out DbState? st)) return st;
            st = new DbState { FileName = FileNameFor(serverKey, database) };
            _byFullKey[full] = st;
            _states.Add(st);
            return st;
        }

        private static string Normalize(string? s) => (s ?? string.Empty).Trim().ToLowerInvariant();

        private static double Decay(long elapsedTicks)
        {
            if (elapsedTicks <= 0) return 1.0;
            double days = (double)elapsedTicks / TimeSpan.TicksPerDay;
            return Math.Pow(0.5, days / HalfLifeDays);
        }

        // Caller holds _gate. Removes the lowest decayed scores (about a tenth of the limit) but never the entry just picked.
        private void Prune(DbState st, long now, UsageKey keep)
        {
            int target = _maxEntries - Math.Max(1, _maxEntries / 10);
            if (target < 1) target = 1;
            var list = new List<KeyValuePair<UsageKey, double>>(st.Entries.Count);
            foreach (KeyValuePair<UsageKey, Entry> kv in st.Entries)
            {
                if (KeyComparer.Instance.Equals(kv.Key, keep)) continue;
                list.Add(new KeyValuePair<UsageKey, double>(kv.Key, kv.Value.Score * Decay(now - kv.Value.LastTicks)));
            }

            list.Sort((a, b) => a.Value.CompareTo(b.Value));
            int remove = st.Entries.Count - target;
            for (int i = 0; i < remove && i < list.Count; i++) st.Entries.Remove(list[i].Key);
        }

        // Caller holds _gate.
        private DbSnapshot Rebuild(DbState st)
        {
            DbSnapshot? cur = st.Snapshot;
            DateTime now = _utcNow();
            if (cur != null && now < cur.BuiltUtc.AddMinutes(SnapshotMaxAgeMinutes)) return cur;
            DbSnapshot snap = st.Entries.Count == 0 ? DbSnapshot.Empty : DbSnapshot.Build(st.Entries.Values, now);
            st.Snapshot = snap;
            return snap;
        }

        // ------------------------------------------------------------------ persistence (caller holds _gate)

        private void ScheduleFlush()
        {
            if (_timer == null) _timer = new Timer(OnTimer, null, Timeout.Infinite, Timeout.Infinite);
            _timer.Change(_debounceMs, Timeout.Infinite);
        }

        private void OnTimer(object? state)
        {
            try { Flush(); }
            catch (Exception ex) { Log("Usage: background save failed (" + ex.GetType().Name + ")"); }
        }

        private void EnsureLoaded(DbState st)
        {
            if (st.Loaded) return;
            st.Loaded = true;
            if (_folder.Length == 0) return;
            string path = Path.Combine(_folder, st.FileName);
            try
            {
                if (!File.Exists(path)) return;
                byte[] data = File.ReadAllBytes(path);
                if (!TryParse(data, st.Entries))
                {
                    st.Entries.Clear();
                    Log("Usage: ignored an unreadable usage file (" + data.Length + " bytes)");
                    return;
                }

                Log("Usage: loaded " + st.Entries.Count + " entries");
            }
            catch (Exception ex)
            {
                st.Entries.Clear();
                Log("Usage: ignored an unreadable usage file (" + ex.GetType().Name + ")");
            }
        }

        private static bool TryParse(byte[] data, Dictionary<UsageKey, Entry> into)
        {
            try
            {
                using (var ms = new MemoryStream(data, false))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    if (r.ReadInt32() != FormatMagic || r.ReadInt32() != FormatVersion) return false;
                    int count = r.ReadInt32();
                    if (count < 0 || count > 100000) return false;
                    for (int i = 0; i < count; i++)
                    {
                        byte g = r.ReadByte();
                        string schema = r.ReadString();
                        string name = r.ReadString();
                        string column = r.ReadString();
                        double score = r.ReadDouble();
                        long ticks = r.ReadInt64();
                        if ((g != (byte)UsageGroup.Object && g != (byte)UsageGroup.Column) || schema.Length == 0 || name.Length == 0
                            || schema.Length > MaxNameLength || name.Length > MaxNameLength || column.Length > MaxNameLength
                            || (g == (byte)UsageGroup.Column && column.Length == 0)
                            || double.IsNaN(score) || double.IsInfinity(score) || score <= 0.0 || ticks < 0 || ticks > DateTime.MaxValue.Ticks) return false;
                        string? col = g == (byte)UsageGroup.Column ? column : null;
                        into[new UsageKey(schema, name, col)] = new Entry { Group = (UsageGroup)g, Schema = schema, Name = name, Column = col, Score = score, LastTicks = ticks };
                    }

                    return ms.Position == ms.Length;
                }
            }
            catch (Exception ex) when (ex is EndOfStreamException || ex is IOException || ex is ArgumentException || ex is FormatException)
            {
                return false;
            }
        }

        private void Save(DbState st)
        {
            if (_folder.Length == 0)
            {
                st.Dirty = false;
                return;
            }

            string path = Path.Combine(_folder, st.FileName);
            string tmp = path + ".tmp";
            try
            {
                long now = _utcNow().Ticks;
                var keep = new List<Entry>(st.Entries.Count);
                foreach (Entry e in st.Entries.Values)
                {
                    if (e.Score * Decay(now - e.LastTicks) >= ForgetBelow) keep.Add(e);
                }

                if (keep.Count == 0)
                {
                    if (File.Exists(path)) File.Delete(path);
                    st.Dirty = false;
                    return;
                }

                Directory.CreateDirectory(_folder);
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var w = new BinaryWriter(fs, Encoding.UTF8))
                {
                    w.Write(FormatMagic);
                    w.Write(FormatVersion);
                    w.Write(keep.Count);
                    for (int i = 0; i < keep.Count; i++)
                    {
                        Entry e = keep[i];
                        w.Write((byte)e.Group);
                        w.Write(e.Schema);
                        w.Write(e.Name);
                        w.Write(e.Column ?? string.Empty);
                        w.Write(e.Score);
                        w.Write(e.LastTicks);
                    }
                }

                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                st.Dirty = false;
                Log("Usage: saved " + keep.Count + " entries");
            }
            catch (Exception ex)
            {
                // Stays dirty: the next flush tries again.
                Log("Usage: save failed (" + ex.GetType().Name + ")");
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            }
        }

        private void Log(string message)
        {
            try { _log?.Invoke(message); } catch (Exception) { }
        }

        private static string BuildDefaultFolder()
        {
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(local) ? string.Empty : Path.Combine(local, "SsmsIntelis", "usage");
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // ------------------------------------------------------------------ snapshot

        private readonly struct UsageKey
        {
            public readonly string A;
            public readonly string B;
            public readonly string? C;

            public UsageKey(string a, string b, string? c)
            {
                A = a;
                B = b;
                C = c;
            }
        }

        private sealed class KeyComparer : IEqualityComparer<UsageKey>
        {
            public static readonly KeyComparer Instance = new KeyComparer();

            public bool Equals(UsageKey x, UsageKey y) =>
                string.Equals(x.A, y.A, StringComparison.OrdinalIgnoreCase) && string.Equals(x.B, y.B, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.C, y.C, StringComparison.OrdinalIgnoreCase);

            public int GetHashCode(UsageKey k)
            {
                int h = StringComparer.OrdinalIgnoreCase.GetHashCode(k.A);
                h = h * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(k.B);
                if (k.C != null) h = h * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(k.C);
                return h;
            }
        }

        /// <summary>Immutable levels of one database; lookups do not allocate.</summary>
        private sealed class DbSnapshot : IDatabaseUsage
        {
            public static readonly DbSnapshot Empty = new DbSnapshot(new Dictionary<UsageKey, int>(KeyComparer.Instance), new string[0], new string[0], new int[0], DateTime.MinValue.AddYears(1));

            private readonly Dictionary<UsageKey, int> _levels;
            private readonly string[] _schemas;
            private readonly string[] _names;
            private readonly int[] _objectLevels;

            private DbSnapshot(Dictionary<UsageKey, int> levels, string[] schemas, string[] names, int[] objectLevels, DateTime builtUtc)
            {
                _levels = levels;
                _schemas = schemas;
                _names = names;
                _objectLevels = objectLevels;
                BuiltUtc = builtUtc;
            }

            public DateTime BuiltUtc { get; }

            public int Count => _levels.Count;

            public int ObjectCount => _names.Length;

            public int ObjectLevel(string schema, string name) => _levels.TryGetValue(new UsageKey(schema, name, null), out int l) ? l : 0;

            public int ColumnLevel(string schema, string table, string column) => _levels.TryGetValue(new UsageKey(schema, table, column), out int l) ? l : 0;

            public void GetObject(int index, out string schema, out string name, out int level)
            {
                schema = _schemas[index];
                name = _names[index];
                level = _objectLevels[index];
            }

            public static DbSnapshot Build(IEnumerable<Entry> entries, DateTime now)
            {
                var levels = new Dictionary<UsageKey, int>(KeyComparer.Instance);
                var schemas = new List<string>();
                var names = new List<string>();
                var objectLevels = new List<int>();
                long nowTicks = now.Ticks;
                foreach (Entry e in entries)
                {
                    double score = e.Score * Decay(nowTicks - e.LastTicks);
                    if (score < ForgetBelow) continue;
                    int level = UsageBoost.LevelOf(score);
                    if (level <= 0) continue;
                    if (e.Group == UsageGroup.Object)
                    {
                        levels[new UsageKey(e.Schema, e.Name, null)] = level;
                        schemas.Add(e.Schema);
                        names.Add(e.Name);
                        objectLevels.Add(level);
                    }
                    else
                    {
                        levels[new UsageKey(e.Schema, e.Name, e.Column)] = level;
                    }
                }

                return new DbSnapshot(levels, schemas.ToArray(), names.ToArray(), objectLevels.ToArray(), now);
            }
        }
    }
}
