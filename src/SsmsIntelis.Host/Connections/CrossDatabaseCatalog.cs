using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Service;

namespace SsmsIntelis.Host.Connections
{
    /// <summary>One referenced database (server, name, principal) shared by all frames of that server and principal.</summary>
    internal sealed class ReferencedEntry
    {
        public ReferencedEntry(ConnectionKey key) { Key = key; }
        public ConnectionKey Key { get; }
        public long LastUsed;
        public volatile bool Evicted;
        public volatile bool Failed;
        public volatile bool Pending;
        /// <summary>1 once "cross-db ready" was logged for this entry (J2: also when the snapshot was already loaded).</summary>
        public int ReadyLogged;
        /// <summary>Frames waiting for the snapshot; each is notified once.</summary>
        public readonly ConcurrentDictionary<string, byte> Requesters = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
    }

    /// <summary>What one frame (for one current key) knows about its referenced databases.</summary>
    internal sealed class FrameReferences
    {
        public FrameReferences(string frameId, ConnectionKey key, Func<CancellationToken, Task<DbConnection>> factory)
        {
            FrameId = frameId; Key = key; Factory = factory;
        }
        public string FrameId { get; }
        public ConnectionKey Key { get; }
        public Func<CancellationToken, Task<DbConnection>> Factory { get; }
        /// <summary>Typed database name (ignore case) to its entry.</summary>
        public readonly ConcurrentDictionary<string, ReferencedEntry> Entries =
            new ConcurrentDictionary<string, ReferencedEntry>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The frame's current catalog plus access to other databases of the same server (D-028). Everything except
    /// <see cref="TryGetDatabase"/> delegates. Thread-safe; <see cref="TryGetDatabase"/> never blocks, never throws.
    /// </summary>
    public sealed class CrossDatabaseCatalog : ISchemaCatalog, ICrossDatabaseCatalog
    {
        private readonly ISchemaCatalog _inner;
        private readonly FrameReferences _refs;
        private readonly ConnectionTracker _owner;
        private volatile Dictionary<string, string>? _names; // typed (ignore case) -> canonical name

        internal CrossDatabaseCatalog(ISchemaCatalog inner, FrameReferences refs, ConnectionTracker owner)
        {
            _inner = inner; _refs = refs; _owner = owner;
        }

        /// <summary>The wrapped current-database catalog.</summary>
        public ISchemaCatalog Inner => _inner;

        internal FrameReferences References => _refs;

        /// <inheritdoc />
        public string DatabaseName => _inner.DatabaseName;
        /// <inheritdoc />
        public string DefaultSchema => _inner.DefaultSchema;
        /// <inheritdoc />
        public IReadOnlyList<string> Databases => _inner.Databases;
        /// <inheritdoc />
        public IReadOnlyList<string> Schemas => _inner.Schemas;
        /// <inheritdoc />
        public IReadOnlyList<CatalogObject> Objects => _inner.Objects;
        /// <inheritdoc />
        public bool TryGetObject(string? schemaOrNull, string name, out CatalogObject obj) => _inner.TryGetObject(schemaOrNull, name, out obj);
        /// <inheritdoc />
        public IReadOnlyList<CatalogColumn> GetColumns(int objectId) => _inner.GetColumns(objectId);
        /// <inheritdoc />
        public IReadOnlyList<CatalogParameter> GetParameters(int objectId) => _inner.GetParameters(objectId);
        /// <inheritdoc />
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => _inner.GetForeignKeys(objectId);

        /// <inheritdoc />
        public bool TryGetDatabase(string databaseName, out ISchemaCatalog catalog)
        {
            catalog = null!;
            try
            {
                if (string.IsNullOrEmpty(databaseName)) return false;
                if (!_refs.Entries.TryGetValue(databaseName, out ReferencedEntry? e) || e.Evicted)
                {
                    string? canonical = Canonical(databaseName);
                    if (canonical == null) return false;
                    e = _owner.GetOrAddEntry(_refs, databaseName, canonical);
                    if (e == null) return false;
                }
                return _owner.Resolve(_refs, e, out catalog);
            }
            catch { catalog = null!; return false; }
        }

        // Name must be in Databases, not the current database, and allowed by the filter.
        private string? Canonical(string name)
        {
            var map = _names;
            if (map == null)
            {
                map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                IReadOnlyList<string> dbs = _inner.Databases;
                if (dbs != null)
                    for (int i = 0; i < dbs.Count; i++)
                        if (dbs[i] != null && !map.ContainsKey(dbs[i])) map[dbs[i]] = dbs[i];
                _names = map;
            }
            if (!map.TryGetValue(name, out string? canonical)) return null;
            if (string.Equals(canonical, _inner.DatabaseName, StringComparison.OrdinalIgnoreCase)) return null;
            if (!_owner.IsAllowed(_refs.Key.Server, canonical)) return null;
            return canonical;
        }
    }
}
