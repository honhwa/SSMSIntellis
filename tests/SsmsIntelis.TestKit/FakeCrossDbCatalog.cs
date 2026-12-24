using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.TestKit
{
    /// <summary>
    /// Test double for cross-database completion (D-028): wraps a current catalog and a set of named other-database catalogs.
    /// Records every <see cref="TryGetDatabase"/> call; a database can be marked "not ready" (returns false, like a pending load).
    /// </summary>
    public sealed class FakeCrossDbCatalog : ISchemaCatalog, ICrossDatabaseCatalog
    {
        private readonly InMemorySchemaCatalog _current;
        private readonly Dictionary<string, ISchemaCatalog> _others = new Dictionary<string, ISchemaCatalog>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _notReady = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _calls = new List<string>();

        /// <summary>Wraps the current database's catalog.</summary>
        public FakeCrossDbCatalog(InMemorySchemaCatalog current)
        {
            _current = current;
        }

        /// <summary>Every database name passed to <see cref="TryGetDatabase"/>, in call order.</summary>
        public IReadOnlyList<string> Calls => _calls;

        /// <summary>Adds another database; its name is also listed in the current catalog's Databases.</summary>
        public FakeCrossDbCatalog Add(InMemorySchemaCatalog other)
        {
            _others[other.DatabaseName] = other;
            _current.AddDatabase(other.DatabaseName);
            return this;
        }

        /// <summary>Makes a database report "not ready" (the name stays in Databases).</summary>
        public FakeCrossDbCatalog MarkNotReady(string name)
        {
            _notReady.Add(name);
            _current.AddDatabase(name);
            return this;
        }

        /// <inheritdoc />
        public bool TryGetDatabase(string databaseName, out ISchemaCatalog catalog)
        {
            _calls.Add(databaseName);
            if (!_notReady.Contains(databaseName) && _others.TryGetValue(databaseName, out catalog)) return true;
            catalog = null;
            return false;
        }

        /// <inheritdoc />
        public string DatabaseName => _current.DatabaseName;

        /// <inheritdoc />
        public string DefaultSchema => _current.DefaultSchema;

        /// <inheritdoc />
        public IReadOnlyList<string> Databases => _current.Databases;

        /// <inheritdoc />
        public IReadOnlyList<string> Schemas => _current.Schemas;

        /// <inheritdoc />
        public IReadOnlyList<CatalogObject> Objects => _current.Objects;

        /// <inheritdoc />
        public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj) => _current.TryGetObject(schemaOrNull, name, out obj);

        /// <inheritdoc />
        public IReadOnlyList<CatalogColumn> GetColumns(int objectId) => _current.GetColumns(objectId);

        /// <inheritdoc />
        public IReadOnlyList<CatalogParameter> GetParameters(int objectId) => _current.GetParameters(objectId);

        /// <inheritdoc />
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => _current.GetForeignKeys(objectId);
    }
}
