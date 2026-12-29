using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Service
{
    /// <summary>
    /// Snapshot store with single-flight loads, a 60 s debounced change probe, manual refresh and LRU eviction (PLAN 5.6, P-17, P-19).
    /// Public methods never block on I/O and never throw. Connections are supplied per key by the caller, so no secret reaches this class.
    /// </summary>
    public sealed class MetadataService : IDisposable
    {
        /// <summary>Minimum time between probes (or automatic load attempts) of one key.</summary>
        public static readonly TimeSpan Debounce = TimeSpan.FromSeconds(60);

        /// <summary>Snapshots neither activated nor read for this long are evicted from memory.</summary>
        public static readonly TimeSpan IdleEviction = TimeSpan.FromMinutes(30);

        private sealed class KeyState
        {
            public SchemaSnapshot? Current;           // Volatile / Interlocked only
            public LoadStatus CurrentStatus;          // under lock
            public ChangeStamp? Baseline;             // under lock
            public SchemaSnapshot? Pending;           // completed, held while a popup is open
            public LoadStatus PendingStatus;
            public ChangeStamp? PendingBaseline;
            public Func<CancellationToken, Task<DbConnection>>? Factory;
            public CancellationTokenSource? Cts;
            public long RunId;
            public bool Running, Probing, Rerun, DiskTried, Evicted;
            public bool NoAccess;                     // under lock: DB offline / no access; not retried until Refresh(force)
            public DateTime LastCheck = DateTime.MinValue;
            public DateTime LastActivated;
            public long LastReadTicks;                // Volatile only: last TryGetCatalog that returned a snapshot
        }

        private readonly ConcurrentDictionary<ConnectionKey, KeyState> _states = new ConcurrentDictionary<ConnectionKey, KeyState>();
        private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _databases = new ConcurrentDictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly DiskCache _cache;
        private readonly IMetadataSource _source;
        private readonly ConnectionFilter _filter;
        private readonly Action<string>? _log;
        private readonly Func<DateTime> _now;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly Timer? _timer;
        private volatile bool _popupOpen;

        /// <summary>Creates a service.</summary>
        /// <param name="cache">Disk cache.</param>
        /// <param name="source">Loader seam; null uses a real <see cref="MetadataLoader"/>.</param>
        /// <param name="filter">Server/database filter; null allows everything.</param>
        /// <param name="log">Log sink (never receives secrets).</param>
        /// <param name="utcNow">Injectable clock.</param>
        /// <param name="startEvictionTimer">Runs eviction every 5 minutes.</param>
        public MetadataService(DiskCache cache, IMetadataSource? source = null, ConnectionFilter? filter = null,
            Action<string>? log = null, Func<DateTime>? utcNow = null, bool startEvictionTimer = true)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _log = log;
            _source = source ?? new LoaderSource(new MetadataLoader { Log = log });
            _filter = filter ?? new ConnectionFilter();
            _now = utcNow ?? (() => DateTime.UtcNow);
            if (startEvictionTimer) _timer = new Timer(_ => EvictExpired(), null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
        }

        /// <summary>Raised off the UI thread after a load finished or a snapshot was published. Failed/Partial mean the old snapshot was kept.</summary>
        public event Action<ConnectionKey, LoadStatus>? SnapshotChanged;

        /// <summary>While true, completed loads are held and published when it turns false (P-17).</summary>
        public bool PopupOpen
        {
            set
            {
                _popupOpen = value;
                if (!value) Task.Run(FlushPending);
            }
        }

        /// <summary>
        /// Typing path: lock-free read of the current snapshot; null when none. No I/O, no allocation.
        /// A successful read counts as use, so a window kept on one database is not idle-evicted while it is used.
        /// </summary>
        public ISchemaCatalog? TryGetCatalog(ConnectionKey key)
        {
            if (key == null || !_states.TryGetValue(key, out var st)) return null;
            var snap = Volatile.Read(ref st.Current);
            if (snap != null) Volatile.Write(ref st.LastReadTicks, _now().Ticks);
            return snap;
        }

        /// <summary>True while the key is tracked (loading or loaded); false after eviction. Lock-free.</summary>
        public bool HasState(ConnectionKey key) => key != null && _states.TryGetValue(key, out var st) && !st.Evicted;

        /// <summary>The database list shared by all databases of (server, principal); empty when unknown.</summary>
        public IReadOnlyList<string> GetDatabases(ConnectionKey key)
        {
            if (key != null && _databases.TryGetValue(ListKey(key), out var l)) return l;
            return Array.Empty<string>();
        }

        /// <summary>Window focus / database change: warm-start from disk if nothing is in memory, then probe (debounced).</summary>
        public void Activate(ConnectionKey key, Func<CancellationToken, Task<DbConnection>> connectionFactory)
        {
            try
            {
                if (key == null || connectionFactory == null || !Allowed(key)) return;
                var now = _now();
                EvictExpired();
                var st = _states.GetOrAdd(key, _ => new KeyState());
                if (st.Evicted) { _states.TryRemove(key, out _); st = _states.GetOrAdd(key, _ => new KeyState()); }
                bool tryDisk;
                lock (st)
                {
                    st.Factory = connectionFactory;
                    st.LastActivated = now;
                    tryDisk = Volatile.Read(ref st.Current) == null && !st.DiskTried && !st.Running;
                    if (tryDisk) st.DiskTried = true;
                }
                if (!tryDisk) { Consider(st, key, false); return; }
                var s = st;
                Task.Run(() =>
                {
                    try
                    {
                        var dsw = System.Diagnostics.Stopwatch.StartNew();
                        bool hit = _cache.TryRead(key.Server, key.Database, key.Principal, out var snap) && snap != null;
                        Log("metadata-disk\tdb=" + key.Database + "\thit=" + (hit ? 1 : 0) + "\tms=" + dsw.ElapsedMilliseconds);
                        if (hit) Accept(s, key, snap!, LoadStatus.Complete, snap!.Stamp, fromDisk: true);
                    }
                    catch (Exception e) { Log("disk warm start failed: " + e.Message); }
                    Consider(s, key, false);
                });
            }
            catch (Exception e) { Log("Activate failed: " + e.Message); }
        }

        /// <summary>Manual refresh. <paramref name="force"/> skips the debounce and stamp compare and restarts a running load.</summary>
        public void Refresh(ConnectionKey key, bool force)
        {
            try
            {
                if (key == null || !Allowed(key) || !_states.TryGetValue(key, out var st)) return;
                Consider(st, key, force);
            }
            catch (Exception e) { Log("Refresh failed: " + e.Message); }
        }

        /// <summary>Call after a batch ran; schedules a reload when the batch looks like DDL. Skips the debounce, still single-flight.</summary>
        public void NotifyBatchExecuted(ConnectionKey key, string batchText)
        {
            try
            {
                if (key == null || !Allowed(key) || !_states.TryGetValue(key, out var st)) return;
                if (!DdlDetector.ChangesSchema(batchText)) return;
                lock (st) { if (st.NoAccess) return; }
                StartLoad(st, key, cancelRunning: false, rerunIfBusy: true);
            }
            catch (Exception e) { Log("NotifyBatchExecuted failed: " + e.Message); }
        }

        /// <summary>Drops the in-memory snapshot of a key and cancels its load (the disk file stays). Safe to call at any time.</summary>
        public void Evict(ConnectionKey key)
        {
            try
            {
                if (key == null || !_states.TryRemove(key, out var st)) return;
                CancellationTokenSource? cts;
                lock (st) { st.Evicted = true; cts = st.Cts; st.Pending = null; }
                Cancel(cts);
                Log("metadata-evict\tdb=" + key.Database + "\treason=lru");
            }
            catch (Exception e) { Log("Evict failed: " + e.Message); }
        }

        /// <summary>True for SqlException numbers 916, 4060, 942, 952 (no access / database offline). Read by reflection: SqlClient stays confined to Loading.</summary>
        internal static bool IsNoAccess(Exception? e)
        {
            for (int depth = 0; e != null && depth < 4; depth++, e = e.InnerException)
            {
                try
                {
                    var p = e.GetType().GetProperty("Number");
                    if (p != null && p.PropertyType == typeof(int))
                    {
                        int n = (int)p.GetValue(e, null)!;
                        if (n == 916 || n == 4060 || n == 942 || n == 952) return true;
                    }
                }
                catch (Exception) { }
            }
            return false;
        }

        /// <summary>Drops snapshots neither activated nor read for 30 minutes (disk files stay). Safe to call at any time.</summary>
        public void EvictExpired()
        {
            try
            {
                var now = _now();
                foreach (var kv in _states)
                {
                    var st = kv.Value;
                    CancellationTokenSource? cts = null;
                    lock (st)
                    {
                        long read = Volatile.Read(ref st.LastReadTicks);
                        DateTime last = read > st.LastActivated.Ticks ? new DateTime(read, DateTimeKind.Utc) : st.LastActivated;
                        if (now - last <= IdleEviction || st.Evicted || st.Running) continue;
                        st.Evicted = true;
                        cts = st.Cts;
                        st.Pending = null;
                    }
                    _states.TryRemove(kv.Key, out _);
                    Cancel(cts);
                    Log("metadata-evict\tdb=" + kv.Key.Database + "\treason=idle");
                }
            }
            catch (Exception e) { Log("Evict failed: " + e.Message); }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _timer?.Dispose();
            try { _lifetime.Cancel(); } catch (Exception) { }
        }

        private bool Allowed(ConnectionKey key) => key.Database.Length > 0 && _filter.IsAllowed(key.Server, key.Database);

        private static string ListKey(ConnectionKey k) => k.Server + "\u0001" + k.Principal;

        private void Log(string m) { try { _log?.Invoke(m); } catch (Exception) { } }

        private static void Cancel(CancellationTokenSource? cts) { try { cts?.Cancel(); } catch (Exception) { } }

        // Decides between nothing, a load, or a stamp probe.
        private void Consider(KeyState st, ConnectionKey key, bool force)
        {
            bool load = false, probe = false;
            int cols = 0;
            lock (st)
            {
                if (st.Evicted || st.Factory == null) return;
                if (force) { load = true; st.NoAccess = false; }
                else if (st.NoAccess) return;
                else if (!st.Running && !st.Probing)
                {
                    var now = _now();
                    if (now - st.LastCheck < Debounce)
                    {
                        if (Volatile.Read(ref st.Current) == null) Log("metadata-load-debounced\tdb=" + key.Database);
                    }
                    else
                    {
                        st.LastCheck = now;
                        var cur = Volatile.Read(ref st.Current);
                        if (cur == null) load = true;
                        else { st.Probing = true; probe = true; cols = cur.Stamp.ColumnCount; }
                    }
                }
            }
            if (load) StartLoad(st, key, cancelRunning: force, rerunIfBusy: false);
            else if (probe) Task.Run(() => RunProbe(st, key, cols));
        }

        private async Task RunProbe(KeyState st, ConnectionKey key, int cols)
        {
            bool changed = false;
            DbConnection? conn = null;
            try
            {
                Func<CancellationToken, Task<DbConnection>>? f;
                lock (st) f = st.Factory;
                if (f == null) return;
                conn = await f(_lifetime.Token).ConfigureAwait(false);
                var stamp = await _source.ProbeStampAsync(conn, _lifetime.Token, cols).ConfigureAwait(false);
                lock (st) changed = stamp.HasValue && (!st.Baseline.HasValue || !st.Baseline.Value.Equals(stamp.Value));
            }
            catch (Exception e) { Log("probe failed: " + e.Message); }
            finally
            {
                try { conn?.Dispose(); } catch (Exception) { }
                lock (st) st.Probing = false;
            }
            if (changed) StartLoad(st, key, cancelRunning: false, rerunIfBusy: false);
        }

        private void StartLoad(KeyState st, ConnectionKey key, bool cancelRunning, bool rerunIfBusy)
        {
            Func<CancellationToken, Task<DbConnection>>? factory;
            CancellationTokenSource cts;
            long id;
            lock (st)
            {
                factory = st.Factory;
                if (st.Evicted || factory == null) return;
                if (st.Running && !cancelRunning) { if (rerunIfBusy) st.Rerun = true; return; }
                id = ++st.RunId; // before Cancel: a cancelled run's continuation may run inline and must see itself superseded
                if (st.Running) Cancel(st.Cts);
                cts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                st.Cts = cts;
                st.Running = true;
                st.Rerun = false;
            }
            Task.Run(() => RunLoad(st, key, factory, cts, id));
        }

        private async Task RunLoad(KeyState st, ConnectionKey key, Func<CancellationToken, Task<DbConnection>> factory, CancellationTokenSource cts, long id)
        {
            LoadResult? result = null;
            DbConnection? conn = null;
            bool noAccess = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long connectMs = -1;
            // Nothing to show yet (no memory, no disk snapshot): a quick pass without procedure text first, the full pass right after.
            var quickSource = _source as IQuickMetadataSource;
            bool quick;
            lock (st) quick = quickSource != null && Volatile.Read(ref st.Current) == null && st.Pending == null; // pending: held while a list is open
            Log("metadata-load-start\tdb=" + key.Database + "\trun=" + id + "\tpass=" + (quick ? "quick" : "full"));
            try
            {
                conn = await factory(cts.Token).ConfigureAwait(false);
                if (conn != null && conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync(cts.Token).ConfigureAwait(false);
                connectMs = sw.ElapsedMilliseconds;
                result = quick
                    ? await quickSource!.LoadQuickAsync(conn!, cts.Token).ConfigureAwait(false)
                    : await _source.LoadAsync(conn!, cts.Token).ConfigureAwait(false);
            }
            catch (Exception e) { Log("load failed: db=" + key.Database + " " + e.GetType().Name + ": " + e.Message); noAccess = IsNoAccess(e); }
            finally { try { conn?.Dispose(); } catch (Exception) { } }
            // Timing evidence for slow loads: names and counts only, never query text.
            Log("metadata-load\tdb=" + key.Database + "\trun=" + id + "\tpass=" + (quick ? "quick" : "full") + "\tconnectMs=" + connectMs + "\tqueryMs=" + (long)(result?.Elapsed.TotalMilliseconds ?? -1)
                + "\ttotalMs=" + sw.ElapsedMilliseconds + "\tstatus=" + (result?.Status.ToString() ?? (cts.IsCancellationRequested ? "Cancelled" : "Failed"))
                + "\tobjects=" + (result?.Snapshot?.Objects.Count ?? -1));

            bool rerun = false, superseded = false;
            lock (st)
            {
                if (st.RunId != id || st.Evicted) superseded = true;
                else
                {
                    st.NoAccess = noAccess;
                    if (noAccess) st.Rerun = false;
                    st.Running = false;
                    st.Cts = null;
                    st.LastCheck = _now();
                    rerun = st.Rerun;
                    st.Rerun = false;
                }
            }
            try { cts.Dispose(); } catch (Exception) { }
            if (superseded) return;

            var status = result?.Status ?? LoadStatus.Failed;
            var snap = result?.Snapshot;
            if (status == LoadStatus.Failed || snap == null) Raise(key, LoadStatus.Failed);
            else
            {
                Accept(st, key, snap, status, result!.ServerStamp ?? snap.Stamp, fromDisk: false);
                if (quick) rerun = true; // parameter defaults come with the full pass
            }
            if (rerun) StartLoad(st, key, cancelRunning: false, rerunIfBusy: false);
        }

        // Applies the P-17 rules: Failed/Partial never replace a Complete snapshot; popup holds publication.
        private void Accept(KeyState st, ConnectionKey key, SchemaSnapshot snap, LoadStatus status, ChangeStamp baseline, bool fromDisk)
        {
            bool publish = false;
            lock (st)
            {
                if (st.Evicted) return;
                var cur = Volatile.Read(ref st.Current);
                if (fromDisk && cur != null) return;
                bool keepOld = status == LoadStatus.Partial && cur != null && st.CurrentStatus == LoadStatus.Complete;
                if (keepOld) { }
                else if (_popupOpen) { st.Pending = snap; st.PendingStatus = status; st.PendingBaseline = baseline; return; }
                else { PublishLocked(st, key, snap, status, baseline); publish = true; }
            }
            if (publish) AfterPublish(key, snap, status, !fromDisk);
            else Raise(key, status); // kept the old snapshot
        }

        private void PublishLocked(KeyState st, ConnectionKey key, SchemaSnapshot snap, LoadStatus status, ChangeStamp baseline)
        {
            Interlocked.Exchange(ref st.Current, snap);
            st.CurrentStatus = status;
            st.Baseline = baseline;
            st.Pending = null;
            if (snap.Databases.Count > 0) _databases[ListKey(key)] = snap.Databases;
        }

        private void AfterPublish(ConnectionKey key, SchemaSnapshot snap, LoadStatus status, bool write)
        {
            if (write && status == LoadStatus.Complete)
                Task.Run(() => { try { _cache.Write(key.Server, key.Database, key.Principal, snap); } catch (Exception e) { Log("cache write failed: " + e.Message); } });
            Raise(key, status);
        }

        private void FlushPending()
        {
            try
            {
                foreach (var kv in _states)
                {
                    var st = kv.Value;
                    SchemaSnapshot? snap;
                    LoadStatus status;
                    lock (st)
                    {
                        if (_popupOpen) return;
                        snap = st.Pending;
                        if (snap == null || st.Evicted) continue;
                        status = st.PendingStatus;
                        PublishLocked(st, kv.Key, snap, status, st.PendingBaseline ?? snap.Stamp);
                    }
                    AfterPublish(kv.Key, snap, status, true);
                }
            }
            catch (Exception e) { Log("flush failed: " + e.Message); }
        }

        private void Raise(ConnectionKey key, LoadStatus status)
        {
            try { SnapshotChanged?.Invoke(key, status); }
            catch (Exception e) { Log("SnapshotChanged handler failed: " + e.Message); }
        }
    }
}
