using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Expanders;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders1.ExpandersKit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders1
{
    /// <summary>E1 alias insertion (CORE-011).</summary>
    public class AliasTests
    {
        private static readonly string[] Prefixes = { "tbl", "vw" };

        [Fact] public void From_table_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|", "Orders"));
        [Fact] public void From_table_multiword_alias() => Assert.Equal("OrderLines ol", Insert("SELECT * FROM Ord|", "OrderLines"));
        [Fact] public void Join_table_gets_alias() => Assert.Equal("Products p", Insert("SELECT * FROM dbo.Customers c JOIN Prod|", "Products"));
        [Fact] public void Duplicate_alias_gets_number() => Assert.Equal("Orders o1", Insert("SELECT * FROM dbo.Orders o JOIN dbo.Ord|", "Orders"));
        [Fact] public void Duplicate_alias_after_comma_gets_number() => Assert.Equal("Orders o1", Insert("SELECT * FROM dbo.Orders o, dbo.Ord|", "Orders"));
        [Fact] public void Second_duplicate_gets_next_number() => Assert.Equal("Orders o2", Insert("SELECT * FROM dbo.Orders o JOIN dbo.Orders o1 ON 1=1 JOIN dbo.Ord|", "Orders"));
        [Fact] public void Comma_source_gets_alias() => Assert.Equal("Products p", Insert("SELECT * FROM dbo.Customers c, dbo.Prod|", "Products"));
        [Fact] public void Existing_alias_no_alias() => Assert.Equal("Orders", Insert("SELECT * FROM dbo.Ord| o", "Orders"));
        [Fact] public void Existing_as_alias_no_alias() => Assert.Equal("Orders", Insert("SELECT * FROM dbo.Ord| AS o", "Orders"));
        [Fact] public void Update_target_no_alias() => Assert.Equal("Orders", Insert("UPDATE dbo.Ord|", "Orders"));
        [Fact] public void Delete_target_no_alias() => Assert.Equal("Orders", Insert("DELETE FROM dbo.Ord|", "Orders"));
        [Fact] public void Insert_target_no_alias() => Assert.Equal("Orders", Insert("INSERT INTO dbo.Ord|", "Orders", Opts(o => o.ExpandInsert = false)));
        [Fact] public void Member_position_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM dbo.Ord|", "Orders"));
        [Fact] public void Schema_qualified_default_schema_other() => Assert.Equal("Orders so", Insert("SELECT * FROM Sales.Ord|", "Orders"));
        [Fact] public void Other_schema_insert_keeps_schema() => Assert.Equal("Sales.Regions sr", Insert("SELECT * FROM Regio|", "Regions"));
        [Fact] public void Include_as() => Assert.Equal("Orders AS o", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.IncludeAs = true)));
        [Fact] public void Alias_disabled() => Assert.Equal("Orders", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.Enabled = false)));
        [Fact] public void Prefix_ignored_by_default() => Assert.Equal("TBL_Contact c", Insert("SELECT * FROM TBL_Con|", "TBL_Contact"));
        [Fact] public void No_prefixes_keeps_words() => Assert.Equal("TBL_Contact tc", Insert("SELECT * FROM TBL_Con|", "TBL_Contact", Opts(o => o.Alias.IgnorePrefixes = new string[0])));
        [Fact] public void View_alias() => Assert.Equal("vCustomerOrders vco", Insert("SELECT * FROM vCust|", "vCustomerOrders"));
        [Fact] public void Synonym_alias() => Assert.Equal("Cust c", Insert("SELECT * FROM Cust|", "Cust", kind: CompletionItemKind.Synonym));
        [Fact] public void Custom_schema_name_wins() => Assert.Equal("Orders ord", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.Custom = new System.Collections.Generic.Dictionary<string, string> { ["dbo.Orders"] = "ord" })));
        [Fact] public void Custom_name_only() => Assert.Equal("Orders zz", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.Custom = new System.Collections.Generic.Dictionary<string, string> { ["Orders"] = "zz" })));
        [Fact] public void Custom_schema_key_beats_name_key() => Assert.Equal("Orders a1", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.Custom = new System.Collections.Generic.Dictionary<string, string> { ["Orders"] = "zz", ["dbo.Orders"] = "a1" })));
        [Fact] public void Custom_other_schema_not_used() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|", "Orders", Opts(o => o.Alias.Custom = new System.Collections.Generic.Dictionary<string, string> { ["Sales.Orders"] = "zz" })));

        [Fact] public void Cte_alias() => Assert.Equal("Cte c", Insert("WITH Cte AS (SELECT 1 AS x) SELECT * FROM Ct|", "Cte"));
        [Fact] public void Temp_table_alias() => Assert.Equal("#Orders o", Insert("CREATE TABLE #Orders (id int); SELECT * FROM #Or|", "#Orders"));
        [Fact] public void Table_variable_alias() => Assert.Equal("@t t", Insert("DECLARE @t TABLE (id int); SELECT * FROM @|", "@t"));

        [Fact] public void Next_where_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord| WHERE 1=1", "Orders"));
        [Fact] public void Next_join_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord| INNER JOIN dbo.Customers c ON 1=1", "Orders"));
        [Fact] public void Next_comma_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|, dbo.Products", "Orders"));
        [Fact] public void Next_close_paren_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM (SELECT 1 AS x FROM Ord|) q", "Orders"));
        [Fact] public void Next_semicolon_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|;", "Orders"));
        [Fact] public void Next_go_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|\nGO\n", "Orders"));
        [Fact] public void Next_statement_start_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM Ord|\nSELECT 1", "Orders"));
        [Fact] public void Next_other_word_no_alias() => Assert.Equal("Orders", Insert("SELECT * FROM Ord| x WHERE 1=1", "Orders"));
        [Fact] public void Next_on_gets_alias() => Assert.Equal("Orders o", Insert("SELECT * FROM dbo.Customers c JOIN Ord| ON 1=1", "Orders"));

        private static CompletionOptions Upper(Action<CompletionOptions> more = null) => Opts(o => { o.Alias.Case = AliasCase.Upper; more?.Invoke(o); });
        private static AliasOptions UpperAlias() => new AliasOptions { Case = AliasCase.Upper };

        // Owner request 2026-12-28: the schema's first letter starts the alias, except dbo.
        private static string Upper(string schema, string name, System.Collections.Generic.List<string> used = null) =>
            AliasGenerator.Generate(schema, name, UpperAlias(), used);

        [Fact] public void Schema_prefix_owner_example()
        {
            var used = new System.Collections.Generic.List<string>();
            string Next(string schema, string name) { string a = Upper(schema, name, used); used.Add(a); return a; }
            Assert.Equal("AI", Next("Approved", "Item"));
            Assert.Equal("APGI", Next("Approved", "PaymentGroup.Item"));
            Assert.Equal("APGIL", Next("Approved", "PaymentGroup.Item.Line"));
            Assert.Equal("MPGI", Next("MiddleLayer", "PaymentGroup.Item"));
            Assert.Equal("FA", Next("Finances", "Accounting"));
            Assert.Equal("MPGI1", Next("MiddleLayer", "PaymentGroup.Item")); // same table twice still numbers
        }

        // Owner request 2026-12-28: a keyword alias first drops the schema initial, then numbers.
        [Fact] public void Schema_prefix_keyword_drops_initial() => Assert.Equal("S", Upper("Approved", "State"));
        [Fact] public void Schema_prefix_keyword_then_numbers() =>
            Assert.Equal("S1", Upper("Approved", "State", new System.Collections.Generic.List<string> { "S" }));
        [Fact] public void Schema_prefix_keyword_insert() => Assert.Equal("State s", AliasGenerator.Compose("State", "Approved", "State", new AliasOptions(), null));
        [Fact] public void Schema_prefix_non_keyword_kept() => Assert.Equal("AI", Upper("Approved", "Item"));

        [Fact] public void Schema_prefix_not_for_dbo_or_no_schema()
        {
            Assert.Equal("SOH", Upper("dbo", "SalesOrderHeader"));
            Assert.Equal("SOH", Upper("DBO", "SalesOrderHeader"));
            Assert.Equal("SOH", Upper(null, "SalesOrderHeader"));
            Assert.Equal("T", Upper(null, "#temp"));
        }

        [Fact] public void Schema_prefix_can_be_turned_off() =>
            Assert.Equal("PGI", AliasGenerator.Generate("Approved", "PaymentGroup.Item", new AliasOptions { Case = AliasCase.Upper, SchemaPrefix = false }, null));

        [Fact] public void Schema_prefix_does_not_change_custom_alias() =>
            Assert.Equal("x", AliasGenerator.Generate("Approved", "Item",
                new AliasOptions { Custom = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase) { ["Approved.Item"] = "x" } }, null));

        [Fact] public void Schema_prefix_lower_case_and_insert_text() =>
            Assert.Equal("Item ai", AliasGenerator.Compose("Item", "Approved", "Item", new AliasOptions(), null));
        private static System.Collections.Generic.List<string> Used(params string[] s) => new System.Collections.Generic.List<string>(s);

        [Fact] public void Upper_case_alias() => Assert.Equal("Item SI", AliasGenerator.Compose("Item", "Subsidy", "Item", UpperAlias(), null));
        [Fact] public void Upper_case_multiword() => Assert.Equal("OrderLines OL", Insert("SELECT * FROM Ord|", "OrderLines", Upper()));
        [Fact] public void Upper_case_prefix_ignored() => Assert.Equal("TBL_Contact C", Insert("SELECT * FROM TBL_Con|", "TBL_Contact", Upper()));
        [Fact] public void Upper_case_with_as() => Assert.Equal("Orders AS O", Insert("SELECT * FROM Ord|", "Orders", Upper(o => o.Alias.IncludeAs = true)));
        [Fact] public void Upper_collides_with_existing_lower() => Assert.Equal("Orders O1", Insert("SELECT * FROM dbo.Orders o JOIN dbo.Ord|", "Orders", Upper()));
        [Fact] public void Upper_custom_alias_kept_as_typed() => Assert.Equal("Orders ord", Insert("SELECT * FROM Ord|", "Orders", Upper(o => o.Alias.Custom = new System.Collections.Generic.Dictionary<string, string> { ["Orders"] = "ord" })));
        [Fact] public void Lower_is_default() => Assert.Equal(AliasCase.Lower, new AliasOptions().Case);
        [Fact] public void Clone_keeps_case() => Assert.Equal(AliasCase.Upper, new CompletionOptions { Alias = UpperAlias() }.Clone().Alias.Case);

        [Theory]
        [InlineData("Account_Summary", "AS1")]
        [InlineData("Orders_Numbers", "ON1")]
        [InlineData("Inventory_Foo", "IF1")]
        [InlineData("Group_By", "GB")]
        [InlineData("Tbl_Orders_Rows", "OR1")]
        [InlineData("Total_Orders", "TO1")]
        public void Upper_reserved_words_are_avoided(string name, string expected)
            => Assert.Equal(expected, AliasGenerator.Generate(null, name, UpperAlias(), null));

        [Fact] public void Upper_unique_against_used_ignores_case() => Assert.Equal("I1", AliasGenerator.Generate(null, "Item", UpperAlias(), Used("i")));
        [Fact] public void Lower_unique_against_used_upper_ignores_case() => Assert.Equal("i1", AliasGenerator.Generate(null, "Item", new AliasOptions(), Used("I")));
        [Fact] public void Upper_compose() => Assert.Equal("dbo.Item I", AliasGenerator.Compose("dbo.Item", "dbo", "Item", UpperAlias(), null));

        [Fact]
        [UseCulture("tr-TR")]
        public void Upper_turkish_culture_stays_ascii() => Assert.Equal("Invoices I", Insert("SELECT * FROM Invo|", "Invoices", Upper()));

        [Fact] public void Select_clause_has_no_alias_on_columns() => Assert.Equal("OrderId", Insert("SELECT Ord| FROM dbo.Orders", "OrderId"));

        [Fact]
        [UseCulture("tr-TR")]
        public void Turkish_culture_I_names() => Assert.Equal("Invoices i", Insert("SELECT * FROM Invo|", "Invoices"));

        [Fact]
        [UseCulture("tr-TR")]
        public void Turkish_culture_prefix_match_is_ordinal_ignore_case()
            => Assert.Equal("i", AliasGenerator.Generate(null, "TBLInv", new AliasOptions { IgnorePrefixes = new[] { "tbl" } }, null));

        [Fact]
        [UseCulture("tr-TR")]
        public void Turkish_culture_uppercase_I_lowers_to_i() => Assert.Equal("ii", AliasGenerator.Derive("InvoiceItems".AsSpan(), Prefixes));

        [Fact] public void Sharp_s_name_alias() => Assert.Equal("Straße s", Insert("SELECT * FROM Stra|", "Straße"));
        [Fact] public void Sharp_s_derive_words() => Assert.Equal("si", AliasGenerator.Derive("StraßeId".AsSpan(), Prefixes));

        // ------------------------------------------------------------------ algorithm (phase4.md section 4 examples)

        [Theory]
        [InlineData("MixedCase", "mc")]
        [InlineData("SalesOrderHeader", "soh")]
        [InlineData("Common.PaymentGroup.PaymentCalculation", "cpgpc")]
        [InlineData("#Orders", "o")]
        [InlineData("##Orders", "o")]
        [InlineData("@Lines", "l")]
        [InlineData("Is", "i")]
        [InlineData("On", "o")]
        [InlineData("Order", "o")]
        [InlineData("XMLData", "xd")]
        [InlineData("order_line-item", "oli")]
        [InlineData("Sales2024Data", "sd")]
        [InlineData("2024", "t")]
        [InlineData("___", "t")]
        [InlineData("a", "a")]
        [InlineData("tblOrders", "o")]
        [InlineData("TBL_Contact", "c")]
        [InlineData("vw_Sales_Totals", "st")]
        [InlineData("tbl", "t")]
        public void Derive(string name, string expected) => Assert.Equal(expected, AliasGenerator.Derive(name.AsSpan(), Prefixes));

        [Fact] public void Derive_without_prefixes_keeps_prefix_word() => Assert.Equal("tc", AliasGenerator.Derive("TBL_Contact".AsSpan(), null));

        [Fact]
        public void Generate_reserved_alias_gets_number()
            => Assert.Equal("as1", AliasGenerator.Generate(null, "Account_Summary", new AliasOptions(), null));

        [Fact]
        public void Generate_reserved_alias_after_number_skips_used()
            => Assert.Equal("as2", AliasGenerator.Generate(null, "Account_Summary", new AliasOptions(), new System.Collections.Generic.List<string> { "as1" }));

        [Fact]
        public void Generate_conflict_is_case_insensitive()
            => Assert.Equal("o1", AliasGenerator.Generate(null, "Orders", new AliasOptions(), new System.Collections.Generic.List<string> { "O" }));
    }
}
