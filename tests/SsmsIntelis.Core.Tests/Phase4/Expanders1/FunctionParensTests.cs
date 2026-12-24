using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders1.ExpandersKit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>E3 function parentheses (CORE-011).</summary>
    public class FunctionParensTests
    {
        [Fact] public void Scalar_function_gets_parens() => Assert.Equal("GETDATE()", Insert("SELECT GETD|", "GETDATE"));

        [Fact]
        public void Caret_is_before_close_paren()
        {
            CompletionItem item = Item("SELECT ISNU|", "ISNULL");
            Assert.NotNull(item.Plan);
            Assert.Equal("ISNULL()", item.Plan.Text);
            Assert.Equal(item.InsertText.Length - 1, item.Plan.CaretOffset);
            Assert.Empty(item.Plan.Placeholders);
            Assert.False(item.CommitTabOnly);
        }

        [Fact] public void Aggregate_gets_parens() => Assert.Equal("COUNT()", Insert("SELECT COU|", "COUNT"));
        [Fact] public void Window_function_gets_parens() => Assert.Equal("ROW_NUMBER()", Insert("SELECT ROW_NUM|", "ROW_NUMBER"));
        [Fact] public void No_parentheses_function_stays_plain() => Assert.Equal("CURRENT_TIMESTAMP", Insert("SELECT CURRENT_TIMES|", "CURRENT_TIMESTAMP"));
        [Fact] public void No_parentheses_function_has_no_plan() => Assert.Null(Item("SELECT CURRENT_TIMES|", "CURRENT_TIMESTAMP").Plan);
        [Fact] public void Existing_paren_after_caret_stays_plain() => Assert.Equal("COUNT", Insert("SELECT COUN|(*)", "COUNT"));
        [Fact] public void Existing_paren_after_space_stays_plain() => Assert.Equal("GETDATE", Insert("SELECT GETD| ()", "GETDATE"));
        [Fact] public void Option_off() => Assert.Equal("GETDATE", Insert("SELECT GETD|", "GETDATE", Opts(o => o.AddFunctionParentheses = false)));
        [Fact] public void Rowset_function_gets_parens() => Assert.Equal("STRING_SPLIT()", Insert("SELECT * FROM STRING_SP|", "STRING_SPLIT"));
        [Fact] public void User_scalar_function_gets_parens() => Assert.Equal("dbo.fnFullName()", Insert("SELECT fnFull|", "fnFullName"));
        [Fact] public void User_scalar_function_after_schema_gets_parens() => Assert.Equal("fnFullName()", Insert("SELECT dbo.fnFull|", "fnFullName"));
        [Fact] public void User_table_function_gets_parens() => Assert.Equal("fnOrdersByCustomer()", Insert("SELECT * FROM dbo.fnOrdersBy|", "fnOrdersByCustomer"));
        [Fact] public void User_function_caret_before_close() => Assert.Equal("fnOrdersByCustomer".Length + 1, Item("SELECT * FROM dbo.fnOrdersBy|", "fnOrdersByCustomer").Plan.CaretOffset);
        [Fact] public void Existing_paren_blocks_user_function() => Assert.Equal("fnOrdersByCustomer", Insert("SELECT * FROM dbo.fnOrdersBy|(1)", "fnOrdersByCustomer"));
        [Fact] public void Keywords_get_no_parens() => Assert.Null(Item("SELECT * FROM dbo.Customers WHE|", "WHERE").Plan);
        // SSMS-004 decision (2026-12-23): functions known to take no parameters get the caret after ")".
        [Theory]
        [InlineData("SELECT GETD|", "GETDATE")]
        [InlineData("SELECT SYSDATET|", "SYSDATETIME")]
        [InlineData("SELECT NEWI|", "NEWID")]
        [InlineData("SELECT P|", "PI")]
        [InlineData("SELECT ROW_NUM|", "ROW_NUMBER")]
        [InlineData("SELECT SCOPE_IDENT|", "SCOPE_IDENTITY")]
        public void Zero_arg_builtin_caret_after_close(string text, string name)
        {
            CompletionItem item = Item(text, name);
            Assert.Equal(name + "()", item.Plan.Text);
            Assert.Equal(item.Plan.Text.Length, item.Plan.CaretOffset);
            Assert.Empty(item.Plan.Placeholders);
        }

        [Theory]
        [InlineData("SELECT COU|", "COUNT")]
        [InlineData("SELECT ISNU|", "ISNULL")]
        [InlineData("SELECT RAN|", "RAND")]          // optional argument → inside
        [InlineData("SELECT DB_NA|", "DB_NAME")]
        [InlineData("SELECT DATEAD|", "DATEADD")]
        public void Builtin_with_parameters_caret_inside(string text, string name)
        {
            CompletionItem item = Item(text, name);
            Assert.Equal(item.Plan.Text.Length - 1, item.Plan.CaretOffset);
        }

        [Fact]
        public void User_function_with_parameters_caret_inside()
        {
            CompletionItem item = Item("SELECT dbo.fnFull|", "fnFullName");
            Assert.Equal(item.Plan.Text.Length - 1, item.Plan.CaretOffset);
        }

        private static InMemorySchemaCatalog FnCatalog()
        {
            var c = new InMemorySchemaCatalog("Fn");
            c.AddObject("dbo", "fnNow", SsmsIntelis.Core.Catalog.ObjectKinds.ScalarFunction);
            int two = c.AddObject("dbo", "fnTwo", SsmsIntelis.Core.Catalog.ObjectKinds.ScalarFunction);
            c.AddParameter(two, "@a", "int");
            c.AddParameter(two, "@b", "int");
            return c;
        }

        [Fact]
        public void User_function_without_parameters_caret_after_close()
        {
            CompletionItem item = Item("SELECT dbo.fnNo|", "fnNow", catalog: FnCatalog());
            Assert.Equal("fnNow()", item.Plan.Text);
            Assert.Equal(item.Plan.Text.Length, item.Plan.CaretOffset);
        }

        [Fact]
        public void Unqualified_user_function_without_parameters_caret_after_close()
        {
            CompletionItem item = Item("SELECT fnNo|", "fnNow", catalog: FnCatalog());
            Assert.EndsWith("fnNow()", item.Plan.Text);
            Assert.Equal(item.Plan.Text.Length, item.Plan.CaretOffset);
        }

        [Fact]
        public void User_function_with_parameters_in_custom_catalog_caret_inside()
        {
            CompletionItem item = Item("SELECT dbo.fnTw|", "fnTwo", catalog: FnCatalog());
            Assert.Equal(item.Plan.Text.Length - 1, item.Plan.CaretOffset);
        }

        [Fact]
        public void Insert_text_equals_plan_text_for_zero_arg()
        {
            CompletionItem item = Item("SELECT GETD|", "GETDATE");
            Assert.Equal("GETDATE()", item.InsertText);
            Assert.Equal(item.InsertText, item.Plan.Text);
        }

        [Fact] public void Table_function_has_no_alias() => Assert.Equal("fnOrdersByCustomer()", Insert("SELECT * FROM dbo.fnOrdersBy|", "fnOrdersByCustomer"));
    }
}
