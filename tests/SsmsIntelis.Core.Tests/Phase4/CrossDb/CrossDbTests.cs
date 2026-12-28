using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.CrossDb
{
    /// <summary>Cross-database names (CORE-009, D-028, P-14): owner catalog resolution, Member rules, gating.</summary>
    public class CrossDbTests
    {
        private static FakeCrossDbCatalog Make(bool otherNotReady = false)
        {
            var cur = new InMemorySchemaCatalog("Main");
            int item = cur.AddObject("Approved", "Item", ObjectKinds.Table);          // id 1 (collides with OtherDb.dbo.T)
            cur.AddColumn(item, "Id", "int", ColumnFlags.PrimaryKey);
            cur.AddColumn(item, "SubsidyPaymentItemId", "int");
            cur.AddColumn(item, "OTS_33", "nvarchar(50)");
            cur.AddColumn(item, "Active", "bit");
            int u = cur.AddObject("dbo", "U", ObjectKinds.Table);                     // id 2
            cur.AddColumn(u, "Id", "int", ColumnFlags.PrimaryKey);
            cur.AddColumn(u, "Name", "nvarchar(50)");
            cur.AddForeignKey("FK_Item_U", item, new[] { "SubsidyPaymentItemId" }, u, new[] { "Id" });
            int ord = cur.AddObject("dbo", "Orders", ObjectKinds.Table);
            cur.AddColumn(ord, "OrderId", "int");

            var other = new InMemorySchemaCatalog("OtherDb");
            int t = other.AddObject("dbo", "T", ObjectKinds.Table);                   // id 1
            other.AddColumn(t, "Id", "int", ColumnFlags.PrimaryKey);
            other.AddColumn(t, "A", "int");
            other.AddColumn(t, "SubsidyPaymentItemId", "int");
            int v = other.AddObject("dbo", "V", ObjectKinds.View);
            other.AddColumn(v, "VCol", "int");
            int p = other.AddObject("dbo", "p", ObjectKinds.Procedure);
            other.AddParameter(p, "@x", "int");
            other.AddParameter(p, "@y", "int");
            int weird = other.AddObject("dbo", "x]y", ObjectKinds.Table);
            other.AddColumn(weird, "WCol", "int");
            int other2 = other.AddObject("Audit", "Log", ObjectKinds.Table);
            other.AddColumn(other2, "LogCol", "int");

            var agri = new InMemorySchemaCatalog("AgricultureSubsidy");
            int pc = agri.AddObject("Subsidy", "Common.PaymentGroup.PaymentCalculation", ObjectKinds.Table);
            agri.AddColumn(pc, "Id", "int", ColumnFlags.PrimaryKey);
            agri.AddColumn(pc, "Fld54", "nvarchar(50)");

            var fake = new FakeCrossDbCatalog(cur).Add(other).Add(agri);
            if (otherNotReady) fake.MarkNotReady("Pending");
            return fake;
        }

        private const string OwnerFrom = " FROM AgricultureSubsidy.Subsidy.[Common.PaymentGroup.PaymentCalculation] PC INNER JOIN Approved.Item AI ON AI.SubsidyPaymentItemId = PC.Id";

        // ------------------------------------------------------------------ owner case (D-028)

        [Fact]
        public void Owner_case_alias_columns_of_cross_db_source() =>
            CompletionAssert.Contains("SELECT PC.|" + OwnerFrom, Make(), "Fld54", "Id");

        [Fact]
        public void Owner_case_alias_does_not_show_other_source_columns() =>
            CompletionAssert.DoesNotContain("SELECT PC.|" + OwnerFrom, Make(), "OTS_33", "Active");

        [Fact]
        public void Owner_case_current_db_alias_columns() =>
            CompletionAssert.Contains("SELECT AI.|" + OwnerFrom, Make(), "Id", "SubsidyPaymentItemId", "OTS_33", "Active");

        [Fact]
        public void Owner_case_current_db_alias_has_no_cross_columns() =>
            CompletionAssert.DoesNotContain("SELECT AI.|" + OwnerFrom, Make(), "Fld54");

        [Fact]
        public void Owner_case_database_qualifier_lists_schemas() =>
            CompletionAssert.Contains("SELECT * FROM AgricultureSubsidy.|", Make(), "Subsidy");

        [Fact]
        public void Owner_case_schema_qualifier_lists_objects() =>
            CompletionAssert.Contains("SELECT * FROM AgricultureSubsidy.Subsidy.|", Make(), "Common.PaymentGroup.PaymentCalculation");

        [Fact]
        public void Owner_case_object_insert_text_is_bracketed() =>
            CompletionAssert.ItemInsertText("SELECT * FROM AgricultureSubsidy.Subsidy.|", Make(), "Common.PaymentGroup.PaymentCalculation", "[Common.PaymentGroup.PaymentCalculation] scpgpc");

        [Fact]
        public void Owner_case_schema_item_detail_is_database_name() =>
            CompletionAssert.ItemDetail("SELECT * FROM AgricultureSubsidy.|", Make(), "Subsidy", "AgricultureSubsidy");

        [Fact]
        public void Owner_case_unqualified_columns() =>
            CompletionAssert.Contains("SELECT | FROM AgricultureSubsidy.Subsidy.[Common.PaymentGroup.PaymentCalculation] PC", Make(), "Fld54", "Id");

        // ------------------------------------------------------------------ Member rules

        [Fact]
        public void Double_dot_lists_default_schema_objects() =>
            CompletionAssert.Contains("SELECT * FROM OtherDb..|", Make(), "T", "V");

        [Fact]
        public void Double_dot_excludes_other_schemas() =>
            CompletionAssert.DoesNotContain("SELECT * FROM OtherDb..|", Make(), "Log", "U", "Item");

        [Fact]
        public void Other_database_schema_list_has_all_schemas() =>
            CompletionAssert.Contains("SELECT * FROM OtherDb.|", Make(), "dbo", "Audit");

        [Fact]
        public void Other_database_schema_objects() =>
            CompletionAssert.Contains("SELECT * FROM OtherDb.Audit.|", Make(), "Log");

        [Fact]
        public void Other_database_schema_objects_do_not_leak_other_schemas() =>
            CompletionAssert.DoesNotContain("SELECT * FROM OtherDb.Audit.|", Make(), "T", "V");

        [Fact]
        public void Database_qualifier_is_case_insensitive() =>
            CompletionAssert.Contains("SELECT * FROM otherdb.DBO.|", Make(), "T", "V");

        [Fact]
        public void Bracketed_database_qualifier() =>
            CompletionAssert.Contains("SELECT * FROM [OtherDb].dbo.|", Make(), "T", "V");

        [Fact]
        public void Unknown_schema_in_other_database_gives_nothing() =>
            CompletionAssert.Empty("SELECT * FROM OtherDb.nosuch.|", Make());

        [Fact]
        public void Select_list_three_part_name_gives_columns() =>
            CompletionAssert.Contains("SELECT OtherDb.dbo.T.| FROM OtherDb.dbo.T", Make(), "Id", "A");

        [Fact]
        public void Columns_use_owner_catalog_not_current_on_id_collision()
        {
            // OtherDb.dbo.T and Main.Approved.Item both have object id 1.
            CompletionAssert.Contains("SELECT t.| FROM OtherDb.dbo.T t", Make(), "A", "Id");
            CompletionAssert.DoesNotContain("SELECT t.| FROM OtherDb.dbo.T t", Make(), "OTS_33", "Active");
        }

        [Fact]
        public void Unqualified_columns_from_cross_db_source() =>
            CompletionAssert.Contains("SELECT | FROM OtherDb.dbo.T", Make(), "A", "Id");

        [Fact]
        public void Current_database_name_still_qualifies() =>
            CompletionAssert.Contains("SELECT * FROM Main.dbo.|", Make(), "U", "Orders");

        [Fact]
        public void Bracketed_object_with_escaped_bracket()
        {
            CompletionAssert.Contains("SELECT z.| FROM OtherDb.dbo.[x]]y] z", Make(), "WCol");
            CompletionAssert.Contains("SELECT * FROM OtherDb.dbo.|", Make(), "x]y");
        }

        [Fact]
        public void Bracketed_dotted_part_is_one_part() =>
            CompletionAssert.Contains("SELECT x.| FROM AgricultureSubsidy.Subsidy.[Common.PaymentGroup.PaymentCalculation] x", Make(), "Fld54");

        [Fact]
        public void Derived_table_star_uses_owner_columns() =>
            CompletionAssert.Contains("SELECT d.| FROM (SELECT * FROM OtherDb.dbo.T) d", Make(), "A", "Id");

        [Fact]
        public void Cte_star_uses_owner_columns() =>
            CompletionAssert.Contains("WITH c AS (SELECT * FROM OtherDb.dbo.T) SELECT c.| FROM c", Make(), "A", "SubsidyPaymentItemId");

        [Fact]
        public void Unqualified_object_position_never_lists_other_database_objects() =>
            CompletionAssert.DoesNotContain("SELECT * FROM |", Make(), "T", "V", "Log");

        // ------------------------------------------------------------------ priority: rules 1-3 win

        [Fact]
        public void Source_alias_named_like_database_wins() =>
            CompletionAssert.Contains("SELECT OtherDb.| FROM dbo.U OtherDb", Make(), "Name");

        [Fact]
        public void Source_alias_named_like_database_does_not_list_database_schemas()
        {
            FakeCrossDbCatalog c = Make();
            CompletionAssert.DoesNotContain("SELECT OtherDb.| FROM dbo.U OtherDb", c, "Audit", "dbo");
            Assert.Empty(c.Calls);
        }

        [Fact]
        public void Schema_named_like_database_wins()
        {
            var cur = new InMemorySchemaCatalog("Main");
            int o = cur.AddObject("OtherDb", "Local", ObjectKinds.Table);
            cur.AddColumn(o, "c", "int");
            var other = new InMemorySchemaCatalog("OtherDb");
            other.AddObject("dbo", "T", ObjectKinds.Table);
            var fake = new FakeCrossDbCatalog(cur).Add(other);
            CompletionAssert.Contains("SELECT * FROM OtherDb.|", fake, "Local");
            CompletionAssert.DoesNotContain("SELECT * FROM OtherDb.|", fake, "T", "dbo");
            Assert.Empty(fake.Calls);
        }

        // ------------------------------------------------------------------ JOIN ON, INSERT, EXEC

        [Fact]
        public void Join_on_same_name_pk_across_databases() =>
            CompletionAssert.Contains("SELECT * FROM OtherDb.dbo.T t JOIN dbo.U u ON |", Make(), "t.Id = u.Id");

        [Fact]
        public void Join_on_ignores_foreign_keys_of_other_owner() =>
            CompletionAssert.DoesNotContain("SELECT * FROM OtherDb.dbo.T t JOIN dbo.U u ON |", Make(), "t.SubsidyPaymentItemId = u.Id");

        [Fact]
        public void Join_on_foreign_key_still_works_inside_current_database() =>
            CompletionAssert.Contains("SELECT * FROM Approved.Item i JOIN dbo.U u ON |", Make(), "i.SubsidyPaymentItemId = u.Id");

        [Fact]
        public void Join_on_cross_db_right_side()
        {
            CompletionAssert.Contains("SELECT * FROM dbo.U u JOIN OtherDb.dbo.T t ON |", Make(), "u.Id = t.Id");
            CompletionAssert.DoesNotContain("SELECT * FROM dbo.U u JOIN OtherDb.dbo.T t ON |", Make(), "u.Id = t.SubsidyPaymentItemId");
        }

        [Fact]
        public void Insert_columns_of_cross_db_target() =>
            CompletionAssert.Contains("INSERT INTO OtherDb.dbo.T (|", Make(), "Id", "A", "SubsidyPaymentItemId");

        [Fact]
        public void Insert_columns_of_cross_db_target_exclude_current_columns() =>
            CompletionAssert.DoesNotContain("INSERT INTO OtherDb.dbo.T (|", Make(), "OTS_33");

        [Fact]
        public void Exec_parameters_of_cross_db_procedure() =>
            CompletionAssert.Contains("EXEC OtherDb.dbo.p |", Make(), "@x", "@y");

        [Fact]
        public void Exec_parameters_skip_used()
        {
            CompletionAssert.Contains("EXEC OtherDb.dbo.p @x = 1, |", Make(), "@y");
            CompletionAssert.DoesNotContain("EXEC OtherDb.dbo.p @x = 1, |", Make(), "@x");
        }

        [Fact]
        public void Exec_target_lists_cross_db_procedures() =>
            CompletionAssert.Contains("EXEC OtherDb.dbo.|", Make(), "p");

        // ------------------------------------------------------------------ gating and not-ready

        [Fact]
        public void Four_part_name_gives_nothing() =>
            CompletionAssert.Empty("SELECT * FROM Srv.OtherDb.dbo.T x WHERE x.|", Make());

        [Fact]
        public void Not_ready_database_gives_nothing_and_one_call()
        {
            FakeCrossDbCatalog c = Make(otherNotReady: true);
            CompletionResult r = CompletionAssert.Run("SELECT * FROM Pending.|", c);
            Assert.Empty(r.Items);
            Assert.Equal(new[] { "Pending" }, c.Calls);
        }

        [Fact]
        public void Not_ready_source_columns_give_nothing_and_one_call()
        {
            FakeCrossDbCatalog c = Make(otherNotReady: true);
            CompletionResult r = CompletionAssert.Run("SELECT p.| FROM Pending.dbo.T p JOIN Pending.dbo.U q ON p.Id = q.Id", c);
            Assert.Empty(r.Items);
            Assert.Single(c.Calls);
        }

        [Fact]
        public void One_call_per_database_per_request_even_with_many_references()
        {
            FakeCrossDbCatalog c = Make();
            CompletionAssert.Run("SELECT t.| FROM OtherDb.dbo.T t JOIN OtherDb.dbo.V v ON t.Id = v.VCol JOIN OtherDb.dbo.T t2 ON t2.Id = t.Id", c);
            Assert.Single(c.Calls);
        }

        [Fact]
        public void Cross_database_off_gives_nothing_and_no_call()
        {
            FakeCrossDbCatalog c = Make();
            var opts = new CompletionOptions { CrossDatabase = false };
            Assert.Empty(CompletionAssert.Run("SELECT * FROM OtherDb.|", c, opts).Items);
            Assert.Empty(CompletionAssert.Run("SELECT * FROM OtherDb.dbo.|", c, opts).Items);
            Assert.Empty(CompletionAssert.Run("SELECT t.| FROM OtherDb.dbo.T t", c, opts).Items);
            Assert.DoesNotContain(CompletionAssert.Run("INSERT INTO OtherDb.dbo.T (|", c, opts).Items, i => i.Kind == CompletionItemKind.Column);
            Assert.DoesNotContain(CompletionAssert.Run("EXEC OtherDb.dbo.p |", c, opts).Items, i => i.Kind == CompletionItemKind.Parameter);
            Assert.Empty(c.Calls);
        }

        [Fact]
        public void Cross_database_off_keeps_current_database_resolution()
        {
            var opts = new CompletionOptions { CrossDatabase = false };
            CompletionResult r = CompletionAssert.Run("SELECT * FROM Main.dbo.|", Make(), opts);
            Assert.Contains(r.Items, i => i.DisplayText == "U");
        }

        [Fact]
        public void Catalog_without_cross_database_support_gives_nothing()
        {
            var cur = new InMemorySchemaCatalog("Main");
            cur.AddObject("dbo", "U", ObjectKinds.Table);
            cur.AddDatabase("OtherDb");
            Assert.Empty(CompletionAssert.Run("SELECT * FROM OtherDb.|", cur).Items);
            Assert.Empty(CompletionAssert.Run("SELECT * FROM OtherDb.dbo.|", cur).Items);
        }

        [Fact]
        public void Name_not_in_databases_list_makes_no_call()
        {
            FakeCrossDbCatalog c = Make();
            Assert.Empty(CompletionAssert.Run("SELECT * FROM Nope.|", c).Items);
            Assert.Empty(c.Calls);
        }

        [Fact]
        public void Script_local_mode_has_no_cross_database() =>
            CompletionAssert.Empty("SELECT * FROM OtherDb.|", Fixture.ScriptLocal);

        [Fact]
        public void Resolver_current_database_three_part_is_current_without_call()
        {
            FakeCrossDbCatalog c = Make();
            CompletionAssert.Contains("SELECT u.| FROM Main.dbo.U u", c, "Name");
            Assert.Empty(c.Calls);
        }

        [Fact]
        public void Resolver_double_dot_source_uses_default_schema()
        {
            var cur = new InMemorySchemaCatalog("Main");
            var other = new InMemorySchemaCatalog("OtherDb");
            int t = other.AddObject("dbo", "T", ObjectKinds.Table);
            other.AddColumn(t, "A", "int");
            var fake = new FakeCrossDbCatalog(cur).Add(other);
            CompletionAssert.Contains("SELECT t.| FROM OtherDb..T t", fake, "A");
        }
    }
}
