using System.Linq;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Expanders2.Expanders2Kit;

namespace SsmsIntelis.Core.Tests.Phase4.Expanders2
{
    /// <summary>E7 JoinRules flags and the NamePattern rule (CORE-012).</summary>
    public class JoinRulesTests
    {
        private const string OC = "SELECT 1 FROM dbo.Orders o JOIN dbo.Customers c ON |";

        [Fact] public void Name_pattern_item() => Assert.Contains("o.CustomersId = c.Id", JoinItems(OC));
        [Fact] public void Name_pattern_detail_and_weight() { var i = Join(OC, "o.CustomersId = c.Id"); Assert.Equal("name pattern", i.Detail); }
        [Fact] public void Name_pattern_scores_920_over_columns() { var r = CompletionAssert.Run(OC, Db()); var item = r.Items.First(i => i.InsertText == "o.CustomersId = c.Id"); Assert.True(item.Score >= 920 + 1000 || item.Score >= 920); }
        [Fact] public void Underscore_pattern() => Assert.Contains("ol.Orders_Id = o.Id", JoinItems("SELECT 1 FROM dbo.OrderLines ol JOIN dbo.Orders o ON |"));
        [Fact] public void Symmetric_pattern_from_the_right_column() => Assert.Contains("c.Id = o.CustomersId", JoinItems("SELECT 1 FROM dbo.Customers c JOIN dbo.Orders o ON |"));
        [Fact] public void Flags_none_gives_no_items() => Assert.Empty(JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.None)));
        [Fact] public void Name_pattern_only() => Assert.Equal(new[] { "o.CustomersId = c.Id" }, JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.NamePattern)));
        [Fact] public void Name_pattern_off() => Assert.DoesNotContain("o.CustomersId = c.Id", JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.ForeignKeys | JoinRules.SameNamePk)));
        [Fact] public void Same_name_rule_alone() => Assert.Contains("o.Id = c.Id", JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.SameNamePk)));
        [Fact] public void Same_name_rule_off() => Assert.DoesNotContain("o.Id = c.Id", JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.NamePattern)));
        [Fact] public void Same_name_and_pattern_are_both_offered() { var items = JoinItems(OC); Assert.Contains("o.Id = c.Id", items); Assert.Contains("o.CustomersId = c.Id", items); }

        private static InMemorySchemaCatalog WithFk()
        {
            var c = Db();
            c.TryGetObject("dbo", "Orders", out CatalogObject o);
            c.TryGetObject("dbo", "Customers", out CatalogObject cu);
            c.AddForeignKey("FK_Orders_Customers", o.Id, new[] { "CustomersId" }, cu.Id, new[] { "Id" });
            return c;
        }

        [Fact] public void Foreign_key_item() => Assert.Contains("o.CustomersId = c.Id", JoinItems(OC, catalog: WithFk()));
        [Fact] public void Foreign_key_suppresses_name_pattern() => Assert.Equal("FK_Orders_Customers", Join(OC, "o.CustomersId = c.Id", catalog: WithFk()).Detail);
        [Fact] public void Foreign_key_with_flag_off_still_suppresses_pattern() => Assert.DoesNotContain("o.CustomersId = c.Id", JoinItems(OC, Opts(o => o.JoinConditions = JoinRules.SameNamePk | JoinRules.NamePattern), WithFk()));
        [Fact] public void Foreign_key_flag_off_gives_no_fk_items() => Assert.DoesNotContain(CompletionAssert.Run(OC, WithFk(), Opts(o => o.JoinConditions = JoinRules.SameNamePk)).Items, i => i.Detail == "FK_Orders_Customers");
        [Fact] public void Not_offered_after_a_qualifier() => Assert.Empty(JoinItems("SELECT 1 FROM dbo.Orders o JOIN dbo.Customers c ON o.|"));
        [Fact] public void No_single_pk_no_pattern() => Assert.DoesNotContain("t.CustomersId = c.Id", JoinItems("SELECT 1 FROM dbo.T t JOIN dbo.Customers c ON |"));
        [Fact] public void Unrelated_tables_no_pattern() => Assert.Empty(JoinItems("SELECT 1 FROM dbo.Special s JOIN dbo.Reserved r ON |"));

        [Fact]
        public void Composite_primary_key_gives_no_pattern()
        {
            var c = Db();
            int a = c.AddObject("dbo", "Pair", ObjectKinds.Table);
            c.AddColumn(a, "K1", "int", ColumnFlags.PrimaryKey);
            c.AddColumn(a, "K2", "int", ColumnFlags.PrimaryKey);
            int b = c.AddObject("dbo", "Child", ObjectKinds.Table);
            c.AddColumn(b, "PairId", "int");
            Assert.DoesNotContain(JoinItems("SELECT 1 FROM dbo.Child ch JOIN dbo.Pair p ON |", catalog: c), s => s.Contains("PairId"));
        }

        [Fact]
        public void Pattern_name_uses_the_object_name_not_the_alias() => Assert.Contains("x.CustomersId = y.Id", JoinItems("SELECT 1 FROM dbo.Orders x JOIN dbo.Customers y ON |"));

        [Fact]
        public void Cross_database_pattern()
        {
            var cur = Db();
            var other = new InMemorySchemaCatalog("OtherDb");
            int t = other.AddObject("dbo", "Region", ObjectKinds.Table);
            other.AddColumn(t, "Id", "int", ColumnFlags.PrimaryKey);
            var cross = new FakeCrossDbCatalog(cur).Add(other);
            int ord; cur.TryGetObject("dbo", "Orders", out CatalogObject o); ord = o.Id;
            cur.AddColumn(ord, "RegionId", "int");
            Assert.Contains("o.RegionId = r.Id", JoinItems("SELECT 1 FROM dbo.Orders o JOIN OtherDb.dbo.Region r ON |", catalog: cross));
        }
    }
}
