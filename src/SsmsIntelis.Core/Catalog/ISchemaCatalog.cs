using System.Collections.Generic;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>Immutable, thread-safe view of the current database's schema.</summary>
    public interface ISchemaCatalog
    {
        /// <summary>Current database name.</summary>
        string DatabaseName { get; }

        /// <summary>Default schema, for example "dbo".</summary>
        string DefaultSchema { get; }

        /// <summary>Server-level databases, including <see cref="DatabaseName"/>.</summary>
        IReadOnlyList<string> Databases { get; }

        /// <summary>Schema names.</summary>
        IReadOnlyList<string> Schemas { get; }

        /// <summary>User objects of the current database.</summary>
        IReadOnlyList<CatalogObject> Objects { get; }

        /// <summary>Finds an object (OrdinalIgnoreCase); a null schema tries the default schema, then "dbo".</summary>
        /// <param name="schemaOrNull">Schema or null.</param>
        /// <param name="name">Object name.</param>
        /// <param name="obj">The object when found.</param>
        bool TryGetObject(string? schemaOrNull, string name, out CatalogObject obj);

        /// <summary>Columns of tables, views, table functions and table types; synonyms resolve to their target; else empty.</summary>
        /// <param name="objectId">Object id.</param>
        IReadOnlyList<CatalogColumn> GetColumns(int objectId);

        /// <summary>Parameters of procedures and functions ordered by ordinal.</summary>
        /// <param name="objectId">Object id.</param>
        IReadOnlyList<CatalogParameter> GetParameters(int objectId);

        /// <summary>Foreign keys where the object is the referencing or referenced side.</summary>
        /// <param name="objectId">Object id.</param>
        IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId);
    }
}
