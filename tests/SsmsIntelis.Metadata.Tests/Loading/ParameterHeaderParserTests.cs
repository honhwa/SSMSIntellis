using System.Linq;
using SsmsIntelis.Metadata.Loading;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Loading
{
    public class ParameterHeaderParserTests
    {
        private static string Flags(string header)
        {
            var d = ParameterHeaderParser.Parse(header);
            Assert.NotNull(d);
            return string.Join(",", d.Select(kv => kv.Key + (kv.Value ? "=D" : "")).OrderBy(x => x, System.StringComparer.Ordinal));
        }

        [Fact] public void Simple_default() => Assert.Equal("@Active=D,@Id", Flags("CREATE PROCEDURE Subsidy.usp_Get @Id int, @Active bit = 1 AS SELECT @Id"));
        [Fact] public void Optional_as_before_type() => Assert.Equal("@a=D,@b,@c=D", Flags("CREATE PROC p @a AS int = 1, @b AS varchar(5), @c int = 2 AS SELECT 1"));
        [Fact] public void Optional_as_in_function() => Assert.Equal("@a,@b=D", Flags("CREATE FUNCTION f(@a AS int, @b AS int = 3) RETURNS int AS BEGIN RETURN 1 END"));
        [Fact] public void No_params_proc() => Assert.Equal("", Flags("CREATE PROC dbo.p AS SELECT @x = 1"));
        [Fact] public void No_params_function_ignores_body_variables() => Assert.Equal("", Flags("CREATE FUNCTION dbo.f() RETURNS int AS BEGIN DECLARE @a int = 1; RETURN @a END"));
        [Fact] public void Function_with_params() => Assert.Equal("@a,@b=D", Flags("CREATE FUNCTION dbo.f(@a int, @b int = 5) RETURNS int AS BEGIN RETURN @a END"));
        [Fact] public void Function_default_keyword() => Assert.Equal("@a=D", Flags("CREATE FUNCTION f (@a int = DEFAULT) RETURNS TABLE AS RETURN (SELECT @a AS x)"));
        [Fact] public void Inline_tvf_body_params_not_seen() => Assert.Equal("@a", Flags("CREATE FUNCTION f (@a int) RETURNS TABLE AS RETURN SELECT @b = 1"));
        [Fact] public void Comment_with_equals_and_comma() => Assert.Equal("@a,@b=D", Flags("CREATE PROC p @a int -- = 1, @zz int = 2\n, @b int /* = , @q */ = 3 AS SELECT 1"));
        [Fact] public void Nested_comment() => Assert.Equal("@a", Flags("CREATE PROC p /* a /* b = */ @x = */ @a int AS SELECT 1"));
        [Fact] public void String_default_with_commas_and_quotes() => Assert.Equal("@a=D,@b", Flags("CREATE PROC p @a nvarchar(10) = N'x, @c int = 4 ''', @b int AS SELECT 1"));
        [Fact] public void Negative_and_null_defaults() => Assert.Equal("@a=D,@b=D,@c", Flags("CREATE PROC p @a int = -1, @b varchar(5) = NULL, @c int AS SELECT 1"));
        [Fact] public void Decimal_and_max_types() => Assert.Equal("@a=D,@b,@c=D", Flags("CREATE PROC p @a decimal(19,4) = 1.5, @b varchar(max), @c nvarchar(max) = N'' AS SELECT 1"));
        [Fact] public void Output_and_out() => Assert.Equal("@a,@b=D,@c=D", Flags("CREATE PROC p @a int OUTPUT, @b int = 1 OUT, @c int = 2 OUTPUT AS SELECT 1"));
        [Fact] public void Readonly_table_param() => Assert.Equal("@t,@x=D", Flags("CREATE PROC p @t dbo.MyType READONLY, @x int = 0 AS SELECT 1"));
        [Fact] public void With_recompile() => Assert.Equal("@a=D", Flags("CREATE PROC p @a int = 1 WITH RECOMPILE AS SELECT @b = 2"));
        [Fact] public void Execute_as() => Assert.Equal("@a", Flags("CREATE PROC p @a int WITH EXECUTE AS OWNER AS SELECT 1"));
        [Fact] public void With_but_no_params() => Assert.Equal("", Flags("CREATE PROC p WITH RECOMPILE AS SELECT @x = 1"));
        [Fact] public void Bracketed_names() => Assert.Equal("@a=D", Flags("CREATE PROC [d@o].[p=1, @z] @a int = 1 AS SELECT 1"));
        [Fact] public void Bracketed_object_name_with_at_sign() => Assert.Equal("@id=D", Flags("CREATE PROC dbo.[we@ird] @id int = 1 AS SELECT 1"));
        [Fact] public void Default_in_parens() => Assert.Equal("@a=D,@b", Flags("CREATE PROC p @a int = (1), @b int AS SELECT 1"));
        [Fact] public void Case_insensitive_lookup() => Assert.True(ParameterHeaderParser.Parse("create proc p @Abc int = 1 as select 1")["@ABC"]);
        [Fact] public void Create_or_alter_with_schema_and_number() => Assert.Equal("@a=D", Flags("CREATE OR ALTER PROCEDURE [dbo].[p];1 @a int = 1 AS SELECT 1"));
        [Fact] public void System_variable_in_default_is_not_a_param() => Assert.Equal("@a=D,@b", Flags("CREATE PROC p @a int = @@ROWCOUNT, @b int AS SELECT 1"));
        [Fact] public void Truncated_header_drops_last_param() => Assert.Equal("@a=D", Flags("CREATE PROC p @a int = 1, @b int"));
        [Fact] public void Unterminated_string_returns_null() => Assert.Null(ParameterHeaderParser.Parse("CREATE PROC p @a nvarchar(5) = 'abc"));
        [Fact] public void Null_empty_and_garbage_return_null() { Assert.Null(ParameterHeaderParser.Parse(null)); Assert.Null(ParameterHeaderParser.Parse("")); Assert.Null(ParameterHeaderParser.Parse("))) @a = ((")); }
    }
}
