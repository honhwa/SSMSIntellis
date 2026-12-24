using System;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Reads <see cref="ServerCapabilities"/> once per server; the result is cached by data source.</summary>
    public static class ServerInfoProbe
    {
        private static readonly ConcurrentDictionary<string, ServerCapabilities> Cache =
            new ConcurrentDictionary<string, ServerCapabilities>(StringComparer.OrdinalIgnoreCase);

        internal const string Sql =
            "SET NOCOUNT ON; SET LOCK_TIMEOUT 2000; " +
            "SELECT ISNULL(CONVERT(int, SERVERPROPERTY('ProductMajorVersion')), CONVERT(int, PARSENAME(CONVERT(nvarchar(32), SERVERPROPERTY('ProductVersion')), 4))), " +
            "CONVERT(int, SERVERPROPERTY('EngineEdition')), " +
            "CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), " +
            "CASE WHEN COL_LENGTH('sys.columns', 'is_hidden') IS NULL THEN 0 ELSE 1 END, " +
            "CASE WHEN COL_LENGTH('sys.columns', 'generated_always_type') IS NULL THEN 0 ELSE 1 END, " +
            "CASE WHEN COL_LENGTH('sys.columns', 'graph_type') IS NULL THEN 0 ELSE 1 END";

        /// <summary>Returns the cached capabilities for the connection's server, probing on first use. The connection must be open.</summary>
        public static async Task<ServerCapabilities> GetAsync(DbConnection connection, CancellationToken ct)
        {
            string key = connection.DataSource ?? string.Empty;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var caps = await ProbeAsync(connection, ct).ConfigureAwait(false);
            Cache[key] = caps;
            return caps;
        }

        /// <summary>Forgets cached capabilities (tests, reconnect to an upgraded server).</summary>
        public static void ClearCache() => Cache.Clear();

        /// <summary>Probes without touching the cache.</summary>
        public static async Task<ServerCapabilities> ProbeAsync(DbConnection connection, CancellationToken ct)
        {
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = Sql;
                cmd.CommandTimeout = 30;
                using (var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    if (!await r.ReadAsync(ct).ConfigureAwait(false)) throw new InvalidOperationException("Server probe returned no row.");
                    int major = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                    int edition = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                    string upd = r.IsDBNull(2) ? string.Empty : r.GetString(2);
                    return new ServerCapabilities(major, edition,
                        string.Equals(upd, "READ_ONLY", StringComparison.OrdinalIgnoreCase),
                        Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture) == 1,
                        Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture) == 1,
                        Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture) == 1);
                }
            }
        }
    }
}
