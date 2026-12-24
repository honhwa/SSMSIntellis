using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Tests.Analysis;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Coverage
{
    /// <summary>CORE-010: trigger names, ALTER INDEX and the BACKUP/RESTORE/DBCC stretch (phase4.md section 3).</summary>
    public class StatementCoverageP4Tests
    {
        private sealed class Cat : ISchemaCatalog
        {
            private readonly CatalogObject[] _objects =
            {
                new CatalogObject(1, "dbo", "Orders", ObjectKinds.Table),
                new CatalogObject(2, "Approved", "Item", ObjectKinds.Table),
                new CatalogObject(3, "Approved", "vItems", ObjectKinds.View),
                new CatalogObject(4, "dbo", "trg_Orders", ObjectKinds.Trigger, -1, "dbo.Orders"),
                new CatalogObject(5, "Approved", "trg_Item", ObjectKinds.Trigger, -1, "Approved.Item"),
                new CatalogObject(6, string.Empty, "trg_ddl", ObjectKinds.Trigger, -1, "DATABASE"),
                new CatalogObject(7, "dbo", "uspRun", ObjectKinds.Procedure),
            };

            public string DatabaseName => "Db";
            public string DefaultSchema => "dbo";
            public IReadOnlyList<string> Databases => new[] { "Db", "Sales", "Archive" };
            public IReadOnlyList<string> Schemas => new[] { "dbo", "Approved" };
            public IReadOnlyList<CatalogObject> Objects => _objects;
            public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj) { obj = default; return false; }
            public IReadOnlyList<CatalogColumn> GetColumns(int objectId) => new CatalogColumn[0];
            public IReadOnlyList<CatalogParameter> GetParameters(int objectId) => new CatalogParameter[0];
            public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => new CatalogForeignKey[0];
        }

        private static readonly ISchemaCatalog Catalog = new Cat();

        private static void Kw(string text, params Keyword[] expected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.Keyword, ctx.Kind);
            foreach (Keyword k in expected) Assert.Contains(k, ctx.AllowedKeywords);
        }

        private static void KwExactly(string text, params Keyword[] expected)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.Keyword, ctx.Kind);
            Assert.Equal(expected.Length, ctx.AllowedKeywords.Count);
            foreach (Keyword k in expected) Assert.Contains(k, ctx.AllowedKeywords);
        }

        // ------------------------------------------------------------------ trigger names

        [Theory]
        [InlineData("DISABLE TRIGGER |")]
        [InlineData("ENABLE TRIGGER |")]
        [InlineData(";ENABLE TRIGGER |")]
        [InlineData("SELECT 1\nDISABLE TRIGGER |")]
        public void Toggle_trigger_offers_triggers_and_ALL(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.Equal(CandidateKinds.Triggers | CandidateKinds.Keywords, ctx.Allowed);
            Assert.Contains(Keyword.ALL, ctx.AllowedKeywords);
        }

        [Theory]
        [InlineData("ENABLE TRIGGER t1, |")]
        [InlineData("DISABLE TRIGGER dbo.t1, |")]
        [InlineData("DISABLE TRIGGER t1, t2, |")]
        public void Toggle_trigger_after_comma_offers_triggers_only(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.Equal(CandidateKinds.Triggers, ctx.Allowed);
        }

        [Theory]
        [InlineData("DISABLE TRIGGER dbo.|")]
        [InlineData("ENABLE TRIGGER Approved.|")]
        [InlineData("ENABLE TRIGGER t1, dbo.|")]
        [InlineData("DROP TRIGGER dbo.|")]
        [InlineData("ALTER TRIGGER dbo.|")]
        public void Schema_dot_in_trigger_position_is_member_of_triggers(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.Member, ctx.Kind);
            Assert.Equal(CandidateKinds.Triggers, ctx.Allowed);
        }

        [Fact]
        public void Trigger_items_for_the_default_schema_and_other_schema()
        {
            CompletionAssert.Contains("DISABLE TRIGGER |", Catalog, "trg_Orders", "trg_Item", "trg_ddl", "ALL");
            CompletionAssert.DoesNotContain("DISABLE TRIGGER |", Catalog, "Orders", "uspRun");
        }

        [Fact]
        public void Trigger_schema_member_lists_that_schema_only()
        {
            CompletionAssert.Contains("ENABLE TRIGGER dbo.|", Catalog, "trg_Orders");
            CompletionAssert.DoesNotContain("ENABLE TRIGGER dbo.|", Catalog, "trg_Item", "trg_ddl", "Orders");
            CompletionAssert.Contains("DROP TRIGGER Approved.|", Catalog, "trg_Item");
        }

        [Fact]
        public void Trigger_after_comma_has_no_ALL()
        {
            CompletionAssert.Contains("ENABLE TRIGGER trg_Orders, |", Catalog, "trg_Item");
            CompletionAssert.DoesNotContain("ENABLE TRIGGER trg_Orders, |", Catalog, "ALL");
        }

        [Fact]
        public void Trigger_filter_prefix()
        {
            CompletionAssert.Contains("DISABLE TRIGGER trg_I|", Catalog, "trg_Item");
            CompletionAssert.DoesNotContain("DISABLE TRIGGER trg_I|", Catalog, "trg_Orders");
        }

        [Fact]
        public void Alter_table_toggle_trigger_offers_triggers()
        {
            CompletionAssert.Contains("ALTER TABLE dbo.Orders DISABLE TRIGGER |", Catalog, "trg_Orders", "ALL");
        }

        [Theory]
        [InlineData("ENABLE TRIGGER t1 |", Keyword.ON)]
        [InlineData("ENABLE TRIGGER ALL |", Keyword.ON)]
        [InlineData("ENABLE TRIGGER dbo.t1 |", Keyword.ON)]
        public void Toggle_trigger_name_then_ON(string text, Keyword expected) => KwExactly(text, expected);

        [Fact]
        public void Toggle_trigger_on_target_unchanged()
        {
            CompletionContext ctx = DirectAnalyze.Run("ENABLE TRIGGER t1 ON |");
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.True((ctx.Allowed & (CandidateKinds.Tables | CandidateKinds.Views)) != 0);
            Assert.Contains(Keyword.DATABASE, ctx.AllowedKeywords);
            Assert.Contains(Keyword.ALL, ctx.AllowedKeywords);
            CompletionAssert.Contains(";ENABLE TRIGGER ALL ON Approved.|", Catalog, "Item", "vItems");
            CompletionAssert.DoesNotContain(";ENABLE TRIGGER ALL ON Approved.|", Catalog, "trg_Item");
        }

        [Theory]
        [InlineData("DROP TRIGGER |")]
        [InlineData("ALTER TRIGGER |")]
        [InlineData("DROP TRIGGER IF EXISTS |")]
        [InlineData("DROP TRIGGER dbo.a, |")]
        public void Drop_alter_trigger_offers_triggers(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.Equal(CandidateKinds.Triggers, ctx.Allowed);
        }

        [Theory]
        [InlineData("CREATE TRIGGER |")]
        [InlineData("CREATE TRIGGER dbo.|")]
        [InlineData("CREATE OR ALTER TRIGGER |")]
        public void Create_trigger_stays_quiet(string text) => Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);

        [Fact]
        public void Statements_after_trigger_toggle_still_split()
        {
            CompletionAssert.Contains("DISABLE TRIGGER ALL ON dbo.Orders;\nSELECT | FROM dbo.Orders", "OrderId");
            Kw("DISABLE TRIGGER ALL ON dbo.Orders;\n|", Keyword.SELECT);
        }

        // ------------------------------------------------------------------ ALTER INDEX

        [Fact]
        public void Alter_index_start_offers_ALL() => KwExactly("ALTER INDEX |", Keyword.ALL);

        [Theory]
        [InlineData("ALTER INDEX IX_a |")]
        [InlineData("ALTER INDEX ALL |")]
        [InlineData("ALTER INDEX [IX a] |")]
        public void Alter_index_name_then_ON(string text) => KwExactly(text, Keyword.ON);

        [Theory]
        [InlineData("ALTER INDEX IX_a ON |")]
        [InlineData("ALTER INDEX ALL ON |")]
        public void Alter_index_on_offers_tables_and_views(string text)
        {
            CompletionContext ctx = DirectAnalyze.Run(text);
            Assert.Equal(ContextKind.ObjectRef, ctx.Kind);
            Assert.True((ctx.Allowed & CandidateKinds.Tables) != 0);
            Assert.True((ctx.Allowed & CandidateKinds.Views) != 0);
            CompletionAssert.Contains(text, Catalog, "Orders", "vItems");
            CompletionAssert.DoesNotContain(text, Catalog, "trg_Orders", "uspRun");
        }

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.Orders |")]
        [InlineData("ALTER INDEX IX_a ON dbo.Orders |")]
        [InlineData("ALTER INDEX IX_a ON Orders |")]
        [InlineData("ALTER INDEX IX_a ON IntelisTest.dbo.Orders |")]
        public void Alter_index_after_table_offers_actions(string text)
        {
            KwExactly(text, Keyword.REBUILD, Keyword.REORGANIZE, Keyword.DISABLE, Keyword.SET, Keyword.RESUME, Keyword.PAUSE, Keyword.ABORT);
        }

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD |")]
        [InlineData("ALTER INDEX ALL ON dbo.T REORGANIZE |")]
        public void Rebuild_reorganize_offer_PARTITION_and_WITH(string text) => KwExactly(text, Keyword.PARTITION, Keyword.WITH);

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD PARTITION = 3 |")]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD PARTITION = ALL |")]
        [InlineData("ALTER INDEX ALL ON dbo.T REORGANIZE PARTITION = 3 |")]
        public void After_partition_comes_WITH(string text) => KwExactly(text, Keyword.WITH);

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (|")]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (ONLINE = ON, |")]
        [InlineData("ALTER INDEX ix ON dbo.T REBUILD PARTITION = 2 WITH (FILLFACTOR = 80, |")]
        [InlineData("SELECT 1\nALTER INDEX ix ON dbo.T REBUILD WITH (MAXDOP = 4, ONLINE = OFF, |")]
        public void Rebuild_option_list(string text)
        {
            KwExactly(text, Keyword.ONLINE, Keyword.MAXDOP, Keyword.SORT_IN_TEMPDB, Keyword.FILLFACTOR, Keyword.PAD_INDEX, Keyword.DATA_COMPRESSION,
                Keyword.RESUMABLE, Keyword.MAX_DURATION, Keyword.STATISTICS_NORECOMPUTE, Keyword.WAIT_AT_LOW_PRIORITY);
        }

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.T REORGANIZE WITH (|")]
        [InlineData("ALTER INDEX ALL ON dbo.T REORGANIZE WITH (LOB_COMPACTION = ON, |")]
        public void Reorganize_option_list(string text) => KwExactly(text, Keyword.LOB_COMPACTION, Keyword.COMPRESS_ALL_ROW_GROUPS);

        [Theory]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (ONLINE = |")]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (ONLINE = ON |")]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (WAIT_AT_LOW_PRIORITY (|")]
        [InlineData("ALTER INDEX ALL ON dbo.T REBUILD WITH (ONLINE = ON) |")]
        [InlineData("ALTER INDEX ALL ON dbo.T SET (|")]
        [InlineData("ALTER INDEX ALL ON dbo.T DISABLE |")]
        public void Alter_index_gives_nothing_here(string text) => Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);

        [Fact]
        public void Alter_index_statement_split_survives()
        {
            CompletionAssert.Contains("ALTER INDEX ALL ON dbo.Orders REBUILD\nSELECT | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("ALTER INDEX ALL ON dbo.Orders DISABLE;\nSELECT 1 FROM |", Catalog, "Orders");
        }

        [Fact]
        public void Create_index_column_list_unchanged()
        {
            CompletionAssert.Contains("CREATE INDEX ix ON dbo.Orders (|", "OrderId", "CustomerId");
        }

        [Theory]
        [InlineData("Rebuild")]
        [InlineData("Stats")]
        [InlineData("Name")]
        [InlineData("Format")]
        [InlineData("Log")]
        [InlineData("Replace")]
        [InlineData("Online")]
        [InlineData("Description")]
        [InlineData("Recovery")]
        [InlineData("checksum")]
        public void New_words_are_non_reserved_and_never_bracketed(string name)
        {
            Assert.True(KeywordTable.TryGet(name.AsSpan(), out Keyword kw));
            Assert.False(KeywordTable.IsReserved(kw));
            Assert.Equal(name, SsmsIntelis.Core.Completion.NameQuoting.Quote(name, false));
        }

        [Fact]
        public void New_words_do_not_break_column_completion()
        {
            CompletionAssert.Contains("SELECT o.|, Rebuild, Stats FROM dbo.Orders o", "OrderId");
            CompletionAssert.Contains("SELECT Name, | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("SELECT REPLACE(Status, 'a', 'b'), | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("SELECT * FROM dbo.Orders o WHERE o.|", "OrderId");
            Kw("SELECT 1 FROM dbo.Orders o ORDER BY o.Status |", Keyword.ASC);
        }

        // ------------------------------------------------------------------ stretch: BACKUP / RESTORE / DBCC

        [Fact]
        public void Backup_verbs() => KwExactly("BACKUP |", Keyword.DATABASE, Keyword.LOG);

        [Fact]
        public void Restore_verbs() => KwExactly("RESTORE |", Keyword.DATABASE, Keyword.LOG, Keyword.FILELISTONLY, Keyword.HEADERONLY, Keyword.VERIFYONLY, Keyword.LABELONLY);

        [Theory]
        [InlineData("BACKUP DATABASE |")]
        [InlineData("BACKUP LOG |")]
        [InlineData("RESTORE DATABASE |")]
        [InlineData("RESTORE LOG |")]
        [InlineData(";RESTORE DATABASE |")]
        public void Backup_restore_database_names(string text)
        {
            Assert.Equal(ContextKind.Database, DirectAnalyze.Run(text).Kind);
            CompletionAssert.Contains(text, Catalog, "Db", "Sales", "Archive");
            CompletionAssert.DoesNotContain(text, Catalog, "Orders");
        }

        [Fact]
        public void Backup_after_database_name_comes_TO() => KwExactly("BACKUP DATABASE Db |", Keyword.TO);

        [Theory]
        [InlineData("RESTORE DATABASE Db |")]
        [InlineData("RESTORE FILELISTONLY |")]
        public void Restore_after_database_name_comes_FROM(string text) => KwExactly(text, Keyword.FROM, Keyword.WITH);

        [Theory]
        [InlineData("BACKUP DATABASE Db TO |")]
        [InlineData("RESTORE DATABASE Db FROM |")]
        [InlineData("BACKUP DATABASE Db TO DISK = N'a', |")]
        public void Device_kinds(string text) => KwExactly(text, Keyword.DISK, Keyword.URL);

        [Theory]
        [InlineData("BACKUP DATABASE Db TO DISK = N'a' |")]
        [InlineData("BACKUP DATABASE Db TO DISK = 'a' |")]
        [InlineData("RESTORE DATABASE Db FROM DISK = @f |")]
        public void After_device_comes_WITH(string text) => KwExactly(text, Keyword.WITH);

        [Theory]
        [InlineData("BACKUP DATABASE x TO DISK = N'a' WITH |")]
        [InlineData("BACKUP DATABASE x TO DISK = N'a' WITH COMPRESSION, |")]
        [InlineData("BACKUP LOG x TO URL = 'u' WITH STATS = 10, |")]
        [InlineData("SELECT 1\nBACKUP DATABASE x TO DISK = 'a' WITH INIT, |")]
        public void Backup_options(string text)
        {
            KwExactly(text, Keyword.COMPRESSION, Keyword.COPY_ONLY, Keyword.INIT, Keyword.NOINIT, Keyword.FORMAT, Keyword.NOFORMAT, Keyword.STATS,
                Keyword.CHECKSUM, Keyword.DIFFERENTIAL, Keyword.NAME, Keyword.DESCRIPTION);
        }

        [Theory]
        [InlineData("RESTORE DATABASE x FROM DISK = N'a' WITH |")]
        [InlineData("RESTORE DATABASE x FROM DISK = N'a' WITH REPLACE, |")]
        [InlineData("RESTORE DATABASE x FROM DISK = N'a' WITH MOVE 'a' TO 'b', |")]
        [InlineData("RESTORE DATABASE x WITH |")]
        public void Restore_options(string text)
        {
            KwExactly(text, Keyword.MOVE, Keyword.REPLACE, Keyword.RECOVERY, Keyword.NORECOVERY, Keyword.STANDBY, Keyword.STATS, Keyword.FILE, Keyword.CHECKSUM);
        }

        [Fact]
        public void Dbcc_commands()
        {
            KwExactly("DBCC |", Keyword.CHECKDB, Keyword.CHECKTABLE, Keyword.CHECKALLOC, Keyword.CHECKCATALOG, Keyword.CHECKCONSTRAINTS, Keyword.CHECKIDENT,
                Keyword.SHRINKDATABASE, Keyword.SHRINKFILE, Keyword.FREEPROCCACHE, Keyword.DROPCLEANBUFFERS, Keyword.SQLPERF, Keyword.INPUTBUFFER,
                Keyword.OPENTRAN, Keyword.SHOW_STATISTICS, Keyword.TRACEON, Keyword.TRACEOFF, Keyword.TRACESTATUS, Keyword.UPDATEUSAGE,
                Keyword.USEROPTIONS, Keyword.FREESYSTEMCACHE);
            Kw(";DBCC |", Keyword.CHECKDB);
            Kw("SELECT 1\nDBCC |", Keyword.SHRINKFILE);
        }

        [Theory]
        [InlineData("DBCC CHECKDB |")]
        [InlineData("DBCC CHECKDB (|")]
        [InlineData("DBCC SHOW_STATISTICS (|")]
        [InlineData("BACKUP DATABASE x TO DISK = 'a' WITH (|")]
        [InlineData("BACKUP DATABASE x TO DISK = 'a' WITH COMPRESSION |")]
        public void Admin_statements_quiet_elsewhere(string text) => Assert.Equal(ContextKind.None, DirectAnalyze.Run(text).Kind);

        [Fact]
        public void Statements_after_admin_statements_split()
        {
            CompletionAssert.Contains("BACKUP DATABASE x TO DISK = 'a' WITH INIT\nSELECT | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("RESTORE DATABASE x FROM DISK = 'a' WITH MOVE 'a' TO 'b', MOVE 'c' TO 'd'\nSELECT | FROM dbo.Orders", "OrderId");
            CompletionAssert.Contains("DBCC CHECKDB\nSELECT | FROM dbo.Orders", "OrderId");
        }
    }
}
