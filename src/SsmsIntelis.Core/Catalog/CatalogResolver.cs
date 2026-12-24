using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>
    /// Resolves (possibly cross-database) object names to the owning catalog and object (phase4.md section 2, D-028).
    /// One value per request: <see cref="ICrossDatabaseCatalog.TryGetDatabase"/> is called at most once per database name
    /// (the answer, ready or not, is remembered). A mutable struct so the common single-database path allocates nothing.
    /// </summary>
    internal struct CatalogResolver
    {
        private readonly ISchemaCatalog? _current;
        private readonly ICrossDatabaseCatalog? _cross;
        private List<Entry>? _cache;

        public CatalogResolver(ISchemaCatalog? current, ICrossDatabaseCatalog? cross)
        {
            _current = current;
            _cross = cross;
            _cache = null;
        }

        /// <summary>True when cross-database access is on and available.</summary>
        public bool CrossEnabled => _cross != null && _current != null;

        /// <summary>True when the name is a server database other than the current one (and cross-database is on).</summary>
        public bool IsOtherDatabase(string name)
        {
            if (_cross == null || _current == null || name.Length == 0) return false;
            if (string.Equals(name, _current.DatabaseName, StringComparison.OrdinalIgnoreCase)) return false;
            IReadOnlyList<string> dbs = _current.Databases;
            for (int i = 0; i < dbs.Count; i++)
            {
                if (string.Equals(dbs[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        /// <summary>The current catalog for the current database name, else the other database's snapshot when ready.</summary>
        public bool TryGetDatabase(string name, out ISchemaCatalog catalog)
        {
            catalog = null!;
            if (_current == null) return false;
            if (string.Equals(name, _current.DatabaseName, StringComparison.OrdinalIgnoreCase))
            {
                catalog = _current;
                return true;
            }

            if (_cross == null) return false;
            if (_cache != null)
            {
                for (int i = 0; i < _cache.Count; i++)
                {
                    if (string.Equals(_cache[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        catalog = _cache[i].Catalog!;
                        return _cache[i].Catalog != null;
                    }
                }
            }

            ISchemaCatalog? found = null;
            try
            {
                if (_cross.TryGetDatabase(name, out ISchemaCatalog c)) found = c;
            }
            catch (Exception)
            {
                found = null;
            }

            (_cache ??= new List<Entry>(2)).Add(new Entry { Name = name, Catalog = found });
            if (found == null) return false;
            catalog = found;
            return true;
        }

        /// <summary>
        /// 1 part: current (default schema, then dbo). 2 parts: current schema.object. 3 parts: the database part names the current
        /// database or another ready one ("db..obj" uses that database's default schema). 4 or more parts: false.
        /// </summary>
        public bool TryResolve(MultiPartName name, out ISchemaCatalog owner, out CatalogObject obj)
        {
            owner = null!;
            obj = default;
            if (_current == null) return false;
            IReadOnlyList<string> p = name.Parts;
            string? schema;
            string objName;
            ISchemaCatalog target = _current;
            switch (p.Count)
            {
                case 1:
                    schema = null;
                    objName = p[0];
                    break;
                case 2:
                    schema = p[0].Length == 0 ? null : p[0];
                    objName = p[1];
                    break;
                case 3:
                    if (p[0].Length == 0 || !TryGetDatabase(p[0], out target)) return false;
                    schema = p[1].Length == 0 ? null : p[1];
                    objName = p[2];
                    break;
                default:
                    return false;
            }

            if (objName.Length == 0) return false;
            if (!target.TryGetObject(schema, objName, out obj)) return false;
            owner = target;
            return true;
        }

        private struct Entry
        {
            public string Name;
            public ISchemaCatalog? Catalog;
        }
    }
}
