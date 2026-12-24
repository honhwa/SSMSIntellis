using System;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Snapshot;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Snapshot
{
    public class SchemaSnapshotTests
    {
        private static SchemaSnapshot Sample()
        {
            var b = new SnapshotBuilder("Db");
            b.AddDatabase("master");
            b.SetServerInfo(new ServerInfo("srv", 16, 3));
            b.AddObject(10, "dbo", "Customers", ObjectKinds.Table, -1, new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
            b.AddObject(11, "dbo", "Orders", ObjectKinds.Table, -1, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
            b.AddObject(12, "Sales", "Orders", ObjectKinds.Table);
            b.AddObject(13, "dbo", "uspGet", ObjectKinds.Procedure);
            b.AddObject(14, "dbo", "Cust", ObjectKinds.Synonym, 10);
            b.AddObject(15, "dbo", "Gone", ObjectKinds.Synonym, 999);
            b.AddObject(16, "dbo", "A", ObjectKinds.Synonym, 17);
            b.AddObject(17, "dbo", "B", ObjectKinds.Synonym, 16);
            b.AddObject(18, "dbo", "we]ird name", ObjectKinds.Table);
            b.AddObject(19, "dbo", "Straße", ObjectKinds.Table);
            b.AddColumn(10, "Name", "nvarchar(50)", 1);
            b.AddColumn(10, "Id", "int", 0, ColumnFlags.PrimaryKey | ColumnFlags.Identity);
            b.AddColumn(11, "CustomerId", "int", 0);
            b.AddColumn(18, "a]b c", "int", 0);
            b.AddColumn(19, "Größe", "int", 0);
            b.AddParameter(13, "@b", "int", 1, true, false);
            b.AddParameter(13, "@a", "nvarchar(max)", 0, false, true);
            b.AddForeignKey("FK_O_C", 11, new[] { "CustomerId" }, 10, new[] { "Id" });
            b.AddForeignKey("FK_Self", 10, new[] { "Id" }, 10, new[] { "Id" });
            return b.Build();
        }

        [Fact]
        public void Header_members()
        {
            var s = Sample();
            Assert.Equal("Db", s.DatabaseName);
            Assert.Equal("dbo", s.DefaultSchema);
            Assert.Equal(new[] { "Db", "master" }, s.Databases.ToArray());
            Assert.Equal(new[] { "dbo", "Sales" }, s.Schemas.ToArray());
            Assert.Equal(10, s.Objects.Count);
            Assert.Equal("srv", s.Server.ServerName);
            Assert.Equal(new ChangeStamp(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc).Ticks, 10, 5), s.Stamp);
        }

        [Fact]
        public void Objects_sorted_by_schema_then_name_ignoring_case()
        {
            var keys = Sample().Objects.Select(o => o.Schema + "." + o.Name).ToArray();
            var sorted = keys.OrderBy(k => k.Substring(0, k.IndexOf('.')), StringComparer.OrdinalIgnoreCase)
                             .ThenBy(k => k.Substring(k.IndexOf('.') + 1), StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.Equal(sorted, keys);
        }

        [Theory]
        [InlineData("dbo", "customers", 10)]
        [InlineData("DBO", "CUSTOMERS", 10)]
        [InlineData("sales", "orders", 12)]
        [InlineData("dbo", "we]ird name", 18)]
        [InlineData("dbo", "STRASSE", -1)]
        [InlineData("dbo", "straße", 19)]
        [InlineData(null, "Orders", 11)]
        [InlineData("nope", "Orders", -1)]
        [InlineData("dbo", "missing", -1)]
        public void TryGetObject(string schema, string name, int expectedId)
        {
            bool ok = Sample().TryGetObject(schema, name, out var o);
            Assert.Equal(expectedId >= 0, ok);
            if (ok) Assert.Equal(expectedId, o.Id);
        }

        [Fact]
        public void Default_schema_then_dbo_fallback()
        {
            var b = new SnapshotBuilder("Db");
            b.SetDefaultSchema("Sales");
            b.AddObject(1, "dbo", "OnlyDbo", ObjectKinds.Table);
            b.AddObject(2, "Sales", "Both", ObjectKinds.Table);
            b.AddObject(3, "dbo", "Both", ObjectKinds.Table);
            var s = b.Build();
            Assert.True(s.TryGetObject(null, "Both", out var o)); Assert.Equal(2, o.Id);
            Assert.True(s.TryGetObject(null, "onlydbo", out o)); Assert.Equal(1, o.Id);
            Assert.False(s.TryGetObject(null, "nothing", out _));
            Assert.False(s.TryGetObject("dbo", null, out _));
        }

        [Fact]
        public void Columns_ordered_by_ordinal_and_cached()
        {
            var s = Sample();
            var cols = s.GetColumns(10);
            Assert.Equal(new[] { "Id", "Name" }, cols.Select(c => c.Name).ToArray());
            Assert.Equal(ColumnFlags.PrimaryKey | ColumnFlags.Identity, cols[0].Flags);
            Assert.Equal("nvarchar(50)", cols[1].TypeName);
            Assert.Same(cols, s.GetColumns(10));
            Assert.Equal("a]b c", s.GetColumns(18)[0].Name);
            Assert.Equal("Größe", s.GetColumns(19)[0].Name);
            Assert.False(cols is CatalogColumn[]);
        }

        [Fact]
        public void Empty_results_are_shared_static()
        {
            var s = Sample();
            Assert.Empty(s.GetColumns(13));
            Assert.Same(s.GetColumns(13), s.GetColumns(12));
            Assert.Same(s.GetColumns(13), s.GetColumns(-5));
            Assert.Same(s.GetParameters(10), s.GetParameters(404));
            Assert.Same(s.GetForeignKeys(12), s.GetForeignKeys(404));
        }

        [Fact]
        public void Parameters_ordered_by_ordinal()
        {
            var p = Sample().GetParameters(13);
            Assert.Equal(new[] { "@a", "@b" }, p.Select(x => x.Name).ToArray());
            Assert.True(p[0].HasDefault); Assert.False(p[0].IsOutput);
            Assert.True(p[1].IsOutput); Assert.False(p[1].HasDefault);
            Assert.Equal("nvarchar(max)", p[0].TypeName);
        }

        [Fact]
        public void Synonym_resolves_to_target_columns()
        {
            var s = Sample();
            Assert.Equal(new[] { "Id", "Name" }, s.GetColumns(14).Select(c => c.Name).ToArray());
            Assert.Empty(s.GetColumns(15));
        }

        [Fact]
        public void Synonym_cycle_is_empty()
        {
            var s = Sample();
            Assert.Empty(s.GetColumns(16));
            Assert.Empty(s.GetColumns(17));
            Assert.Empty(s.GetParameters(16));
        }

        [Fact]
        public void ForeignKeys_in_both_directions()
        {
            var s = Sample();
            Assert.Equal(new[] { "FK_O_C" }, s.GetForeignKeys(11).Select(f => f.Name).ToArray());
            Assert.Equal(new[] { "FK_O_C", "FK_Self" }, s.GetForeignKeys(10).Select(f => f.Name).ToArray());
            var fk = s.GetForeignKeys(11)[0];
            Assert.Equal(11, fk.FromObjectId); Assert.Equal(10, fk.ToObjectId);
            Assert.Equal(new[] { "CustomerId" }, fk.FromColumns.ToArray());
            Assert.Equal(new[] { "Id" }, fk.ToColumns.ToArray());
            Assert.Same(fk, s.GetForeignKeys(10)[0]);
        }

        [Fact]
        public void Empty_catalog()
        {
            var s = new SnapshotBuilder("E").Build();
            Assert.Empty(s.Objects);
            Assert.Equal(new[] { "E" }, s.Databases.ToArray());
            Assert.Empty(s.Schemas);
            Assert.False(s.TryGetObject(null, "x", out _));
            Assert.Empty(s.GetColumns(1));
            Assert.Empty(s.GetParameters(1));
            Assert.Empty(s.GetForeignKeys(1));
            Assert.Equal(new ChangeStamp(0, 0, 0), s.Stamp);
        }

        [Fact]
        public void Strings_are_pooled()
        {
            var s = Sample();
            var b = new SnapshotBuilder("Db");
            b.AddObject(1, "dbo", "T1", ObjectKinds.Table); b.AddObject(2, "dbo", "T2", ObjectKinds.Table);
            b.AddColumn(1, "Id", "int", 0); b.AddColumn(2, "Id", "int", 0);
            var p = b.Build();
            Assert.Same(p.GetColumns(1)[0].Name, p.GetColumns(2)[0].Name);
            Assert.Same(p.GetColumns(1)[0].TypeName, p.GetColumns(2)[0].TypeName);
            Assert.NotNull(s);
        }

        [Theory]
        [InlineData("nvarchar", 100, 0, 0, "nvarchar(50)")]
        [InlineData("NVARCHAR", -1, 0, 0, "nvarchar(max)")]
        [InlineData("varchar", 30, 0, 0, "varchar(30)")]
        [InlineData("varbinary", -1, 0, 0, "varbinary(max)")]
        [InlineData("decimal", 9, 10, 2, "decimal(10,2)")]
        [InlineData("datetime2", 8, 27, 7, "datetime2(7)")]
        [InlineData("Int", 4, 10, 0, "int")]
        public void TypeNames_format(string t, int len, int p, int sc, string expected)
            => Assert.Equal(expected, TypeNames.Format(t, len, p, sc));

        [Fact]
        public void Raw_AddColumn_formats_type()
        {
            var b = new SnapshotBuilder("Db");
            b.AddObject(1, "dbo", "T", ObjectKinds.Table);
            b.AddColumn(1, "c", "NVarChar", -1, 0, 0, 0);
            Assert.Equal("nvarchar(max)", b.Build().GetColumns(1)[0].TypeName);
        }
    }
}
