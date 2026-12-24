using System;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Synthetic 100k-column catalog (2000 tables x 50 columns, 19 schemas s00..s18, tables T0000..T1999).</summary>
    public static class MetadataData
    {
        private static readonly string[] Types = { "int", "nvarchar(50)", "datetime2(7)", "money", "bit", "uniqueidentifier", "decimal(10,2)", "nvarchar(max)" };

        public static SnapshotBuilder Feed(int tables, int cols)
        {
            var b = new SnapshotBuilder("Synthetic");
            b.AddDatabase("master");
            var when = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int t = 0; t < tables; t++)
            {
                int id = 1000 + t;
                b.AddObject(id, "s" + (t % 19).ToString("D2"), "T" + t.ToString("D4"), ObjectKinds.Table, -1, when.AddMinutes(t));
                for (int c = 0; c < cols; c++)
                    b.AddColumn(id, "Col" + (c * 7 % 211), Types[(t + c) % Types.Length], c, c == 0 ? ColumnFlags.PrimaryKey : ColumnFlags.Nullable);
            }
            return b;
        }
    }
}
