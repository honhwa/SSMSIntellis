using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Service
{
    /// <summary>Seam over <see cref="MetadataLoader"/> so the service can be tested without SQL.</summary>
    public interface IMetadataSource
    {
        /// <summary>Loads the connection's database.</summary>
        Task<LoadResult> LoadAsync(DbConnection connection, CancellationToken ct);

        /// <summary>Cheap change-stamp probe; null on error.</summary>
        Task<ChangeStamp?> ProbeStampAsync(DbConnection connection, CancellationToken ct, int knownColumnCount);
    }

    /// <summary>Optional: a source that can load without procedure header text (quick first pass, then a full load).</summary>
    public interface IQuickMetadataSource
    {
        /// <summary>Loads everything except procedure header text (parameter defaults then come only from has_default_value).</summary>
        Task<LoadResult> LoadQuickAsync(DbConnection connection, CancellationToken ct);
    }

    /// <summary>Production source backed by <see cref="MetadataLoader"/>.</summary>
    public sealed class LoaderSource : IMetadataSource, IQuickMetadataSource
    {
        private readonly MetadataLoader _loader;

        /// <summary>Wraps a loader.</summary>
        public LoaderSource(MetadataLoader? loader = null) { _loader = loader ?? new MetadataLoader(); }

        /// <inheritdoc />
        public Task<LoadResult> LoadAsync(DbConnection connection, CancellationToken ct) => _loader.LoadAsync(connection, ct);

        /// <inheritdoc />
        public Task<LoadResult> LoadQuickAsync(DbConnection connection, CancellationToken ct) => _loader.LoadAsync(connection, ct, parameterText: false);

        /// <inheritdoc />
        public Task<ChangeStamp?> ProbeStampAsync(DbConnection connection, CancellationToken ct, int knownColumnCount) =>
            _loader.ProbeStampAsync(connection, ct, knownColumnCount);
    }
}
