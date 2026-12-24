using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders2.Expanders2Kit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders2
{
    /// <summary>E5 INSERT column list (CORE-012).</summary>
    public class InsertExpanderTests
    {
        private const CompletionItemKind Tbl = CompletionItemKind.Table;

        [Fact] public void Basic_values_form() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO dbo.T|", "T", kind: Tbl));
        [Fact] public void Unqualified_name_expands() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO T|", "T", kind: Tbl));
        [Fact] public void Stops_are_the_values() => Assert.Equal(new[] { "N''", "0" }, Stops(Item("INSERT INTO dbo.T|", "T", kind: Tbl)));
        [Fact] public void Stop_names_are_columns() => Assert.Equal(new[] { "Name", "Qty" }, StopNames(Item("INSERT INTO dbo.T|", "T", kind: Tbl)));
        [Fact] public void Caret_is_at_the_end() { var i = Item("INSERT INTO dbo.T|", "T", kind: Tbl); Assert.Equal(i.InsertText.Length, i.Plan.CaretOffset); }
        [Fact] public void InsertText_equals_plan_text() { var i = Item("INSERT INTO dbo.T|", "T", kind: Tbl); Assert.Equal(i.Plan.Text, i.InsertText); Assert.False(i.CommitTabOnly); }
        [Fact] public void Identity_skipped_by_default_and_included_on_option() => Assert.Equal("T (Id, Name, Qty) VALUES (0, N'', 0)", Insert("INSERT INTO dbo.T|", "T", Opts(o => o.InsertIncludeIdentity = true), kind: Tbl));
        [Fact] public void Option_off_is_plain() { var i = Item("INSERT INTO dbo.T|", "T", Opts(o => o.ExpandInsert = false), kind: Tbl); Assert.Equal("T", i.InsertText); Assert.Null(i.Plan); }
        [Fact] public void Many_columns_use_the_multi_line_form() =>
            Assert.Equal("Wide\n(\n\tA,\n\tB,\n\tC,\n\tD,\n\tE,\n\tF\n)\nVALUES\n(\n\t0,\n\tN'',\n\t0,\n\tNEWID(),\n\t0x,\n\t''\n)", Insert("INSERT INTO dbo.Wide|", "Wide", kind: Tbl));
        [Fact] public void Multi_line_is_indented_by_the_caret_line() =>
            Assert.Equal("Wide\n\t\t(\n\t\t\tA,\n\t\t\tB,\n\t\t\tC,\n\t\t\tD,\n\t\t\tE,\n\t\t\tF\n\t\t)\n\t\tVALUES\n\t\t(\n\t\t\t0,\n\t\t\tN'',\n\t\t\t0,\n\t\t\tNEWID(),\n\t\t\t0x,\n\t\t\t''\n\t\t)", Insert("BEGIN\n\t\tINSERT INTO dbo.Wide|", "Wide", kind: Tbl));
        [Fact] public void Multi_line_stops_point_at_the_values() => Assert.Equal(new[] { "0", "N''", "0", "NEWID()", "0x", "''" }, Stops(Item("INSERT INTO dbo.Wide|", "Wide", kind: Tbl)));
        [Fact] public void Four_columns_stay_on_one_line() => Assert.Equal("Special (Keep) VALUES (0)", Insert("INSERT INTO dbo.Special|", "Special", kind: Tbl));
        [Fact] public void Next_select_gets_columns_only() { var i = Item("INSERT INTO dbo.T|\nSELECT 1, 2", "T", kind: Tbl); Assert.Equal("T (Name, Qty)", i.InsertText); Assert.Empty(i.Plan.Placeholders); }
        [Fact] public void Next_exec_gets_columns_only() => Assert.Equal("T (Name, Qty)", Insert("INSERT INTO dbo.T|\nEXEC dbo.p", "T", kind: Tbl));
        [Fact] public void Next_with_gets_columns_only() => Assert.Equal("T (Name, Qty)", Insert("INSERT INTO dbo.T|\nWITH c AS (SELECT 1 a) SELECT a FROM c", "T", kind: Tbl));
        [Fact] public void Table_hint_stays_plain() => Assert.Equal("T", Insert("INSERT INTO dbo.T| WITH (TABLOCK) SELECT 1", "T", kind: Tbl));
        [Fact] public void Existing_column_list_stays_plain() { var i = Item("INSERT INTO dbo.T| (Name) VALUES (1)", "T", kind: Tbl); Assert.Equal("T", i.InsertText); Assert.Null(i.Plan); }
        [Fact] public void Existing_open_paren_stays_plain() => Assert.Equal("T", Insert("INSERT INTO dbo.T| (", "T", kind: Tbl));
        [Fact] public void Existing_values_stays_plain() => Assert.Equal("T", Insert("INSERT INTO dbo.T| VALUES (1)", "T", kind: Tbl));
        [Fact] public void Existing_default_values_stays_plain() => Assert.Equal("T", Insert("INSERT INTO dbo.T| DEFAULT VALUES", "T", kind: Tbl));
        [Fact] public void Semicolon_follows_is_full() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO dbo.T|;", "T", kind: Tbl));
        [Fact] public void Next_statement_is_full() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO dbo.T|\nUPDATE dbo.T SET Qty = 1", "T", kind: Tbl));
        [Fact] public void Go_follows_is_full() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO dbo.T|\nGO", "T", kind: Tbl));
        [Fact] public void Insert_without_into() => Assert.Equal("T (Name, Qty) VALUES (N'', 0)", Insert("INSERT dbo.T|", "T", kind: Tbl));
        [Fact] public void Computed_rowversion_generated_hidden_graph_are_skipped() => Assert.Equal("Special (Keep) VALUES (0)", Insert("INSERT INTO dbo.Special|", "Special", Opts(o => o.InsertIncludeIdentity = true), kind: Tbl));
        [Fact] public void Identity_only_table_stays_plain() => Assert.Equal("OnlyIdentity", Insert("INSERT INTO dbo.OnlyIdentity|", "OnlyIdentity", kind: Tbl));
        [Fact] public void Identity_only_table_with_option_expands() => Assert.Equal("OnlyIdentity (Id) VALUES (0)", Insert("INSERT INTO dbo.OnlyIdentity|", "OnlyIdentity", Opts(o => o.InsertIncludeIdentity = true), kind: Tbl));
        [Fact] public void Reserved_and_spaced_columns_are_bracketed() => Assert.Equal("Reserved ([Order], [a b]) VALUES (0, N'')", Insert("INSERT INTO dbo.Reserved|", "Reserved", kind: Tbl));
        [Fact] public void View_expands() => Assert.Equal("vT (X, Y) VALUES (0, '')", Insert("INSERT INTO dbo.vT|", "vT", kind: CompletionItemKind.View));
        [Fact] public void Synonym_expands_to_target_columns() => Assert.Equal("synT (Name, Qty) VALUES (N'', 0)", Insert("INSERT INTO dbo.synT|", "synT", kind: CompletionItemKind.Synonym));

        [Fact]
        public void Type_defaults_follow_the_table() =>
            Assert.Equal("Typed\n(\n\tC0,\n\tC1,\n\tC2,\n\tC3,\n\tC4,\n\tC5,\n\tC6,\n\tC7,\n\tC8,\n\tC9,\n\tC10,\n\tC11,\n\tC12,\n\tC13,\n\tC14\n)\nVALUES\n(\n\t0,\n\t0,\n\t0,\n\t0,\n\tN'',\n\tN'',\n\tN'',\n\t'',\n\t'',\n\t'',\n\t'',\n\t0x,\n\t0x,\n\tNULL,\n\tNULL\n)",
                Insert("INSERT INTO dbo.Typed|", "Typed", kind: Tbl));

        [Fact] public void Temp_table_uses_script_columns() => Assert.Equal("#t (A, B) VALUES (0, N'')", Insert("CREATE TABLE #t (A int, B nvarchar(5));\nINSERT INTO #t|", "#t", kind: CompletionItemKind.TempTable));
        [Fact] public void Table_variable_uses_script_columns() => Assert.Equal("@tv (A, B) VALUES (0, '')", Insert("DECLARE @tv TABLE (A int, B varchar(5));\nINSERT INTO @tv|", "@tv", kind: CompletionItemKind.TableVariable));
        [Fact] public void Temp_table_before_select_gets_columns_only() => Assert.Equal("#u (A)", Insert("CREATE TABLE #u (A int);\nINSERT INTO #u|\nSELECT 1", "#u", kind: CompletionItemKind.TempTable));

        [Fact]
        public void Cross_database_uses_owner_columns()
        {
            var cur = Db();
            var other = new InMemorySchemaCatalog("OtherDb");
            int t = other.AddObject("dbo", "T", ObjectKinds.Table);          // same object id as Main.dbo.T
            other.AddColumn(t, "Id", "int", ColumnFlags.Identity | ColumnFlags.PrimaryKey);
            other.AddColumn(t, "OtherA", "int");
            other.AddColumn(t, "OtherB", "varchar(5)");
            var cross = new FakeCrossDbCatalog(cur).Add(other);
            Assert.Equal("T (OtherA, OtherB) VALUES (0, '')", Insert("INSERT INTO OtherDb.dbo.T|", "T", catalog: cross, kind: Tbl));
        }

        [Fact]
        public void Cross_database_not_ready_lists_nothing()
        {
            var cur = Db();
            var cross = new FakeCrossDbCatalog(cur).MarkNotReady("Pending");
            var r = CompletionAssert.Run("INSERT INTO Pending.dbo.|", cross);
            Assert.DoesNotContain(r.Items, i => i.Kind == Tbl);
        }

        [Fact]
        public void Plan_is_resolved_lazily_and_text_matches_plan()
        {
            var i = Item("INSERT INTO dbo.T|", "T", kind: Tbl);
            Assert.NotNull(i.Plan);
            Assert.Equal(i.Plan.Text, i.InsertText);
        }

        [Fact] public void Other_clause_does_not_use_insert_expander() => Assert.Equal("T t", Insert("SELECT * FROM dbo.T|", "T", kind: Tbl));
    }
}
