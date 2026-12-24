using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Mutable collector fed by the loader (or tests). <see cref="Build"/> produces an immutable <see cref="SchemaSnapshot"/>. Not thread-safe.</summary>
    public sealed class SnapshotBuilder
    {
        private readonly Dictionary<string, int> _pool = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _strings = new List<string>();
        private readonly List<int> _databases = new List<int>();
        private readonly HashSet<string> _databaseSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<int> _schemas = new List<int>();
        private readonly HashSet<string> _schemaSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ObjRec> _objects = new List<ObjRec>();
        private readonly List<long> _modify = new List<long>();
        private readonly List<KeyValuePair<int, ColRec>> _cols = new List<KeyValuePair<int, ColRec>>();
        private readonly List<KeyValuePair<int, ParRec>> _pars = new List<KeyValuePair<int, ParRec>>();
        private readonly List<FkRec> _fks = new List<FkRec>();
        private readonly List<int> _fkCols = new List<int>();
        private readonly string _databaseName;
        private string _defaultSchema = "dbo";
        private ServerInfo _server = ServerInfo.Empty;

        /// <summary>Creates a builder for one database.</summary>
        public SnapshotBuilder(string databaseName)
        {
            _databaseName = databaseName ?? throw new ArgumentNullException(nameof(databaseName));
            AddDatabase(databaseName);
        }

        /// <summary>Sets the default schema (default "dbo").</summary>
        public void SetDefaultSchema(string schema) { _defaultSchema = schema ?? "dbo"; }

        /// <summary>Records server facts.</summary>
        public void SetServerInfo(ServerInfo info) { _server = info ?? ServerInfo.Empty; }

        /// <summary>Adds a server-level database name (duplicates ignored).</summary>
        public void AddDatabase(string name)
        {
            if (name != null && _databaseSet.Add(name)) _databases.Add(Intern(name));
        }

        /// <summary>Adds a schema (duplicates ignored; <see cref="AddObject"/> adds its schema too).</summary>
        public void AddSchema(string name)
        {
            if (name != null && _schemaSet.Add(name)) _schemas.Add(Intern(name));
        }

        /// <summary>Adds an object with its database object id.</summary>
        public void AddObject(int id, string schema, string name, ObjectKinds kind, int synonymTargetId = -1, DateTime? modifyDateUtc = null, string? parentName = null)
        {
            // Database DDL triggers have the empty schema, which is not a real schema and stays out of the schema list.
            if (!(kind == ObjectKinds.Trigger && schema.Length == 0)) AddSchema(schema);
            _objects.Add(new ObjRec { Id = id, Schema = Intern(schema), Name = Intern(name), Kind = (ushort)kind, Syn = synonymTargetId, Parent = parentName == null ? -1 : Intern(parentName) });
            _modify.Add(modifyDateUtc.HasValue ? modifyDateUtc.Value.Ticks : 0);
        }

        /// <summary>Adds a column; <paramref name="typeName"/> is already in catalog format (see <see cref="TypeNames"/>).</summary>
        public void AddColumn(int objectId, string name, string typeName, int ordinal, ColumnFlags flags = ColumnFlags.None)
        {
            _cols.Add(new KeyValuePair<int, ColRec>(objectId, new ColRec { Name = Intern(name), Type = Intern(typeName), Ordinal = ordinal, Flags = (ushort)flags }));
        }

        /// <summary>Adds a column from raw sys.columns facts; the builder formats the type name.</summary>
        public void AddColumn(int objectId, string name, string baseType, int maxLengthBytes, int precision, int scale, int ordinal, ColumnFlags flags = ColumnFlags.None)
            => AddColumn(objectId, name, TypeNames.Format(baseType, maxLengthBytes, precision, scale), ordinal, flags);

        /// <summary>Adds a parameter; <paramref name="typeName"/> is already in catalog format.</summary>
        public void AddParameter(int objectId, string name, string typeName, int ordinal, bool isOutput = false, bool hasDefault = false)
        {
            byte bits = (byte)((isOutput ? 1 : 0) | (hasDefault ? 2 : 0));
            _pars.Add(new KeyValuePair<int, ParRec>(objectId, new ParRec { Name = Intern(name), Type = Intern(typeName), Ordinal = ordinal, Bits = bits }));
        }

        /// <summary>Adds a foreign key.</summary>
        public void AddForeignKey(string name, int fromObjectId, IReadOnlyList<string> fromColumns, int toObjectId, IReadOnlyList<string> toColumns)
        {
            var r = new FkRec { Name = Intern(name), From = fromObjectId, To = toObjectId, FromStart = _fkCols.Count, FromCount = fromColumns.Count };
            foreach (var c in fromColumns) _fkCols.Add(Intern(c));
            r.ToStart = _fkCols.Count;
            r.ToCount = toColumns.Count;
            foreach (var c in toColumns) _fkCols.Add(Intern(c));
            _fks.Add(r);
        }

        /// <summary>Builds the immutable snapshot. The builder stays usable.</summary>
        public SchemaSnapshot Build()
        {
            int n = _objects.Count;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                var x = _objects[a]; var y = _objects[b];
                int c = SchemaSnapshot.Compare(_strings[x.Schema], _strings[x.Name], _strings[y.Schema], _strings[y.Name]);
                return c != 0 ? c : a.CompareTo(b);
            });

            var d = new SnapshotData();
            d.Objects = new ObjRec[n];
            var indexById = new Dictionary<int, int>(n);
            long maxModify = 0;
            for (int i = 0; i < n; i++)
            {
                d.Objects[i] = _objects[order[i]];
                indexById[d.Objects[i].Id] = i;
                if (_modify[order[i]] > maxModify) maxModify = _modify[order[i]];
            }

            d.ColStart = new int[n + 1];
            d.Cols = Group(_cols, indexById, d.ColStart, (a, b) => a.Ordinal.CompareTo(b.Ordinal));
            d.ParStart = new int[n + 1];
            d.Pars = Group(_pars, indexById, d.ParStart, (a, b) => a.Ordinal.CompareTo(b.Ordinal));

            d.Fks = _fks.ToArray();
            d.FkCols = _fkCols.ToArray();
            d.Databases = _databases.ToArray();
            d.Schemas = _schemas.ToArray();
            d.DbName = Intern(_databaseName);
            d.DefaultSchema = Intern(_defaultSchema);
            d.ServerName = Intern(_server.ServerName);
            d.ServerMajor = _server.MajorVersion;
            d.ServerEdition = _server.EngineEdition;
            d.Pool = _strings.ToArray();
            d.Stamp = new ChangeStamp(maxModify, n, d.Cols.Length);
            return new SchemaSnapshot(d);
        }

        private static T[] Group<T>(List<KeyValuePair<int, T>> items, Dictionary<int, int> indexById, int[] start, Comparison<T> byOrdinal)
        {
            int n = start.Length - 1;
            var idx = new int[items.Count];
            int kept = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (indexById.TryGetValue(items[i].Key, out int o)) { idx[i] = o; start[o + 1]++; kept++; }
                else idx[i] = -1;
            }
            for (int i = 1; i <= n; i++) start[i] += start[i - 1];
            var result = new T[kept];
            var fill = new int[n];
            for (int i = 0; i < items.Count; i++)
            {
                int o = idx[i];
                if (o >= 0) result[start[o] + fill[o]++] = items[i].Value;
            }
            for (int o = 0; o < n; o++)
            {
                int s = start[o], c = start[o + 1] - s;
                if (c < 2) continue;
                bool sorted = true;
                for (int i = s + 1; i < s + c && sorted; i++) sorted = byOrdinal(result[i - 1], result[i]) <= 0;
                if (!sorted) Array.Sort(result, s, c, Comparer<T>.Create(byOrdinal));
            }
            return result;
        }

        private int Intern(string s)
        {
            s = s ?? string.Empty;
            if (_pool.TryGetValue(s, out int i)) return i;
            i = _strings.Count;
            _strings.Add(s);
            _pool.Add(s, i);
            return i;
        }
    }
}
