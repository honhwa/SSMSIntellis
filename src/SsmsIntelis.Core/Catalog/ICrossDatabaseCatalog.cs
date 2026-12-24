namespace SsmsIntelis.Core.Catalog
{
    /// <summary>Access to the schema snapshots of other databases on the same server (cross-database names, D-028).</summary>
    public interface ICrossDatabaseCatalog
    {
        /// <summary>
        /// Non-blocking, no I/O, thread-safe. Returns true only when a snapshot for that database is ready.
        /// May enqueue a background load as a side effect. Never throws.
        /// </summary>
        /// <param name="databaseName">Database name.</param>
        /// <param name="catalog">The snapshot when ready.</param>
        bool TryGetDatabase(string databaseName, out ISchemaCatalog catalog);
    }
}
