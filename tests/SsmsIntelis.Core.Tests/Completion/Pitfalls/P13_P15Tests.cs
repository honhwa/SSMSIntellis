using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion.Pitfalls
{
    /// <summary>P-13 cases shared by the tr-TR and de-DE classes.</summary>
    internal static class P13Cases
    {
        public static void Contains(string sql, string expected) => CompletionAssert.Contains(sql, expected);
    }

    public class P13_TurkishCultureTests
    {
        [Theory]
        [UseCulture("tr-TR")]
        [InlineData("select * from |", "Orders")]
        [InlineData("SELECT * FROM Stra|", "Straße")]
        [InlineData("SELECT i| FROM dbo.Invoices", "Id")]
        [InlineData("SELECT i| FROM dbo.Invoices", "InvoiceId")]
        [InlineData("SELECT i| FROM dbo.Invoices", "IsPaid")]
        [InlineData("SELECT I| FROM dbo.Invoices", "IsPaid")]
        [InlineData("SELECT * FROM INVOICES|", "Invoices")]
        [InlineData("SELECT * FROM inv|", "Invoices")]
        [InlineData("select * from dbo.|", "Orders")]
        [InlineData("SELECT s.| FROM dbo.Straße s", "StraßeId")]
        [InlineData("SELECT * FROM straße|", "Straße")]
        public void P13_turkish_culture_matches_ordinally(string sql, string expected) => P13Cases.Contains(sql, expected);

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_turkish_culture_ss_does_not_match_eszett() => CompletionAssert.DoesNotContain("SELECT * FROM STRASSE|", "Straße");

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_turkish_culture_table_variable_with_reserved_column_name()
        {
            const string sql = "DECLARE @Select TABLE ([Order] int); SELECT s.| FROM @Select s";
            CompletionAssert.Contains(sql, "Order");
            CompletionAssert.ItemInsertText(sql, "Order", "[Order]");
        }

        [Fact]
        [UseCulture("tr-TR")]
        public void P13_turkish_culture_reserved_words_get_brackets() =>
            CompletionAssert.ItemInsertText("DECLARE @t TABLE ([Select] int, [From] int); SELECT t.| FROM @t t", "Select", "[Select]");
    }

    public class P13_GermanCultureTests
    {
        [Theory]
        [UseCulture("de-DE")]
        [InlineData("select * from |", "Orders")]
        [InlineData("SELECT * FROM Stra|", "Straße")]
        [InlineData("SELECT i| FROM dbo.Invoices", "Id")]
        [InlineData("SELECT i| FROM dbo.Invoices", "InvoiceId")]
        [InlineData("SELECT i| FROM dbo.Invoices", "IsPaid")]
        public void P13_german_culture_matches_ordinally(string sql, string expected) => P13Cases.Contains(sql, expected);

        [Fact]
        [UseCulture("de-DE")]
        public void P13_german_culture_ss_does_not_match_eszett() => CompletionAssert.DoesNotContain("SELECT * FROM STRASSE|", "Straße");

        [Fact]
        [UseCulture("de-DE")]
        public void P13_german_culture_table_variable_with_reserved_column_name()
        {
            const string sql = "DECLARE @Select TABLE ([Order] int); SELECT s.| FROM @Select s";
            CompletionAssert.Contains(sql, "Order");
            CompletionAssert.ItemInsertText(sql, "Order", "[Order]");
        }
    }

    public class P14_P15Tests
    {
        // ---- P-14: multi-part names ----

        [Theory]
        [InlineData("SELECT * FROM IntelisTest.dbo.|", new[] { "Orders" })]
        [InlineData("SELECT * FROM IntelisTest..|", new[] { "Orders" })]
        [InlineData("SELECT * FROM [IntelisTest].[dbo].[Ord|", new[] { "Orders" })]
        [InlineData("SELECT * FROM Sales.|", new[] { "Orders", "Regions", "SalesPeople" })]
        [InlineData("SELECT * FROM IntelisTest.|", new[] { "dbo", "Sales", "hr" })]
        [InlineData("SELECT * FROM dbo.|", new[] { "Orders" })]
        [InlineData("SELECT * FROM sales.|", new[] { "Regions" })]
        [InlineData("SELECT * FROM hr.|", new[] { "Employees" })]
        [InlineData("SELECT * FROM intelistest.sales.|", new[] { "Regions" })]
        [InlineData("SELECT * FROM [dbo].[Ord|", new[] { "Orders" })]
        [InlineData("SELECT dbo.Orders.| FROM dbo.Orders", new[] { "OrderId" })]
        public void P14_multi_part_names_resolve(string sql, string[] expected) => CompletionAssert.Contains(sql, expected);

        [Fact]
        public void P14_bracketed_filter_inserts_bracketed_name() =>
            CompletionAssert.ItemInsertText("SELECT * FROM [IntelisTest].[dbo].[Ord|", "Orders", "[Orders] o");

        [Theory]
        [InlineData("SELECT * FROM Northwind.dbo.|")]
        [InlineData("SELECT * FROM srv.IntelisTest.dbo.|")]
        [InlineData("SELECT * FROM [My]]Db].dbo.|")]
        [InlineData("SELECT * FROM Northwind.|")]
        [InlineData("SELECT * FROM Northwind..|")]
        public void P14_other_database_or_linked_server_gives_nothing_without_error(string sql) => CompletionAssert.Empty(sql);

        // ---- P-15: new built-in functions come from the catalog data ----

        [Theory]
        [InlineData("SELECT * FROM GENERATE_|", new[] { "GENERATE_SERIES" })]
        [InlineData("SELECT DATE_BU|", new[] { "DATE_BUCKET" })]
        [InlineData("SELECT JSON_OBJ|", new[] { "JSON_OBJECT", "JSON_OBJECTAGG" })]
        [InlineData("SELECT GREA|", new[] { "GREATEST" })]
        [InlineData("SELECT @@ROW|", new[] { "@@ROWCOUNT" })]
        [InlineData("SELECT * FROM generate_|", new[] { "GENERATE_SERIES" })]
        [InlineData("SELECT date_bu|", new[] { "DATE_BUCKET" })]
        [InlineData("SELECT JSON_ARRAYA|", new[] { "JSON_ARRAYAGG" })]
        [InlineData("SELECT LEAS|", new[] { "LEAST" })]
        [InlineData("SELECT STRING_AG|", new[] { "STRING_AGG" })]
        [InlineData("SELECT * FROM STRING_SP|", new[] { "STRING_SPLIT" })]
        [InlineData("SELECT @@TRANC|", new[] { "@@TRANCOUNT" })]
        public void P15_new_builtin_names_complete(string sql, string[] expected) => CompletionAssert.Contains(sql, expected);
    }
}
