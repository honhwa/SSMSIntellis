using System;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Tests.Snapshot
{
    internal static class SyntheticCatalog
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
                b.AddObject(id, "s" + (t % 5), "Table_" + t, ObjectKinds.Table, -1, when.AddMinutes(t));
                for (int c = 0; c < cols; c++)
                    b.AddColumn(id, "Col" + (c * 7 % 211), Types[(t + c) % Types.Length], c, c == 0 ? ColumnFlags.PrimaryKey : ColumnFlags.Nullable);
            }
            return b;
        }

        public static SchemaSnapshot Build(int tables, int cols) => Feed(tables, cols).Build();
    }
}
