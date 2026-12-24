using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Outcome of a load.</summary>
    public enum LoadStatus
    {
        /// <summary>Every result set loaded.</summary>
        Complete,
        /// <summary>Required data loaded, an optional set failed.</summary>
        Partial,
        /// <summary>No snapshot produced.</summary>
        Failed,
    }

    /// <summary>Result of <see cref="MetadataLoader.LoadAsync(System.Data.Common.DbConnection, System.Threading.CancellationToken)"/>.</summary>
    public sealed class LoadResult
    {
        internal LoadResult(SchemaSnapshot? snapshot, LoadStatus status, string? error, ChangeStamp? serverStamp, TimeSpan elapsed)
        {
            Snapshot = snapshot; Status = status; ErrorOrNull = error; ServerStamp = serverStamp; Elapsed = elapsed;
        }

        /// <summary>The snapshot; null when <see cref="Status"/> is Failed.</summary>
        public SchemaSnapshot? Snapshot { get; }

        /// <summary>Outcome.</summary>
        public LoadStatus Status { get; }

        /// <summary>Error text (never contains secrets) or null.</summary>
        public string? ErrorOrNull { get; }

        /// <summary>Stamp read by the batch itself, when available.</summary>
        public ChangeStamp? ServerStamp { get; }

        /// <summary>Wall time of the load.</summary>
        public TimeSpan Elapsed { get; }
    }

    /// <summary>Loads one database's metadata in a single round trip (P-16, P-17, P-19). Run on a background thread only.</summary>
    public sealed class MetadataLoader
    {
        /// <summary>Optional log sink.</summary>
        public Action<string>? Log { get; set; }

        /// <summary>Test hook: result sets listed here raise a runtime error instead of being queried.</summary>
        internal ISet<string>? FaultSets { get; set; }

        /// <summary>Loads the connection's current database. Opens the connection if it is closed.</summary>
        public Task<LoadResult> LoadAsync(DbConnection connection, CancellationToken ct) => LoadAsync(connection, ct, parameterText: true);

        /// <summary>Loads the connection's current database; <paramref name="parameterText"/> false skips procedure header text (quick pass).</summary>
        public async Task<LoadResult> LoadAsync(DbConnection connection, CancellationToken ct, bool parameterText)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                ct.ThrowIfCancellationRequested();
                if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync(ct).ConfigureAwait(false);
                var caps = await ServerInfoProbe.GetAsync(connection, ct).ConfigureAwait(false);
                // Per-set timing (one log line per load; set names and milliseconds only).
                var timing = new System.Text.StringBuilder(160).Append("metadata-sets\tdb=").Append(connection.Database)
                    .Append("\tpass=").Append(parameterText ? "full" : "quick")
                    .Append("\tprobe=").Append(sw.ElapsedMilliseconds);
                long mark = sw.ElapsedMilliseconds;
                string sql = MetadataQueryBuilder.Build(caps, FaultSets, parameterText);
                var builder = new SnapshotBuilder(connection.Database);
                builder.SetServerInfo(new ServerInfo(connection.DataSource, caps.MajorVersion, caps.EngineEdition));
                ChangeStamp? stamp = null;
                bool partial = false;
                string? firstError = null;

                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = sql;
                    cmd.CommandTimeout = 120; // big databases on busy servers: a timed-out load restarts from zero, so allow a slow first load
                    using (ct.Register(() => { try { cmd.Cancel(); } catch (Exception) { } }))
                    using (var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        timing.Append("\texec=").Append(sw.ElapsedMilliseconds - mark);
                        mark = sw.ElapsedMilliseconds;
                        var pk = new HashSet<long>();
                        var names = MetadataQueryBuilder.SetNames;
                        for (int k = 0; k < names.Length; k++)
                        {
                            string name = names[k];
                            try
                            {
                                if (k > 0 && !r.NextResult()) throw new InvalidOperationException("Result set '" + name + "' is missing.");
                                ReadSet(name, r, builder, pk, ref stamp);
                                timing.Append('\t').Append(name).Append('=').Append(sw.ElapsedMilliseconds - mark);
                                mark = sw.ElapsedMilliseconds;
                            }
                            catch (Exception e) when (!ct.IsCancellationRequested && (e is DbException || e is InvalidOperationException))
                            {
                                Log?.Invoke("metadata set '" + name + "' failed: " + e.Message);
                                if (MetadataQueryBuilder.IsRequired(name)) return new LoadResult(null, LoadStatus.Failed, name + ": " + e.Message, null, sw.Elapsed);
                                partial = true;
                                firstError = firstError ?? name + ": " + e.Message;
                            }
                        }
                    }
                }
                ct.ThrowIfCancellationRequested();
                mark = sw.ElapsedMilliseconds;
                var snap = builder.Build();
                Log?.Invoke(timing.Append("\tbuild=").Append(sw.ElapsedMilliseconds - mark).ToString());
                // The batch stamp carries no column count; adopt the snapshot's so the two compare on modify date and object count.
                ChangeStamp? serverStamp = stamp.HasValue ? new ChangeStamp(stamp.Value.MaxModifyDateTicks, stamp.Value.ObjectCount, snap.Stamp.ColumnCount) : (ChangeStamp?)null;
                return new LoadResult(snap, partial ? LoadStatus.Partial : LoadStatus.Complete, firstError, serverStamp, sw.Elapsed);
            }
            catch (Exception e) when (ct.IsCancellationRequested || e is OperationCanceledException)
            {
                return new LoadResult(null, LoadStatus.Failed, "Cancelled.", null, sw.Elapsed);
            }
            catch (Exception e)
            {
                Log?.Invoke("metadata load failed: " + e.Message);
                return new LoadResult(null, LoadStatus.Failed, e.Message, null, sw.Elapsed);
            }
        }

        /// <summary>Runs only the cheap change-detector query; null on any error. The stamp's column count is <paramref name="knownColumnCount"/> (pass the snapshot's) because counting columns is too slow for a probe.</summary>
        public async Task<ChangeStamp?> ProbeStampAsync(DbConnection connection, CancellationToken ct, int knownColumnCount = 0)
        {
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync(ct).ConfigureAwait(false);
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = MetadataQueryBuilder.BuildStampQuery();
                    cmd.CommandTimeout = 30;
                    using (var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        if (!await r.ReadAsync(ct).ConfigureAwait(false)) return null;
                        return ReadStamp(r, knownColumnCount);
                    }
                }
            }
            catch (Exception e)
            {
                Log?.Invoke("stamp probe failed: " + e.Message);
                return null;
            }
        }

        private static ChangeStamp ReadStamp(DbDataReader r, int columns)
        {
            long ticks = r.IsDBNull(0) ? 0 : r.GetDateTime(0).Ticks;
            return new ChangeStamp(ticks, (int)r.GetInt64(1), columns);
        }

        internal static void ReadSet(string name, DbDataReader r, SnapshotBuilder b, HashSet<long> pk, ref ChangeStamp? stamp)
        {
            switch (name)
            {
                case "schemas":
                    while (r.Read())
                    {
                        b.AddSchema(r.GetString(0));
                        if (!r.IsDBNull(1)) b.SetDefaultSchema(r.GetString(1));
                    }
                    break;
                case "objects":
                    while (r.Read())
                    {
                        var kind = KindOf(r.GetString(3));
                        if (kind == ObjectKinds.None) continue;
                        b.AddObject(r.GetInt32(0), r.IsDBNull(1) ? "dbo" : r.GetString(1), r.GetString(2), kind, r.GetInt32(5),
                            r.IsDBNull(4) ? (DateTime?)null : r.GetDateTime(4));
                    }
                    break;
                case "primaryKeys":
                    while (r.Read()) pk.Add(((long)r.GetInt32(0) << 32) | (uint)r.GetInt32(1));
                    break;
                case "columns":
                    while (r.Read())
                    {
                        int obj = r.GetInt32(0), col = r.GetInt32(1);
                        var flags = (ColumnFlags)r.GetInt32(7);
                        if (pk.Contains(((long)obj << 32) | (uint)col)) flags |= ColumnFlags.PrimaryKey;
                        b.AddColumn(obj, r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6), col, flags);
                    }
                    break;
                case "parameters":
                    {
                        // Rows are buffered: the header (carried on parameter 1) must be parsed before sibling rows are added.
                        var rows = new List<(int Obj, string Name, string Type, int Ord, bool Out, bool Def)>();
                        var headers = new Dictionary<int, Dictionary<string, bool>>();
                        while (r.Read())
                        {
                            int obj = r.GetInt32(0);
                            string type = TypeNames.Format(r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5));
                            rows.Add((obj, r.GetString(1), type, r.GetInt32(6), r.GetInt32(7) != 0, r.GetInt32(8) != 0));
                            if (r.FieldCount > 9 && !r.IsDBNull(9))
                            {
                                var parsed = ParameterHeaderParser.Parse(r.GetString(9));
                                if (parsed != null) headers[obj] = parsed;
                            }
                        }
                        foreach (var p in rows)
                        {
                            bool def = p.Def;
                            if (!def && headers.TryGetValue(p.Obj, out var h) && h.TryGetValue(p.Name, out bool d)) def = d;
                            b.AddParameter(p.Obj, p.Name, p.Type, p.Ord, p.Out, def);
                        }
                    }
                    break;
                case "foreignKeys":
                    ReadForeignKeys(r, b);
                    break;
                case "databases":
                    while (r.Read())
                    {
                        if (ConnectionFilter.IsUsable(r.IsDBNull(1) ? string.Empty : r.GetString(1), !r.IsDBNull(2) && r.GetInt32(2) == 1))
                            b.AddDatabase(r.GetString(0));
                    }
                    break;
                case "triggers":
                    while (r.Read())
                    {
                        b.AddObject(r.GetInt32(0), r.IsDBNull(1) ? string.Empty : r.GetString(1), r.GetString(2), ObjectKinds.Trigger, -1,
                            r.FieldCount > 4 && !r.IsDBNull(4) ? r.GetDateTime(4) : (DateTime?)null, r.IsDBNull(3) ? null : r.GetString(3));
                    }
                    break;
                case "stamp":
                    if (r.Read()) stamp = ReadStamp(r, 0);
                    break;
            }
        }

        private static void ReadForeignKeys(DbDataReader r, SnapshotBuilder b)
        {
            int cur = int.MinValue, from = 0, to = 0;
            string fkName = string.Empty;
            var fromCols = new List<string>();
            var toCols = new List<string>();
            void Flush()
            {
                if (fromCols.Count > 0) b.AddForeignKey(fkName, from, fromCols.ToArray(), to, toCols.ToArray());
                fromCols.Clear(); toCols.Clear();
            }
            while (r.Read())
            {
                int id = r.GetInt32(0);
                if (id != cur) { Flush(); cur = id; fkName = r.GetString(1); from = r.GetInt32(2); to = r.GetInt32(3); }
                fromCols.Add(r.GetString(4));
                toCols.Add(r.GetString(5));
            }
            Flush();
        }

        private static ObjectKinds KindOf(string type)
        {
            switch (type)
            {
                case "U": return ObjectKinds.Table;
                case "V": return ObjectKinds.View;
                case "P": case "PC": return ObjectKinds.Procedure;
                case "FN": case "FS": return ObjectKinds.ScalarFunction;
                case "IF": case "TF": case "FT": return ObjectKinds.TableFunction;
                case "SN": return ObjectKinds.Synonym;
                case "TT": return ObjectKinds.TableType;
                case "SO": return ObjectKinds.Sequence;
                case "AF": return ObjectKinds.AggregateFunction;
                default: return ObjectKinds.None;
            }
        }
    }
}
