using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;

namespace SsmsIntelis.Host.Connections
{
    /// <summary>
    /// Maps editor frames to metadata connection keys. Thread-safe, never throws. OnFacts only queues; work runs on the executor.
    /// </summary>
    public sealed class ConnectionTracker : IDisposable
    {
        /// <summary>Editor events beat polls received within this window (F3).</summary>
        public static readonly TimeSpan EditorWindow = TimeSpan.FromMilliseconds(500);
        /// <summary>Minimum time between two self-heal activations of one window.</summary>
        public static readonly TimeSpan ReactivateInterval = TimeSpan.FromSeconds(5);

        private sealed class Frame
        {
            public volatile ConnectionKey? Key;
            public volatile ConnectionStatus Base = ConnectionStatus.NotConnected;
            public bool LastWasDisconnect;
            public DateTime LastEditorUtc = DateTime.MinValue;
            public long LastReactivateTicks;
            public volatile ConnectionKey? NoHealKey;
            public volatile FrameReferences? Refs;
            public volatile CrossDatabaseCatalog? Wrapper;
        }

        private readonly IMetadataGateway _gw;
        private readonly Func<DateTime> _now;
        private readonly Action<Action> _executor;
        private readonly Func<ConnectionFacts, ConnectionKey, Func<CancellationToken, Task<DbConnection>>> _factoryBuilder;
        private readonly ConcurrentDictionary<string, Frame> _frames = new ConcurrentDictionary<string, Frame>(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<ConnectionKey, string> _failed = new ConcurrentDictionary<ConnectionKey, string>();
        private readonly Queue<KeyValuePair<ConnectionFacts, DateTime>> _queue = new Queue<KeyValuePair<ConnectionFacts, DateTime>>();
        private bool _draining;
        private int _disposed;
        private readonly int _maxReferenced;
        private readonly Func<string, string, bool> _isAllowed;
        private readonly Action<string>? _log;
        private readonly ConcurrentDictionary<ConnectionKey, ReferencedEntry> _referenced = new ConcurrentDictionary<ConnectionKey, ReferencedEntry>();
        private readonly object _refLock = new object();
        private long _clock;

        /// <summary>Default cap of referenced databases per (server, principal).</summary>
        public const int DefaultMaxReferencedDatabases = 8;

        /// <summary>Raised off the UI thread when a referenced database snapshot became ready for a frame that asked for it (once per request): frame id, database name.</summary>
        public event Action<string, string>? ReferencedDatabaseReady;

        /// <summary>Creates a tracker. <paramref name="executor"/> defaults to the thread pool; <paramref name="now"/> to UTC now.</summary>
        public ConnectionTracker(IMetadataGateway gateway, Func<DateTime>? now = null, Action<Action>? executor = null,
            Func<ConnectionFacts, ConnectionKey, Func<CancellationToken, Task<DbConnection>>>? factoryBuilder = null,
            int maxReferencedDatabases = DefaultMaxReferencedDatabases, Func<string, string, bool>? isAllowed = null, Action<string>? log = null)
        {
            _maxReferenced = Math.Max(1, maxReferencedDatabases);
            _isAllowed = isAllowed ?? ((s, d) => true);
            _log = log;
            _gw = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _now = now ?? (() => DateTime.UtcNow);
            _executor = executor ?? (a => ThreadPool.QueueUserWorkItem(_ => a()));
            _factoryBuilder = factoryBuilder ?? DefaultFactory;
            _gw.SnapshotChanged += OnSnapshotChanged;
        }

        /// <summary>Queues a fact; returns immediately.</summary>
        public void OnFacts(ConnectionFacts facts)
        {
            try
            {
                if (facts == null || string.IsNullOrEmpty(facts.FrameId) || Volatile.Read(ref _disposed) != 0) return;
                DateTime stamp = _now();
                lock (_queue)
                {
                    _queue.Enqueue(new KeyValuePair<ConnectionFacts, DateTime>(facts, stamp));
                    if (_draining) return;
                    _draining = true;
                }
                _executor(Drain);
            }
            catch { }
        }

        private void Drain()
        {
            while (true)
            {
                ConnectionFacts f; DateTime t;
                lock (_queue)
                {
                    if (_queue.Count == 0) { _draining = false; return; }
                    var kv = _queue.Dequeue();
                    f = kv.Key; t = kv.Value;
                }
                try { Process(f, t); } catch { }
            }
        }

        /// <summary>Lock-free typing-path read.</summary>
        public ISchemaCatalog? CatalogFor(string frameId)
        {
            if (frameId == null || !_frames.TryGetValue(frameId, out var fr)) return null;
            var k = fr.Key;
            if (k == null) return null;
            ISchemaCatalog? inner = _gw.TryGetCatalog(k);
            if (inner == null) { Reactivate(fr, k, "typing"); return null; }
            FrameReferences? refs = fr.Refs;
            if (refs == null) return inner;
            CrossDatabaseCatalog? w = fr.Wrapper;
            if (w != null && ReferenceEquals(w.Inner, inner) && ReferenceEquals(w.References, refs)) return w;
            w = new CrossDatabaseCatalog(inner, refs, this);
            fr.Wrapper = w;
            return w;
        }

        /// <summary>The key currently used by a frame, or null.</summary>
        public ConnectionKey? KeyFor(string frameId) =>
            frameId != null && _frames.TryGetValue(frameId, out var fr) ? fr.Key : null;

        /// <summary>Status for the status bar.</summary>
        public ConnectionStatus StatusFor(string frameId)
        {
            try
            {
                if (frameId == null || !_frames.TryGetValue(frameId, out var fr)) return ConnectionStatus.NotConnected;
                var k = fr.Key;
                if (k == null) return fr.Base;
                var cat = _gw.TryGetCatalog(k);
                if (cat != null) return ConnectionStatus.Ready(cat.Objects.Count);
                if (_failed.TryGetValue(k, out var why)) return ConnectionStatus.Failed(why);
                Reactivate(fr, k, "status"); // the status bar polls the focused window: heals it even without typing
                return fr.Base;
            }
            catch { return ConnectionStatus.NotConnected; }
        }

        /// <summary>Forces a reload (Refresh suggestions). No-op with a status text when not connected.</summary>
        public ConnectionStatus Refresh(string frameId)
        {
            try
            {
                if (frameId == null || !_frames.TryGetValue(frameId, out var fr)) return ConnectionStatus.NotConnected;
                var k = fr.Key;
                if (k == null || k.Database.Length == 0) return StatusFor(frameId);
                _failed.TryRemove(k, out _);
                // The snapshot may have been evicted while the window kept its key: re-create it first, or Refresh has nothing to reload.
                var refs = fr.Refs;
                if (refs != null && !_gw.HasState(k))
                {
                    Log("window-reactivate db=" + k.Database + " source=refresh");
                    _gw.Activate(k, refs.Factory);
                }
                _gw.Refresh(k, force: true);
                RefreshReferenced(frameId);
                return StatusFor(frameId);
            }
            catch { return ConnectionStatus.NotConnected; }
        }

        /// <summary>Tells the service a batch ran.</summary>
        public void NotifyExecuted(string frameId, string batchText)
        {
            try { var k = KeyFor(frameId); if (k != null && k.Database.Length != 0) _gw.NotifyBatchExecuted(k, batchText); } catch { }
        }

        /// <summary>Drops a closed frame.</summary>
        public void Forget(string frameId) { if (frameId != null) _frames.TryRemove(frameId, out _); }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0) { try { _gw.SnapshotChanged -= OnSnapshotChanged; } catch { } }
        }

        private void OnSnapshotChanged(ConnectionKey key, LoadStatus status)
        {
            try
            {
                if (status == LoadStatus.Failed) _failed[key] = "Metadata load failed";
                else _failed.TryRemove(key, out _);
            }
            catch { }
            try
            {
                if (_referenced.TryGetValue(key, out ReferencedEntry? e)) OnReferenced(e, status);
            }
            catch { }
        }

        private void Process(ConnectionFacts f, DateTime receivedUtc)
        {
            var fr = _frames.GetOrAdd(f.FrameId, _ => new Frame());
            bool poll = f.Source == FactSource.FocusPoll || f.Source == FactSource.ExecutePoll;
            if (poll)
            {
                // F3: a poll read from another window (Object Explorer) is not this document's connection.
                if (!string.Equals(f.SourceFrameId, f.FrameId, StringComparison.Ordinal)) return;
                if (receivedUtc - fr.LastEditorUtc < EditorWindow) return;
            }
            else if (f.Source == FactSource.EditorEvent) fr.LastEditorUtc = receivedUtc;

            string db = f.Database ?? string.Empty;
            bool disconnect = f.IsConnected == false || f.IsDisconnectEvent || (db.Length == 0 && fr.LastWasDisconnect);
            if (disconnect)
            {
                fr.LastWasDisconnect = true;
                fr.Key = null;
                fr.Refs = null;
                fr.Base = ConnectionStatus.NotConnected;
                return;
            }
            fr.LastWasDisconnect = false;

            if (string.IsNullOrWhiteSpace(f.Server)) { fr.Key = null; fr.Refs = null; fr.Base = ConnectionStatus.NotConnected; return; }
            if (f.AuthKind == AuthKind.Entra || f.AuthKind == AuthKind.Unknown)
            {
                fr.Key = null;
                fr.Refs = null;
                fr.Base = ConnectionStatus.ScriptLocal(f.AuthKind == AuthKind.Entra
                    ? "Entra authentication is not supported yet; using script-local completion"
                    : "Unknown authentication; using script-local completion");
                return;
            }
            if (f.AuthKind == AuthKind.Sql && (string.IsNullOrEmpty(f.UserName) || f.Password == null || f.Password.Length == 0))
            {
                fr.Key = null;
                fr.Refs = null;
                fr.Base = ConnectionStatus.ScriptLocal("SQL login credentials unavailable; using script-local completion");
                return;
            }

            string principal = f.AuthKind == AuthKind.Sql
                ? f.UserName!
                : "windows:" + (string.IsNullOrEmpty(f.UserName) ? Environment.UserDomainName + "\\" + Environment.UserName : f.UserName);
            var key = new ConnectionKey(f.Server, db, principal);
            if (key.Equals(fr.Key))
            {
                // The service event also fires on tab switch: same key, nothing to do unless the snapshot was evicted meanwhile.
                if (db.Length != 0) Reactivate(fr, key, "focus");
                return;
            }

            fr.Key = key;
            // Names only (the database is already in other log lines); shows which database a window switched to and why.
            Log("window-db id=" + ShortId(f.FrameId) + " db=" + (db.Length == 0 ? "(pending)" : db) + " source=" + f.Source);
            if (db.Length == 0)
            {
                // F4: pending until the database arrives; no load.
                fr.Refs = null;
                fr.Base = ConnectionStatus.Loading;
                return;
            }
            fr.Base = ConnectionStatus.Loading;
            _failed.TryRemove(key, out _);
            var factory = _factoryBuilder(f, key);
            fr.Refs = new FrameReferences(f.FrameId, key, factory);
            Interlocked.Exchange(ref fr.LastReactivateTicks, _now().Ticks);
            _gw.Activate(key, factory);
        }

        /// <summary>
        /// Self-heal: the frame still has its key but the gateway has no snapshot (idle-evicted). Activate again (disk warm start,
        /// then probe), at most once per <see cref="ReactivateInterval"/> per frame, off the calling thread.
        /// </summary>
        private void Reactivate(Frame fr, ConnectionKey key, string source)
        {
            try
            {
                var refs = fr.Refs;
                if (refs == null || !key.Equals(refs.Key) || key.Equals(fr.NoHealKey) || _gw.HasState(key)) return;
                long now = _now().Ticks;
                long last = Interlocked.Read(ref fr.LastReactivateTicks);
                if (now - last < ReactivateInterval.Ticks) return;
                if (Interlocked.CompareExchange(ref fr.LastReactivateTicks, now, last) != last) return;
                _executor(() =>
                {
                    try
                    {
                        if (_gw.HasState(key)) return;
                        Log("window-reactivate db=" + key.Database + " source=" + source);
                        _gw.Activate(key, refs.Factory);
                        // A filtered key never gets state: stop retrying it until the window's key changes.
                        if (!_gw.HasState(key)) fr.NoHealKey = key;
                    }
                    catch { }
                });
            }
            catch { }
        }

        // ---- cross-database (D-028) ----

        internal bool IsAllowed(string server, string database)
        {
            try { return _isAllowed(server, database); } catch { return false; }
        }

        internal long Tick() => Interlocked.Increment(ref _clock);

        // Slow path: validates nothing (the catalog did) and registers the entry, evicting the LRU one over the cap.
        internal ReferencedEntry? GetOrAddEntry(FrameReferences refs, string typed, string canonical)
        {
            var evicted = new List<ReferencedEntry>();
            ReferencedEntry? e;
            lock (_refLock)
            {
                if (refs.Entries.TryGetValue(typed, out e) && !e.Evicted) return e;
                var key = new ConnectionKey(refs.Key.Server, canonical, refs.Key.Principal);
                if (!_referenced.TryGetValue(key, out e) || e.Evicted)
                {
                    while (CountFor(refs.Key) >= _maxReferenced)
                    {
                        ReferencedEntry? victim = FindVictim(refs.Key);
                        if (victim == null) break;
                        victim.Evicted = true;
                        _referenced.TryRemove(victim.Key, out _);
                        evicted.Add(victim);
                    }
                    e = new ReferencedEntry(key);
                    _referenced[key] = e;
                }
                e.LastUsed = Tick();
                refs.Entries[typed] = e;
            }
            foreach (var v in evicted)
            {
                try { _gw.Evict(v.Key); } catch { }
            }
            return e;
        }

        private int CountFor(ConnectionKey scope)
        {
            int n = 0;
            foreach (var kv in _referenced)
                if (SameScope(kv.Key, scope)) n++;
            return n;
        }

        private ReferencedEntry? FindVictim(ConnectionKey scope)
        {
            ReferencedEntry? best = null;
            foreach (var kv in _referenced)
            {
                if (!SameScope(kv.Key, scope) || IsFrameCurrent(kv.Key)) continue;
                if (best == null || kv.Value.LastUsed < best.LastUsed) best = kv.Value;
            }
            return best;
        }

        private bool IsFrameCurrent(ConnectionKey key)
        {
            foreach (var kv in _frames)
                if (key.Equals(kv.Value.Key)) return true;
            return false;
        }

        private static bool SameScope(ConnectionKey a, ConnectionKey b) =>
            string.Equals(a.Server, b.Server, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.Principal, b.Principal, StringComparison.OrdinalIgnoreCase);

        // Ready snapshot: true. Otherwise at most one background load per key, and false.
        internal bool Resolve(FrameReferences refs, ReferencedEntry e, out ISchemaCatalog catalog)
        {
            catalog = null!;
            ISchemaCatalog? c = _gw.TryGetCatalog(e.Key);
            if (c != null)
            {
                e.LastUsed = Tick();
                catalog = c;
                // J2: the snapshot was already loaded (another tab or the disk cache), so no request/ready pair; log once.
                if (Interlocked.Exchange(ref e.ReadyLogged, 1) == 0) Log("cross-db ready db=" + e.Key.Database + " source=loaded");
                return true;
            }
            if (e.Failed) return false;
            lock (e)
            {
                e.Requesters[refs.FrameId] = 1;
                if (e.Pending) return false;
                e.Pending = true;
            }
            Log("cross-db request db=" + e.Key.Database);
            try { _gw.Activate(e.Key, WithDatabase(refs.Factory, e.Key.Database)); }
            catch { }
            return false;
        }

        private static Func<CancellationToken, Task<DbConnection>> WithDatabase(Func<CancellationToken, Task<DbConnection>> inner, string db) =>
            async ct =>
            {
                DbConnection c = await inner(ct).ConfigureAwait(false);
                if (c == null) return c!;
                try
                {
                    if (c.State != System.Data.ConnectionState.Open) await c.OpenAsync(ct).ConfigureAwait(false);
                    c.ChangeDatabase(db);
                }
                catch { try { c.Dispose(); } catch { } throw; }
                return c;
            };

        private void OnReferenced(ReferencedEntry e, LoadStatus status)
        {
            e.Pending = false;
            bool ready = _gw.TryGetCatalog(e.Key) != null;
            if (!ready)
            {
                if (status == LoadStatus.Failed)
                {
                    e.Failed = true;
                    e.Requesters.Clear();
                    Log("cross-db unavailable db=" + e.Key.Database + " status=" + status);
                }
                return;
            }
            e.Failed = false;
            Interlocked.Exchange(ref e.ReadyLogged, 1);
            Log("cross-db ready db=" + e.Key.Database);
            foreach (string frame in new List<string>(e.Requesters.Keys))
            {
                if (!e.Requesters.TryRemove(frame, out _)) continue;
                try { ReferencedDatabaseReady?.Invoke(frame, e.Key.Database); } catch { }
            }
        }

        private void RefreshReferenced(string frameId)
        {
            var wasFailed = new HashSet<ReferencedEntry>();
            foreach (var kv in _referenced)
                if (kv.Value.Failed) { wasFailed.Add(kv.Value); kv.Value.Failed = false; }
            if (!_frames.TryGetValue(frameId, out var fr)) return;
            FrameReferences? refs = fr.Refs;
            if (refs == null) return;
            foreach (var kv in refs.Entries)
            {
                ReferencedEntry e = kv.Value;
                if (e.Evicted) continue;
                e.Requesters[frameId] = 1;
                if (wasFailed.Contains(e)) e.Pending = true;
                try { _gw.Refresh(e.Key, force: true); } catch { }
            }
        }

        private void Log(string m) { try { _log?.Invoke(m); } catch { } }

        private static string ShortId(string? id) => string.IsNullOrEmpty(id) ? "-" : id!.Length <= 8 ? id! : id!.Substring(0, 8);

        private static Func<CancellationToken, Task<DbConnection>> DefaultFactory(ConnectionFacts f, ConnectionKey key)
        {
            bool win = f.AuthKind == AuthKind.Windows;
            SecureString? pwd = null;
            if (!win && f.Password != null) { pwd = f.Password.Copy(); pwd.MakeReadOnly(); }
            string server = key.Server, db = key.Database, user = win ? string.Empty : key.Principal;
            bool enc = f.Encrypt, trust = f.TrustServerCertificate, strict = f.StrictEncrypt;
            string? hostInCert = f.HostNameInCertificate;
            return ct =>
            {
                var o = new ConnectionOptions
                {
                    Server = server, Database = db, UseWindowsAuth = win, UserName = user,
                    Password = pwd, Encrypt = enc, TrustServerCertificate = trust,
                    StrictEncrypt = strict, HostNameInCertificate = hostInCert,
                };
                return Task.FromResult(SqlConnectionFactory.Create(o));
            };
        }
    }
}
