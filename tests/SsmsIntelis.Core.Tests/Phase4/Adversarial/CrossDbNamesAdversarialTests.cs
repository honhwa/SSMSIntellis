using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>P-14 and D-028: multi-part name forms, name clashes between databases, schemas and aliases, current-DB switches.</summary>
    public class CrossDbNamesAdversarialTests
    {
        private static InMemorySchemaCatalog Main()
        {
            var cur = new InMemorySchemaCatalog("Main");
            int o = cur.AddObject("dbo", "Orders", ObjectKinds.Table);
            cur.AddColumn(o, "OrderId", "int", ColumnFlags.PrimaryKey);
            cur.AddColumn(o, "Status", "tinyint");
            int r = cur.AddObject("Sales", "Regions", ObjectKinds.Table);
            cur.AddColumn(r, "RegionId", "int");
            return cur;
        }

        private static InMemorySchemaCatalog OtherDb()
        {
            var c = new InMemorySchemaCatalog("OtherDb");
            int t = c.AddObject("dbo", "T", ObjectKinds.Table);
            c.AddColumn(t, "Id", "int", ColumnFlags.Identity | ColumnFlags.PrimaryKey);
            c.AddColumn(t, "A", "int");
            c.AddColumn(t, "B", "nvarchar(10)");
            int v = c.AddObject("dbo", "V", ObjectKinds.View);
            c.AddColumn(v, "VCol", "int");
            int p = c.AddObject("dbo", "p", ObjectKinds.Procedure);
            c.AddParameter(p, "@x", "int");
            c.AddParameter(p, "@y", "nvarchar(5)");
            int l = c.AddObject("Audit", "Log", ObjectKinds.Table);
            c.AddColumn(l, "LogCol", "int");
            return c;
        }

        private static InMemorySchemaCatalog Weird()
        {
            var c = new InMemorySchemaCatalog("a]b");
            int e = c.AddObject("c.d", "e", ObjectKinds.Table);
            c.AddColumn(e, "ECol", "int");
            return c;
        }

        private static InMemorySchemaCatalog DbNamedSales()
        {
            var c = new InMemorySchemaCatalog("Sales");
            int f = c.AddObject("dbo", "Foreign", ObjectKinds.Table);
            c.AddColumn(f, "FCol", "int");
            return c;
        }

        private static InMemorySchemaCatalog DbNamedA()
        {
            var c = new InMemorySchemaCatalog("a");
            int z = c.AddObject("zz", "zt", ObjectKinds.Table);
            c.AddColumn(z, "ZCol", "int");
            return c;
        }

        private static FakeCrossDbCatalog World()
        {
            return new FakeCrossDbCatalog(Main()).Add(OtherDb()).Add(Weird()).Add(DbNamedSales()).Add(DbNamedA());
        }

        // ---- db..obj

        [Fact] public void P14_db_dot_dot_obj_columns() => CompletionAssert.Contains("SELECT x.| FROM OtherDb..T x", World(), "Id", "A", "B");
        [Fact] public void P14_db_dot_dot_lists_default_schema_objects() => CompletionAssert.Contains("SELECT * FROM OtherDb..|", World(), "T", "V");
        [Fact] public void P14_db_dot_dot_does_not_list_other_schemas() => CompletionAssert.DoesNotContain("SELECT * FROM OtherDb..|", World(), "Log");
        [Fact] public void P14_db_name_case_is_ignored() => CompletionAssert.Contains("SELECT x.| FROM otherdb..T x", World(), "Id", "A");
        [Fact] public void P14_db_dot_schema_lists_that_schema() => CompletionAssert.Contains("SELECT * FROM OtherDb.Audit.|", World(), "Log");
        [Fact] public void P14_db_dot_schema_hides_other_schemas() => CompletionAssert.DoesNotContain("SELECT * FROM OtherDb.Audit.|", World(), "T", "V");

        // ---- [a]]b].[c.d].[e]

        [Fact] public void P14_escaped_bracket_db_and_dotted_schema_columns() => CompletionAssert.Contains("SELECT x.| FROM [a]]b].[c.d].[e] x", World(), "ECol");
        [Fact] public void P14_escaped_bracket_db_lists_dotted_schema_object() => CompletionAssert.Contains("SELECT * FROM [a]]b].[c.d].|", World(), "e");
        [Fact] public void P14_escaped_bracket_db_lists_schemas() => CompletionAssert.Contains("SELECT * FROM [a]]b].|", World(), "c.d");
        [Fact] public void P14_dotted_schema_insert_text_is_bracketed() => Assert.Equal("[c.d]", Insert("SELECT * FROM [a]]b].|", "c.d", World()));
        [Fact] public void P14_bracketed_filter_inserts_bracketed_object() => Assert.StartsWith("[e]", Insert("SELECT * FROM [a]]b].[c.d].[e|", "e", World()));

        // ---- name clashes

        [Fact] public void P14_database_named_like_schema_prefers_schema_objects() => CompletionAssert.Contains("SELECT * FROM Sales.|", World(), "Regions");
        [Fact] public void P14_database_named_like_schema_hides_db_objects() => CompletionAssert.DoesNotContain("SELECT * FROM Sales.|", World(), "Foreign");
        [Fact] public void P14_database_named_like_alias_prefers_alias_columns() => CompletionAssert.Contains("SELECT a.| FROM dbo.Orders a", World(), "OrderId", "Status");
        [Fact] public void P14_database_named_like_alias_hides_db_schemas() => CompletionAssert.DoesNotContain("SELECT a.| FROM dbo.Orders a", World(), "zz");
        [Fact] public void P14_database_name_without_clash_lists_its_schemas() => CompletionAssert.Contains("SELECT * FROM a.|", World(), "zz");

        // ---- four-part names (linked servers are v1.x: nothing, but no error)

        [Fact] public void P14_four_part_source_gives_no_columns() => CompletionAssert.DoesNotContain("SELECT x.| FROM srv.OtherDb.dbo.T x", World(), "Id", "A", "B");
        [Fact] public void P14_four_part_member_gives_no_objects() => CompletionAssert.DoesNotContain("SELECT * FROM srv.OtherDb.dbo.|", World(), "T", "V");
        [Fact] public void P14_four_part_bracketed_gives_no_objects() => CompletionAssert.DoesNotContain("SELECT * FROM [srv].[OtherDb].[dbo].|", World(), "T", "V");

        // ---- USE-switched current database (the host swaps the catalog; the engine resolves against the one it gets)

        private static FakeCrossDbCatalog SwitchedToOtherDb()
        {
            return new FakeCrossDbCatalog(OtherDb()).Add(Main());
        }

        [Fact] public void P14_after_switch_own_three_part_name_is_current() => CompletionAssert.Contains("USE OtherDb; SELECT x.| FROM OtherDb.dbo.T x", SwitchedToOtherDb(), "Id", "A", "B");
        [Fact] public void P14_after_switch_previous_db_is_cross_db() => CompletionAssert.Contains("USE OtherDb; SELECT x.| FROM Main.dbo.Orders x", SwitchedToOtherDb(), "OrderId", "Status");
        [Fact] public void P14_after_switch_unqualified_names_come_from_new_db() => CompletionAssert.Contains("USE OtherDb; SELECT * FROM |", SwitchedToOtherDb(), "T", "V");
        [Fact] public void P14_after_switch_unqualified_names_exclude_old_db() => CompletionAssert.DoesNotContain("USE OtherDb; SELECT * FROM |", SwitchedToOtherDb(), "Orders");
        [Fact] public void P14_current_db_part_matching_ignores_case() => CompletionAssert.Contains("SELECT x.| FROM MAIN.dbo.Orders x", World(), "OrderId");

        // ---- gating

        [Fact]
        public void P14_not_ready_database_gives_nothing_and_no_error()
        {
            FakeCrossDbCatalog w = World().MarkNotReady("OtherDb");
            CompletionAssert.DoesNotContain("SELECT x.| FROM OtherDb.dbo.T x", w, "Id", "A", "B");
            CompletionAssert.DoesNotContain("SELECT * FROM OtherDb.|", w, "dbo");
        }

        [Fact]
        public void P14_not_ready_database_was_requested()
        {
            FakeCrossDbCatalog w = World().MarkNotReady("OtherDb");
            CompletionAssert.Run("SELECT * FROM OtherDb.|", w);
            Assert.Contains("OtherDb", w.Calls);
        }

        [Fact]
        public void P14_cross_database_off_gives_nothing()
        {
            var o = new CompletionOptions { CrossDatabase = false };
            Assert.Empty(CompletionAssert.Run("SELECT * FROM OtherDb.|", World(), o).Items);
        }

        [Fact]
        public void P14_cross_database_off_never_asks_for_other_databases()
        {
            FakeCrossDbCatalog w = World();
            var o = new CompletionOptions { CrossDatabase = false };
            CompletionAssert.Run("SELECT x.| FROM OtherDb.dbo.T x", w, o);
            Assert.Empty(w.Calls);
        }

        [Fact] public void P14_unqualified_object_ref_never_lists_other_databases_objects() => CompletionAssert.DoesNotContain("SELECT * FROM |", World(), "Foreign", "zt", "Log", "e");
        [Fact] public void P14_unknown_database_gives_nothing() => CompletionAssert.DoesNotContain("SELECT x.| FROM NoSuchDb.dbo.T x", World(), "Id", "A");

        // ---- expanders over cross-database owners

        [Fact]
        public void P14_star_over_cross_db_source()
        {
            CompletionItem[] s = Stars("SELECT *| FROM OtherDb..T", World());
            Assert.Equal("Id, A, B", Assert.Single(s).InsertText);
        }

        [Fact]
        public void P14_insert_target_expands_with_owner_columns()
        {
            CompletionItem item = Item("INSERT INTO OtherDb.dbo.|", "T", World());
            Assert.Equal("T (A, B) VALUES (0, N'')", item.Plan?.Text);
        }

        [Fact]
        public void P14_exec_target_expands_with_owner_parameters()
        {
            CompletionItem item = Item("EXEC OtherDb.dbo.|", "p", World());
            Assert.Equal("p @x = 0, @y = N''", item.Plan?.Text);
        }

        [Fact]
        public void P14_object_ids_that_collide_across_databases_use_the_owner()
        {
            // Main.dbo.Orders is id 1 and OtherDb.dbo.T is id 1 too: columns must come from the owner of each alias.
            const string from = " FROM OtherDb.dbo.T x JOIN dbo.Orders o ON o.OrderId = x.Id";
            CompletionAssert.Contains("SELECT x.|" + from, World(), "A", "B");
            CompletionAssert.DoesNotContain("SELECT x.|" + from, World(), "OrderId", "Status");
            CompletionAssert.Contains("SELECT o.|" + from, World(), "OrderId", "Status");
            CompletionAssert.DoesNotContain("SELECT o.|" + from, World(), "A", "B");
        }
    }
}
