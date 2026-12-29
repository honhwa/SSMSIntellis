using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Service;

namespace SsmsIntelis.Host.Connections
{
    /// <summary>The part of MetadataService the host uses; faked in tests.</summary>
    public interface IMetadataGateway
    {
        /// <summary>Lock-free catalog read.</summary>
        ISchemaCatalog? TryGetCatalog(ConnectionKey key);
        /// <summary>True while the service tracks the key (loading or loaded); false after eviction or before the first activation.</summary>
        bool HasState(ConnectionKey key);
        /// <summary>Warm start and probe.</summary>
        void Activate(ConnectionKey key, Func<CancellationToken, Task<DbConnection>> factory);
        /// <summary>Manual refresh.</summary>
        void Refresh(ConnectionKey key, bool force);
        /// <summary>Drops the in-memory snapshot of a key (referenced-database LRU).</summary>
        void Evict(ConnectionKey key);
        /// <summary>DDL detection hook.</summary>
        void NotifyBatchExecuted(ConnectionKey key, string batchText);
        /// <summary>Holds publication while true (P-17).</summary>
        bool PopupOpen { set; }
        /// <summary>Raised off the UI thread when a load finished.</summary>
        event Action<ConnectionKey, LoadStatus>? SnapshotChanged;
    }

    /// <summary>Adapter over <see cref="MetadataService"/>.</summary>
    public sealed class MetadataGateway : IMetadataGateway
    {
        private readonly MetadataService _svc;

        /// <summary>Wraps a service.</summary>
        public MetadataGateway(MetadataService svc) { _svc = svc ?? throw new ArgumentNullException(nameof(svc)); }

        /// <inheritdoc />
        public event Action<ConnectionKey, LoadStatus>? SnapshotChanged
        {
            add { _svc.SnapshotChanged += value; }
            remove { _svc.SnapshotChanged -= value; }
        }

        /// <inheritdoc />
        public bool PopupOpen { set { _svc.PopupOpen = value; } }
        /// <inheritdoc />
        public ISchemaCatalog? TryGetCatalog(ConnectionKey key) => _svc.TryGetCatalog(key);
        /// <inheritdoc />
        public bool HasState(ConnectionKey key) => _svc.HasState(key);
        /// <inheritdoc />
        public void Activate(ConnectionKey key, Func<CancellationToken, Task<DbConnection>> factory) => _svc.Activate(key, factory);
        /// <inheritdoc />
        public void Refresh(ConnectionKey key, bool force) => _svc.Refresh(key, force);
        /// <inheritdoc />
        public void Evict(ConnectionKey key) => _svc.Evict(key);
        /// <inheritdoc />
        public void NotifyBatchExecuted(ConnectionKey key, string batchText) => _svc.NotifyBatchExecuted(key, batchText);
    }

    /// <summary>Ref-counted popup hold: while any session is open, loads are not published (P-17).</summary>
    public sealed class PopupHold
    {
        private readonly IMetadataGateway _gw;
        private int _count;

        /// <summary>Creates a hold.</summary>
        public PopupHold(IMetadataGateway gw) { _gw = gw ?? throw new ArgumentNullException(nameof(gw)); }

        /// <summary>Opens a hold; dispose to release.</summary>
        public IDisposable Begin()
        {
            try { if (Interlocked.Increment(ref _count) == 1) _gw.PopupOpen = true; } catch { }
            return new Releaser(this);
        }

        private void End()
        {
            try { if (Interlocked.Decrement(ref _count) == 0) _gw.PopupOpen = false; } catch { }
        }

        private sealed class Releaser : IDisposable
        {
            private PopupHold? _owner;
            public Releaser(PopupHold o) { _owner = o; }
            public void Dispose() { Interlocked.Exchange(ref _owner, null)?.End(); }
        }
    }
}
