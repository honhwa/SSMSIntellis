using System.Linq;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders2.Expanders2Kit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders2
{
    /// <summary>E6 EXEC parameters (CORE-012, D-029.4).</summary>
    public class ExecExpanderTests
    {
        private const CompletionItemKind Proc = CompletionItemKind.Procedure;

        [Fact] public void Basic_form() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("EXEC dbo.p|", "p", kind: Proc));
        [Fact] public void Execute_keyword() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("EXECUTE dbo.p|", "p", kind: Proc));
        [Fact] public void Unqualified_default_schema() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("EXEC p|", "p", kind: Proc));
        [Fact] public void Stops_are_values() => Assert.Equal(new[] { "0", "DEFAULT", "@c" }, Stops(Item("EXEC dbo.p|", "p", kind: Proc)));
        [Fact] public void Stop_names_are_parameters() => Assert.Equal(new[] { "@a", "@b", "@c" }, StopNames(Item("EXEC dbo.p|", "p", kind: Proc)));
        [Fact] public void Caret_at_the_end() { var i = Item("EXEC dbo.p|", "p", kind: Proc); Assert.Equal(i.InsertText.Length, i.Plan.CaretOffset); Assert.False(i.CommitTabOnly); }
        [Fact] public void Return_value_assignment() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("DECLARE @rc int;\nEXEC @rc = dbo.p|", "p", kind: Proc));
        [Fact] public void Execute_as_gives_nothing() => Assert.DoesNotContain(CompletionAssert.Run("EXECUTE AS USER = |", Db()).Items, i => i.Kind == Proc && i.InsertText.Contains("@"));
        [Fact] public void Existing_arguments_stay_plain() { var i = Item("EXEC dbo.p| @a = 1", "p", kind: Proc); Assert.Equal("p", i.InsertText); Assert.Null(i.Plan); }
        [Fact] public void No_parameters_stay_plain() { var i = Item("EXEC dbo.noargs|", "noargs", kind: Proc); Assert.Equal("noargs", i.InsertText); Assert.Null(i.Plan); }
        [Fact] public void Option_off() { var i = Item("EXEC dbo.p|", "p", Opts(o => o.ExpandExec = false), kind: Proc); Assert.Equal("p", i.InsertText); Assert.Null(i.Plan); }
        [Fact] public void Other_schema_is_unqualified_text_after_dot() => Assert.Equal("p @z = 0", Insert("EXEC Sales.p|", "p", kind: Proc));
        [Fact] public void Other_schema_unqualified_typing_qualifies() => Assert.Equal("Sales.p @z = 0", CompletionAssert.Run("EXEC p|", Db()).Items.First(i => i.Kind == Proc && i.Detail == "Sales").InsertText);
        [Fact] public void Four_parameters_one_line() => Assert.Equal("four @a = 0, @b = 0, @c = 0, @d = 0", Insert("EXEC dbo.four|", "four", kind: Proc));
        [Fact] public void Five_parameters_multi_line() => Assert.Equal("five\n\t@v1 = 0,\n\t@v2 = 0,\n\t@v3 = 0,\n\t@v4 = 0,\n\t@v5 = 0", Insert("EXEC dbo.five|", "five", kind: Proc));
        [Fact] public void Multi_line_follows_the_caret_indent() => Assert.Equal("five\n    \t@v1 = 0,\n    \t@v2 = 0,\n    \t@v3 = 0,\n    \t@v4 = 0,\n    \t@v5 = 0", Insert("BEGIN\n    EXEC dbo.five|", "five", kind: Proc));
        [Fact] public void Six_parameters_with_default_and_output() => Assert.Equal("many\n\t@p1 = 0,\n\t@p2 = NEWID(),\n\t@p3 = '',\n\t@p4 = DEFAULT,\n\t@p5 = 0x,\n\t@p6 = @p6 OUTPUT", Insert("EXEC dbo.many|", "many", kind: Proc));
        [Fact] public void Output_suffix_is_outside_the_stop() { var i = Item("EXEC dbo.many|", "many", kind: Proc); var last = i.Plan.Placeholders[5]; Assert.Equal("@p6", i.Plan.Text.Substring(last.Start, last.Length)); Assert.EndsWith(" OUTPUT", i.Plan.Text); }
        [Fact] public void Unknown_type_gets_null() => Assert.Equal("usesTvp @rows = NULL", Insert("EXEC dbo.usesTvp|", "usesTvp", kind: Proc));
        [Fact] public void Next_statement_is_still_expanded() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("EXEC dbo.p|\nSELECT 1", "p", kind: Proc));
        [Fact] public void Semicolon_after_is_still_expanded() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("EXEC dbo.p|;", "p", kind: Proc));
        [Fact] public void System_procedure_uses_system_parameters()
        {
            var i = Item("EXEC sys.sp_help|", "sp_help", kind: Proc);
            Assert.StartsWith("sp_help @", i.InsertText);
            Assert.NotNull(i.Plan);
            Assert.NotEmpty(i.Plan.Placeholders);
        }

        [Fact]
        public void Cross_database_procedure_uses_owner_parameters()
        {
            var cur = Db();
            var other = new SsmsIntelis.TestKit.InMemorySchemaCatalog("OtherDb");
            int p = other.AddObject("dbo", "p", SsmsIntelis.Core.Catalog.ObjectKinds.Procedure);   // same id as Main.dbo.T (1)
            other.AddParameter(p, "@x", "varchar(5)");
            other.AddParameter(p, "@y", "datetime", false, true);
            var cross = new FakeCrossDbCatalog(cur).Add(other);
            Assert.Equal("p @x = '', @y = DEFAULT", Insert("EXEC OtherDb.dbo.p|", "p", catalog: cross, kind: Proc));
        }

        [Fact] public void Exec_in_insert_exec() => Assert.Equal("p @a = 0, @b = DEFAULT, @c = @c OUTPUT", Insert("INSERT INTO dbo.T (Name) EXEC dbo.p|", "p", kind: Proc));
        [Fact] public void Not_applied_to_tables_in_exec_target_after_select() => Assert.Null(Item("SELECT * FROM dbo.T|", "T", kind: CompletionItemKind.Table).Plan);
    }
}
