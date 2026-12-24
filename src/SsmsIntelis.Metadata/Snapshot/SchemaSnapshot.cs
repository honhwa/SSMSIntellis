using System;
using System.Collections.Generic;
using System.Threading;
using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Immutable, thread-safe catalog of one database. Created by <see cref="SnapshotBuilder"/> or the disk cache.</summary>
    public sealed class SchemaSnapshot : ISchemaCatalog
    {
        private const int MaxSynonymHops = 8;

        private readonly SnapshotData _d;
        private readonly CatalogObject[] _objects;
        private readonly IReadOnlyList<CatalogObject> _objectsView;
        private readonly Dictionary<int, int> _indexById;
        private readonly int[] _fkStart;
        private readonly int[] _fkItems;
        private readonly CatalogForeignKey?[] _fkCache;
        private readonly IReadOnlyList<CatalogColumn>?[] _colViews;
        private readonly IReadOnlyList<CatalogParameter>?[] _parViews;
        private readonly IReadOnlyList<CatalogForeignKey>?[] _fkViews;

        internal SchemaSnapshot(SnapshotData d)
        {
            _d = d;
            var pool = d.Pool;
            int n = d.Objects.Length;
            _objects = new CatalogObject[n];
            _indexById = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++)
            {
                var o = d.Objects[i];
                _objects[i] = new CatalogObject(o.Id, pool[o.Schema], pool[o.Name], (ObjectKinds)o.Kind, o.Syn, o.Parent < 0 ? null : pool[o.Parent]);
                _indexById[o.Id] = i;
            }
            _objectsView = new ArrayView<CatalogObject>(_objects);
            DatabaseName = pool[d.DbName];
            DefaultSchema = pool[d.DefaultSchema];
            Databases = ToStrings(pool, d.Databases);
            Schemas = ToStrings(pool, d.Schemas);
            Server = new ServerInfo(pool[d.ServerName], d.ServerMajor, d.ServerEdition);
            Stamp = d.Stamp;

            // FK adjacency (CSR): an FK is listed under both its From and To object (once when equal), in insertion order.
            var counts = new int[n + 1];
            for (int f = 0; f < d.Fks.Length; f++)
            {
                int a = Index(d.Fks[f].From), b = Index(d.Fks[f].To);
                if (a >= 0) counts[a + 1]++;
                if (b >= 0 && b != a) counts[b + 1]++;
            }
            for (int i = 1; i <= n; i++) counts[i] += counts[i - 1];
            _fkStart = (int[])counts.Clone();
            _fkItems = new int[counts[n]];
            var fill = new int[n];
            for (int f = 0; f < d.Fks.Length; f++)
            {
                int a = Index(d.Fks[f].From), b = Index(d.Fks[f].To);
                if (a >= 0) _fkItems[_fkStart[a] + fill[a]++] = f;
                if (b >= 0 && b != a) _fkItems[_fkStart[b] + fill[b]++] = f;
            }
            _fkCache = new CatalogForeignKey?[d.Fks.Length];
            _colViews = new IReadOnlyList<CatalogColumn>?[n];
            _parViews = new IReadOnlyList<CatalogParameter>?[n];
            _fkViews = new IReadOnlyList<CatalogForeignKey>?[n];
        }

        /// <inheritdoc />
        public string DatabaseName { get; }

        /// <inheritdoc />
        public string DefaultSchema { get; }

        /// <inheritdoc />
        public IReadOnlyList<string> Databases { get; }

        /// <inheritdoc />
        public IReadOnlyList<string> Schemas { get; }

        /// <inheritdoc />
        public IReadOnlyList<CatalogObject> Objects => _objectsView;

        /// <summary>Server facts recorded at load time.</summary>
        public ServerInfo Server { get; }

        /// <summary>Change fingerprint used by the refresh logic.</summary>
        public ChangeStamp Stamp { get; }

        internal SnapshotData Data => _d;

        /// <inheritdoc />
        public bool TryGetObject(string? schemaOrNull, string name, out CatalogObject obj)
        {
            if (name != null)
            {
                if (schemaOrNull != null) return Find(schemaOrNull, name, out obj);
                if (Find(DefaultSchema, name, out obj)) return true;
                if (Find("dbo", name, out obj)) return true;
            }
            obj = default(CatalogObject);
            return false;
        }

        /// <inheritdoc />
        public IReadOnlyList<CatalogColumn> GetColumns(int objectId)
        {
            int idx = Resolve(objectId);
            if (idx < 0) return ArrayView<CatalogColumn>.Empty;
            var view = Volatile.Read(ref _colViews[idx]);
            if (view != null) return view;
            int s = _d.ColStart[idx], e = _d.ColStart[idx + 1];
            if (e == s) view = ArrayView<CatalogColumn>.Empty;
            else
            {
                var arr = new CatalogColumn[e - s];
                for (int i = s; i < e; i++)
                {
                    var c = _d.Cols[i];
                    arr[i - s] = new CatalogColumn(_d.Pool[c.Name], _d.Pool[c.Type], c.Ordinal, (ColumnFlags)c.Flags);
                }
                view = new ArrayView<CatalogColumn>(arr);
            }
            return Interlocked.CompareExchange(ref _colViews[idx], view, null) ?? view;
        }

        /// <inheritdoc />
        public IReadOnlyList<CatalogParameter> GetParameters(int objectId)
        {
            int idx = Resolve(objectId);
            if (idx < 0) return ArrayView<CatalogParameter>.Empty;
            var view = Volatile.Read(ref _parViews[idx]);
            if (view != null) return view;
            int s = _d.ParStart[idx], e = _d.ParStart[idx + 1];
            if (e == s) view = ArrayView<CatalogParameter>.Empty;
            else
            {
                var arr = new CatalogParameter[e - s];
                for (int i = s; i < e; i++)
                {
                    var p = _d.Pars[i];
                    arr[i - s] = new CatalogParameter(_d.Pool[p.Name], _d.Pool[p.Type], p.Ordinal, (p.Bits & 1) != 0, (p.Bits & 2) != 0);
                }
                view = new ArrayView<CatalogParameter>(arr);
            }
            return Interlocked.CompareExchange(ref _parViews[idx], view, null) ?? view;
        }

        /// <inheritdoc />
        public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId)
        {
            int idx = Index(objectId);
            if (idx < 0) return ArrayView<CatalogForeignKey>.Empty;
            var view = Volatile.Read(ref _fkViews[idx]);
            if (view != null) return view;
            int s = _fkStart[idx], e = _fkStart[idx + 1];
            if (e == s) view = ArrayView<CatalogForeignKey>.Empty;
            else
            {
                var arr = new CatalogForeignKey[e - s];
                for (int i = s; i < e; i++) arr[i - s] = GetFk(_fkItems[i]);
                view = new ArrayView<CatalogForeignKey>(arr);
            }
            return Interlocked.CompareExchange(ref _fkViews[idx], view, null) ?? view;
        }

        private CatalogForeignKey GetFk(int f)
        {
            var existing = Volatile.Read(ref _fkCache[f]);
            if (existing != null) return existing;
            var r = _d.Fks[f];
            var from = new string[r.FromCount];
            var to = new string[r.ToCount];
            for (int i = 0; i < from.Length; i++) from[i] = _d.Pool[_d.FkCols[r.FromStart + i]];
            for (int i = 0; i < to.Length; i++) to[i] = _d.Pool[_d.FkCols[r.ToStart + i]];
            var fk = new CatalogForeignKey(_d.Pool[r.Name], r.From, r.To, new ArrayView<string>(from), new ArrayView<string>(to));
            return Interlocked.CompareExchange(ref _fkCache[f], fk, null) ?? fk;
        }

        private int Index(int objectId) => _indexById.TryGetValue(objectId, out int i) ? i : -1;

        /// <summary>Follows synonyms (hop-limited, so cycles end empty) to the object index that owns the columns/parameters.</summary>
        private int Resolve(int objectId)
        {
            for (int hop = 0; hop < MaxSynonymHops; hop++)
            {
                int idx = Index(objectId);
                if (idx < 0) return -1;
                if (_d.Objects[idx].Kind != (ushort)ObjectKinds.Synonym) return idx;
                objectId = _d.Objects[idx].Syn;
            }
            return -1;
        }

        private bool Find(string schema, string name, out CatalogObject obj)
        {
            int lo = 0, hi = _objects.Length - 1;
            while (lo <= hi)
            {
                int mid = (int)(((uint)lo + (uint)hi) >> 1);
                int c = Compare(_objects[mid].Schema, _objects[mid].Name, schema, name);
                if (c == 0)
                {
                    if (_objects[mid].Kind == ObjectKinds.Trigger) break; // triggers are listed, never resolved as relations
                    obj = _objects[mid];
                    return true;
                }
                if (c < 0) lo = mid + 1; else hi = mid - 1;
            }
            obj = default(CatalogObject);
            return false;
        }

        internal static int Compare(string s1, string n1, string s2, string n2)
        {
            int c = string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : string.Compare(n1, n2, StringComparison.OrdinalIgnoreCase);
        }

        private static IReadOnlyList<string> ToStrings(string[] pool, int[] idx)
        {
            var a = new string[idx.Length];
            for (int i = 0; i < a.Length; i++) a[i] = pool[idx[i]];
            return new ArrayView<string>(a);
        }
    }
}
