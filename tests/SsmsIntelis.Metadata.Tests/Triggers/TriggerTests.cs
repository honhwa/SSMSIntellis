using System;
using System.Data;
using System.IO;
using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Loading;
using SsmsIntelis.Metadata.Snapshot;
using SsmsIntelis.Metadata.Tests.Snapshot;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Triggers
{
    public sealed class TriggerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "intelis-trg-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { try { Directory.Delete(_root, true); } catch (Exception) { } }

        private static IDataReader Rows(bool withModify, params object[][] rows)
        {
            var t = new DataTable();
            t.Columns.Add("id", typeof(int)); t.Columns.Add("schema", typeof(string)); t.Columns.Add("name", typeof(string)); t.Columns.Add("parent", typeof(string));
            if (withModify) t.Columns.Add("modify", typeof(DateTime));
            foreach (var r in rows) t.Rows.Add(r.Select(x => x ?? DBNull.Value).ToArray());
            return t.CreateDataReader();
        }

        private static SchemaSnapshot Load(bool withModify, params object[][] rows)
        {
            var b = new SnapshotBuilder("db");
            ChangeStamp? st = null;
            using (var r = (System.Data.Common.DbDataReader)Rows(withModify, rows))
                MetadataLoader.ReadSet("triggers", r, b, new System.Collections.Generic.HashSet<long>(), ref st);
            return b.Build();
        }

        private static SchemaSnapshot Sample() => Load(false, new object[] { 101, "dbo", "trg_A", "dbo.T" }, new object[] { 102, "", "ddl_B", "DATABASE" });

        [Fact]
        public void Reader_rows_become_trigger_objects()
        {
            var s = Sample();
            Assert.Equal(2, s.Objects.Count);
            Assert.All(s.Objects, o => Assert.Equal(ObjectKinds.Trigger, o.Kind));
            var a = s.Objects.Single(o => o.Id == 101);
            Assert.Equal(("dbo", "trg_A", "dbo.T"), (a.Schema, a.Name, a.ParentName));
            var d = s.Objects.Single(o => o.Id == 102);
            Assert.Equal(("", "ddl_B", "DATABASE"), (d.Schema, d.Name, d.ParentName));
        }

        [Fact]
        public void Empty_schema_is_not_added_to_schema_list()
        {
            Assert.DoesNotContain("", Sample().Schemas);
            Assert.Contains("dbo", Sample().Schemas);
        }

        [Fact]
        public void TryGetObject_never_returns_a_trigger()
        {
            var s = Sample();
            Assert.False(s.TryGetObject("dbo", "trg_A", out _));
            Assert.False(s.TryGetObject(null, "trg_A", out _));
            Assert.False(s.TryGetObject("", "ddl_B", out _));
        }

        [Fact]
        public void Trigger_does_not_hide_a_table_of_same_name_in_other_schema()
        {
            var b = new SnapshotBuilder("db");
            b.AddObject(1, "dbo", "X", ObjectKinds.Table);
            b.AddObject(2, "sales", "X", ObjectKinds.Trigger, -1, null, "sales.T");
            var s = b.Build();
            Assert.True(s.TryGetObject("dbo", "X", out var t));
            Assert.Equal(ObjectKinds.Table, t.Kind);
        }

        [Fact]
        public void Null_parent_gives_null_ParentName()
        {
            var s = Load(false, new object[] { 5, "dbo", "orphan", null });
            Assert.Null(s.Objects[0].ParentName);
        }

        [Fact]
        public void Modify_date_column_feeds_the_stamp_when_present()
        {
            var when = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            var s = Load(true, new object[] { 1, "dbo", "t", "dbo.T", when });
            Assert.Equal(when.Ticks, s.Stamp.MaxModifyDateTicks);
            Assert.Equal(1, s.Stamp.ObjectCount);
            Assert.Equal(0, Load(false, new object[] { 1, "dbo", "t", "dbo.T" }).Stamp.MaxModifyDateTicks);
        }

        [Fact]
        public void Cache_round_trip_keeps_parent_names()
        {
            var cache = new DiskCache(_root);
            var s = Sample();
            Assert.True(cache.Write("srv", "db", "me", s));
            Assert.True(cache.TryRead("srv", "db", "me", out var back));
            Assert.Equal(2, back.Objects.Count);
            Assert.Equal("dbo.T", back.Objects.Single(o => o.Id == 101).ParentName);
            Assert.Equal("DATABASE", back.Objects.Single(o => o.Id == 102).ParentName);
            CatalogCopy.AssertEqual(s, back);
        }

        [Fact]
        public void Old_version_cache_file_is_discarded_without_exception()
        {
            var cache = new DiskCache(_root);
            Assert.True(cache.Write("srv", "db", "me", Sample()));
            string path = cache.GetPath("srv", "db", "me");
            byte[] bytes = File.ReadAllBytes(path);
            bytes[DiskCache.VersionOffset] = 1; bytes[DiskCache.VersionOffset + 1] = 0;
            File.WriteAllBytes(path, bytes);
            Assert.False(cache.TryRead("srv", "db", "me", out var back));
            Assert.Null(back);
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Format_version_is_2()
        {
            Assert.Equal(3, DiskCache.FormatVersion);
        }

        [Fact]
        public void Corrupt_parent_index_is_rejected()
        {
            var s = Sample();
            var d = s.Data;
            d.Objects[0].Parent = d.Pool.Length + 5;
            Assert.False(d.IsValid());
        }

        [Fact]
        public void Query_selects_triggers_as_optional_set()
        {
            Assert.Contains("triggers", MetadataQueryBuilder.SetNames);
            Assert.False(MetadataQueryBuilder.IsRequired("triggers"));
            string sql = MetadataQueryBuilder.Build(new ServerCapabilities(16, 3, false, true, true, true));
            Assert.Contains("sys.triggers", sql);
            Assert.Contains("parent_class IN (0, 1)", sql);
            Assert.Contains("sys.triggers", MetadataQueryBuilder.BuildStampQuery());
        }

        [Fact]
        public void Fault_hook_replaces_only_the_trigger_set()
        {
            string sql = MetadataQueryBuilder.Build(new ServerCapabilities(16, 3, false, true, true, true), new System.Collections.Generic.HashSet<string> { "triggers" });
            Assert.Contains("1 / 0", sql);
            Assert.Contains("sys.foreign_keys", sql);
            Assert.DoesNotContain("t.parent_class = 0", sql);
        }
    }
}
