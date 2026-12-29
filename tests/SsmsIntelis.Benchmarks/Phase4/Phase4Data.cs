using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Metadata.Service;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.TestKit;

namespace SsmsIntelis.Benchmarks.Phase4
{
    /// <summary>Shared Phase 4 workloads: 1,000 snippets, a 1,000-column table, and a real CrossDatabaseCatalog over a fake gateway.</summary>
    public static class Phase4Data
    {
        public const int WideColumns = 1000;
        public const string BigDb = "Big";

        // ---- snippets ----

        /// <summary>The 1,000-snippet file (Data/snippets1000.json) or, when missing, the same text generated.</summary>
        public static string SnippetsJson()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Data", "snippets1000.json");
            return File.Exists(path) ? File.ReadAllText(path) : GenerateSnippets(1000);
        }

        /// <summary>Deterministic JSON array of <paramref name="n"/> snippets (name, description, multi-line body with placeholders).</summary>
        public static string GenerateSnippets(int n)
        {
            string[] stems = { "sel", "ins", "upd", "del", "cte", "tmp", "idx", "crt", "drp", "alt", "mrg", "prc", "fnc", "trg", "vw", "cur", "tran", "try", "loop", "pvt" };
            string[] bodies =
            {
                "SELECT $CURSOR$\nFROM $table:dbo.T$ AS t\nWHERE t.$col:Id$ = $value:0$",
                "INSERT INTO $table:dbo.T$ ($cols:Id$)\nVALUES ($vals:0$)$CURSOR$",
                "UPDATE $table:dbo.T$\nSET $col:Id$ = $value:0$\nWHERE $cond:1 = 1$$CURSOR$",
                "WITH $name:cte$ AS\n(\n\tSELECT $CURSOR$\n\tFROM $table:dbo.T$\n)\nSELECT * FROM $name:cte$",
                "BEGIN TRY\n\t$CURSOR$\nEND TRY\nBEGIN CATCH\n\tTHROW;\nEND CATCH",
            };
            var sb = new StringBuilder(n * 160);
            sb.Append('[');
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(",\n");
                string name = stems[i % stems.Length] + (i / stems.Length).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
                sb.Append("  { \"name\": \"").Append(name).Append("\", \"description\": \"Snippet ").Append(i).Append(" (").Append(stems[i % stems.Length]).Append(")\", \"body\": \"");
                Escape(sb, bodies[i % bodies.Length]);
                sb.Append("\" }");
            }

            sb.Append("\n]\n");
            return sb.ToString();
        }

        private static void Escape(StringBuilder sb, string s)
        {
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    default: sb.Append(c); break;
                }
            }
        }

        // ---- 1,000-column table ----

        /// <summary>Database "Wide" with dbo.Wide: 1,000 columns (identity PK first; every 50th computed, every 97th rowversion, rest mixed types).</summary>
        public static InMemorySchemaCatalog Wide(out int insertable)
        {
            string[] types = { "int", "nvarchar(50)", "datetime2(7)", "money", "bit", "uniqueidentifier", "decimal(10,2)", "varchar(20)", "varbinary(max)", "xml" };
            var cat = new InMemorySchemaCatalog("Wide", "dbo");
            int id = cat.AddObject("dbo", "Wide", ObjectKinds.Table);
            insertable = 0;
            for (int c = 0; c < WideColumns; c++)
            {
                ColumnFlags f = ColumnFlags.Nullable;
                if (c == 0) f = ColumnFlags.Identity | ColumnFlags.PrimaryKey;
                else if (c % 50 == 0) f |= ColumnFlags.Computed;
                else if (c % 97 == 0) f |= ColumnFlags.RowVersion;
                if ((f & (ColumnFlags.Identity | ColumnFlags.Computed | ColumnFlags.RowVersion)) == 0) insertable++;
                cat.AddColumn(id, "Column" + c.ToString("D4", System.Globalization.CultureInfo.InvariantCulture), types[c % types.Length], f);
            }

            return cat;
        }

        // ---- cross-database ----

        /// <summary>The 100k-column synthetic snapshot (2000 tables x 50 columns; s03.T0421 exists).</summary>
        public static SchemaSnapshot BigSnapshot() => MetadataData.Feed(2000, 50).Build();

        /// <summary>
        /// A real <see cref="CrossDatabaseCatalog"/> (via <see cref="ConnectionTracker"/>) over <paramref name="current"/>, with
        /// <paramref name="other"/> as an already loaded referenced database (the ready path).
        /// </summary>
        public static ISchemaCatalog Wrap(InMemorySchemaCatalog current, ISchemaCatalog other, string otherName)
        {
            current.AddDatabase(otherName);
            var gw = new FakeGateway();
            gw.Set(new ConnectionKey("srv", current.DatabaseName, "windows:bench"), current);
            gw.Set(new ConnectionKey("srv", otherName, "windows:bench"), other);
            var tracker = new ConnectionTracker(gw, null, a => a(), (f, k) => (ct => Task.FromResult<DbConnection>(null)));
            Keep.Add(tracker);
            tracker.OnFacts(new ConnectionFacts
            {
                FrameId = "f1", Server = "srv", Database = current.DatabaseName, AuthKind = AuthKind.Windows,
                UserName = "bench", IsConnected = true, Source = FactSource.EditorEvent,
            });
            ISchemaCatalog wrapped = tracker.CatalogFor("f1");
            if (!(wrapped is CrossDatabaseCatalog)) throw new InvalidOperationException("tracker did not produce a CrossDatabaseCatalog");
            return wrapped;
        }

        private static readonly List<ConnectionTracker> Keep = new List<ConnectionTracker>();

        private sealed class FakeGateway : IMetadataGateway
        {
            private readonly Dictionary<ConnectionKey, ISchemaCatalog> _map = new Dictionary<ConnectionKey, ISchemaCatalog>();
            public void Set(ConnectionKey k, ISchemaCatalog c) { _map[k] = c; }
            public ISchemaCatalog TryGetCatalog(ConnectionKey key) { _map.TryGetValue(key, out ISchemaCatalog c); return c; }
            public bool HasState(ConnectionKey key) => true;
            public void Activate(ConnectionKey key, Func<CancellationToken, Task<DbConnection>> factory) { }
            public void Refresh(ConnectionKey key, bool force) { }
            public void Evict(ConnectionKey key) { }
            public void NotifyBatchExecuted(ConnectionKey key, string batchText) { }
            public bool PopupOpen { set { } }
            public event Action<ConnectionKey, SsmsIntelis.Metadata.Loading.LoadStatus> SnapshotChanged { add { } remove { } }
        }
    }
}
