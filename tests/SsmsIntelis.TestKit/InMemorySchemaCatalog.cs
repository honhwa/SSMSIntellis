using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.TestKit
{
    /// <summary>Simple in-memory <see cref="ISchemaCatalog"/> for tests. Build it, then use it read-only.</summary>
    public sealed class InMemorySchemaCatalog : ISchemaCatalog
    {
        private readonly List<string> _databases = new List<string>();
        private readonly List<string> _schemas = new List<string>();
        private readonly List<CatalogObject> _objects = new List<CatalogObject>();
        private readonly Dictionary<string, int> _byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, List<CatalogColumn>> _columns = new Dictionary<int, List<CatalogColumn>>();
        private readonly Dictionary<int, List<CatalogParameter>> _parameters = new Dictionary<int, List<CatalogParameter>>();
        private readonly List<CatalogForeignKey> _foreignKeys = new List<CatalogForeignKey>();
        private static readonly IReadOnlyList<CatalogColumn> NoColumns = new CatalogColumn[0];
        private static readonly IReadOnlyList<CatalogParameter> NoParameters = new CatalogParameter[0];
        private static readonly IReadOnlyList<CatalogForeignKey> NoForeignKeys = new CatalogForeignKey[0];

        /// <summary>Creates an empty catalog.</summary>
        public InMemorySchemaCatalog(string databaseName, string defaultSchema = "dbo")
        {
            DatabaseName = databaseName;
            DefaultSchema = defaultSchema;
            _databases.Add(databaseName);
        }

        /// <inheritdoc />
        public string DatabaseName { get; }

        /// <inheritdoc />
        public string DefaultSchema { get; }

        /// <inheritdoc />
        public IReadOnlyList<string> Databases => _databases;

        /// <inheritdoc />
        public IReadOnlyList<string> Schemas => _schemas;

        /// <inheritdoc />
        public IReadOnlyList<CatalogObject> Objects => _objects;

        /// <summary>Adds a server-level database name (ignored when already present).</summary>
        public void AddDatabase(string name)
        {
            foreach (var d in _databases)
                if (string.Equals(d, name, StringComparison.OrdinalIgnoreCase)) return;
            _databases.Add(name);
        }

        /// <summary>Adds a schema (ignored when already present).</summary>
        public void AddSchema(string name)
        {
            foreach (var s in _schemas)
                if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) return;
            _schemas.Add(name);
        }

        /// <summary>Adds an object; ids are assigned in call order starting at 1. Returns the id.</summary>
        public int AddObject(string schema, string name, ObjectKinds kind, int synonymTargetId = -1)
        {
            int id = _objects.Count + 1;
            _objects.Add(new CatalogObject(id, schema, name, kind, synonymTargetId));
            _byName[Key(schema, name)] = id;
            AddSchema(schema);
            return id;
        }

        /// <summary>Points an already added synonym at its target.</summary>
        public void SetSynonymTarget(int synonymId, int targetId)
        {
            var o = _objects[synonymId - 1];
            _objects[synonymId - 1] = new CatalogObject(o.Id, o.Schema, o.Name, o.Kind, targetId);
        }

        /// <summary>Appends a column; its ordinal is its position.</summary>
        public void AddColumn(int objectId, string name, string typeName, ColumnFlags flags = ColumnFlags.None)
        {
            if (!_columns.TryGetValue(objectId, out var list))
                _columns[objectId] = list = new List<CatalogColumn>();
            list.Add(new CatalogColumn(name, typeName, list.Count, flags));
        }

        /// <summary>Appends a parameter; its ordinal is its position.</summary>
        public void AddParameter(int objectId, string name, string typeName, bool isOutput = false, bool hasDefault = false)
        {
            if (!_parameters.TryGetValue(objectId, out var list))
                _parameters[objectId] = list = new List<CatalogParameter>();
            list.Add(new CatalogParameter(name, typeName, list.Count, isOutput, hasDefault));
        }

        /// <summary>Adds a foreign key.</summary>
        public void AddForeignKey(string name, int fromObjectId, IReadOnlyList<string> fromColumns, int toObjectId, IReadOnlyList<string> toColumns)
        {
            _foreignKeys.Add(new CatalogForeignKey(name, fromObjectId, toObjectId, fromColumns, toColumns));
        }

        /// <inheritdoc />
        public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj)
        {
            if (name != null)
            {
                if (schemaOrNull != null)
                    return Find(schemaOrNull, name, out obj);
                if (Find(DefaultSchema, name, out obj)) return true;
                if (Find("dbo", name, out obj)) return true;
            }
            obj = default(CatalogObject);
            return false;
        }

        /// <inheritdoc />
        public IReadOnlyList<CatalogColumn> GetColumns(int objectId)
        {
            // Synonyms resolve to the target; the hop limit guards against cycles.
            for (int hop = 0; hop < 8; hop++)
            {
                if (objectId < 1 || objectId > _objects.Count) return NoColumns;
                var o = _objects[objectId - 1];
                if (o.Kind != ObjectKinds.Synonym)
                    return _columns.TryGetValue(objectId, out var list) ? list : NoColumns;
                objectId = o.SynonymTargetId;
            }
            return NoColumns;
        }

        /// <inheritdoc />
        public IReadOnlyList<CatalogParameter> GetParameters(int objectId)
            => _parameters.TryGetValue(objectId, out var list) ? list : NoParameters;

        /// <inheritdoc />
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId)
        {
            List<CatalogForeignKey> result = null;
            foreach (var fk in _foreignKeys)
            {
                if (fk.FromObjectId == objectId || fk.ToObjectId == objectId)
                {
                    if (result == null) result = new List<CatalogForeignKey>();
                    result.Add(fk);
                }
            }
            return result ?? NoForeignKeys;
        }

        private bool Find(string schema, string name, out CatalogObject obj)
        {
            if (_byName.TryGetValue(Key(schema, name), out int id))
            {
                obj = _objects[id - 1];
                return true;
            }
            obj = default(CatalogObject);
            return false;
        }

        private static string Key(string schema, string name) => schema + "\u0000" + name;
    }
}
