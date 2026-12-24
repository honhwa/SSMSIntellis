using System;
using System.Collections.Concurrent;
using System.Data.Common;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Tests.Service
{
    internal sealed class FakeClock
    {
        private long _ticks = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
        public DateTime Now => new DateTime(Interlocked.Read(ref _ticks), DateTimeKind.Utc);
        public void Advance(TimeSpan t) => Interlocked.Add(ref _ticks, t.Ticks);
    }

    internal sealed class FakeSource : IMetadataSource
    {
        public int Started, Completed, Probes;
        public TaskCompletionSource<bool> Gate = Open();
        public Func<LoadResult> Next = () => Result(Snap("db", 3), LoadStatus.Complete);
        public ChangeStamp? ProbeStamp = Stamp;
        public static readonly ChangeStamp Stamp = new ChangeStamp(1, 3, 0);

        public static TaskCompletionSource<bool> Open() { var g = new TaskCompletionSource<bool>(); g.SetResult(true); return g; }

        public static SchemaSnapshot Snap(string db, int objects)
        {
            var b = new SnapshotBuilder(db);
            b.AddSchema("dbo");
            b.AddDatabase("db1"); b.AddDatabase("db2");
            for (int i = 1; i <= objects; i++) b.AddObject(i, "dbo", "T" + i, ObjectKinds.Table);
            return b.Build();
        }

        public static LoadResult Result(SchemaSnapshot s, LoadStatus st, ChangeStamp? stamp = null) =>
            new LoadResult(s, st, st == LoadStatus.Complete ? null : "x", stamp ?? Stamp, TimeSpan.Zero);

        public static LoadResult Failed() => new LoadResult(null, LoadStatus.Failed, "boom", null, TimeSpan.Zero);

        public async Task<LoadResult> LoadAsync(DbConnection connection, CancellationToken ct)
        {
            Interlocked.Increment(ref Started);
            var gate = Gate;
            var cancel = new TaskCompletionSource<bool>();
            using (ct.Register(() => cancel.TrySetResult(true)))
                await Task.WhenAny(gate.Task, cancel.Task).ConfigureAwait(false);
            if (ct.IsCancellationRequested) return FakeSource.Failed();
            Interlocked.Increment(ref Completed);
            return Next();
        }

        public Task<ChangeStamp?> ProbeStampAsync(DbConnection connection, CancellationToken ct, int knownColumnCount)
        {
            Interlocked.Increment(ref Probes);
            return Task.FromResult(ProbeStamp);
        }
    }

    internal sealed class Harness : IDisposable
    {
        public readonly FakeClock Clock = new FakeClock();
        public readonly FakeSource Source = new FakeSource();
        public readonly string Root = Path.Combine(Path.GetTempPath(), "intelis-svc-" + Guid.NewGuid().ToString("N"));
        public readonly DiskCache Cache;
        public readonly MetadataService Svc;
        public readonly ConcurrentQueue<(ConnectionKey, LoadStatus)> Events = new ConcurrentQueue<(ConnectionKey, LoadStatus)>();
        public readonly ConcurrentQueue<string> Logs = new ConcurrentQueue<string>();
        public static readonly Func<CancellationToken, Task<DbConnection>> Factory = ct => Task.FromResult<DbConnection>(null);

        public Harness(ConnectionFilter filter = null)
        {
            Cache = new DiskCache(Root);
            Svc = new MetadataService(Cache, Source, filter, Logs.Enqueue, () => Clock.Now, startEvictionTimer: false);
            Svc.SnapshotChanged += (k, s) => Events.Enqueue((k, s));
        }

        public static ConnectionKey Key(string db = "db1", string server = "srv") => new ConnectionKey(server, db, "windows:D\\u");

        public static async Task Until(Func<bool> cond, int ms = 5000)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (!cond()) { if (DateTime.UtcNow > end) throw new TimeoutException("condition not met"); await Task.Delay(5); }
        }

        public void Dispose()
        {
            Svc.Dispose();
            try { Directory.Delete(Root, true); } catch (Exception) { }
        }
    }
}
