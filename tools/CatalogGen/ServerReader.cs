using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Reads one server (read-only queries, Windows authentication).</summary>
    internal static class ServerReader
    {
        public const string ObjectFilter =
            "o.is_ms_shipped = 1 AND s.name IN (N'sys', N'INFORMATION_SCHEMA') AND o.type IN ('V','P','X','IF','TF','FN','FS','FT','PC')";

        public static string BuildConnectionString(string server) =>
            "Data Source=" + server + ";Initial Catalog=master;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Application Name=SsmsIntelis.CatalogGen";

        public static async Task<ServerSnapshot> ReadAsync(string server, IReadOnlyList<FunctionInput> functions, CancellationToken ct)
        {
            using (var conn = new SqlConnection(BuildConnectionString(server)))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);

                string version;
                using (var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(32))", conn))
                {
                    version = (string)(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false))!;
                }

                var snap = new ServerSnapshot(server, version);

                foreach (FunctionInput f in functions)
                {
                    snap.Probes[f.Name] = await ProbeAsync(conn, f, ct).ConfigureAwait(false);
                }

                using (var cmd = new SqlCommand("SELECT name FROM sys.types WHERE is_user_defined = 0", conn))
                using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await r.ReadAsync(ct).ConfigureAwait(false))
                    {
                        snap.Types.Add(r.GetString(0));
                    }
                }

                using (var cmd = new SqlCommand(
                    "SELECT s.name, o.name, RTRIM(o.type) FROM sys.all_objects o JOIN sys.schemas s ON s.schema_id = o.schema_id WHERE " + ObjectFilter, conn))
                using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await r.ReadAsync(ct).ConfigureAwait(false))
                    {
                        snap.Objects.Add(new SysObject(r.GetString(0), r.GetString(1), r.GetString(2)));
                    }
                }

                using (var cmd = new SqlCommand(
                    "SELECT s.name, o.name, c.column_id, c.name, TYPE_NAME(c.user_type_id), c.max_length, c.precision, c.scale " +
                    "FROM sys.all_columns c JOIN sys.all_objects o ON o.object_id = c.object_id JOIN sys.schemas s ON s.schema_id = o.schema_id WHERE " + ObjectFilter, conn))
                using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await r.ReadAsync(ct).ConfigureAwait(false))
                    {
                        string type = TypeFormatter.Format(r.GetString(4), r.GetInt16(5), r.GetByte(6), r.GetByte(7));
                        snap.Columns.Add(new SysColumn(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetString(3), type));
                    }
                }

                using (var cmd = new SqlCommand(
                    "SELECT s.name, o.name, p.parameter_id, p.name, TYPE_NAME(p.user_type_id), p.max_length, p.precision, p.scale, p.is_output " +
                    "FROM sys.all_parameters p JOIN sys.all_objects o ON o.object_id = p.object_id JOIN sys.schemas s ON s.schema_id = o.schema_id " +
                    "WHERE p.parameter_id > 0 AND " + ObjectFilter, conn))
                using (SqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await r.ReadAsync(ct).ConfigureAwait(false))
                    {
                        string type = TypeFormatter.Format(r.GetString(4), r.GetInt16(5), r.GetByte(6), r.GetByte(7));
                        snap.Parameters.Add(new SysParam(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetString(3), type, r.GetBoolean(8)));
                    }
                }

                return snap;
            }
        }

        private static async Task<ProbeResult> ProbeAsync(SqlConnection conn, FunctionInput f, CancellationToken ct)
        {
            int? error = null;
            try
            {
                using (var cmd = new SqlCommand(ProbeClassifier.BuildBatch(f.Kind, f.Name), conn))
                {
                    await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
            catch (SqlException ex)
            {
                error = ex.Errors.Count > 0 ? ex.Errors[0].Number : ex.Number;
            }
            finally
            {
                using (var off = new SqlCommand("SET NOEXEC OFF;", conn))
                {
                    await off.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
                }
            }

            return ProbeClassifier.Classify(f.Kind, error);
        }
    }
}
