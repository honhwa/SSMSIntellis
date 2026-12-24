using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Matching;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Completion
{
    /// <summary>"Most picked first": usage levels rank used items first on an empty filter and only break ties within a match tier on a typed filter.</summary>
    public class UsageRankingTests
    {
        /// <summary>Allocation-free test double: struct-tuple keys, ordinal ignore-case.</summary>
        private sealed class FakeUsage : IUsageScores
        {
            private sealed class Cmp : IEqualityComparer<(string, string, string)>
            {
                public bool Equals((string, string, string) x, (string, string, string) y) =>
                    string.Equals(x.Item1, y.Item1, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Item2, y.Item2, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.Item3, y.Item3, StringComparison.OrdinalIgnoreCase);

                public int GetHashCode((string, string, string) k) =>
                    StringComparer.OrdinalIgnoreCase.GetHashCode(k.Item1) * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(k.Item2) * 7
                    + (k.Item3 == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(k.Item3));
            }

            private sealed class Db : IDatabaseUsage
            {
                public readonly Dictionary<(string, string, string), int> Map = new Dictionary<(string, string, string), int>(new Cmp());
                public readonly List<(string Schema, string Name, int Level)> Objects = new List<(string, string, int)>();
                public int Count => Map.Count;
                public int ObjectCount => Objects.Count;
                public int ObjectLevel(string schema, string name) => Map.TryGetValue((schema, name, null), out int l) ? l : 0;
                public int ColumnLevel(string schema, string table, string column) => Map.TryGetValue((schema + "." + table, column, ""), out int l) ? l : 0;
                public void GetObject(int index, out string schema, out string name, out int level)
                {
                    schema = Objects[index].Schema;
                    name = Objects[index].Name;
                    level = Objects[index].Level;
                }
            }

            private readonly Dictionary<string, Db> _dbs = new Dictionary<string, Db>(StringComparer.OrdinalIgnoreCase);
            private static readonly Db EmptyDb = new Db();

            public FakeUsage Object(string db, string schema, string name, int level)
            {
                Db d = Get(db);
                d.Map[(schema, name, null)] = level;
                d.Objects.Add((schema, name, level));
                return this;
            }

            public FakeUsage Column(string db, string schema, string table, string column, int level)
            {
                Get(db).Map[(schema + "." + table, column, "")] = level;
                return this;
            }

            private Db Get(string db)
            {
                if (!_dbs.TryGetValue(db, out Db d)) _dbs[db] = d = new Db();
                return d;
            }

            public IDatabaseUsage ForDatabase(string databaseName) => _dbs.TryGetValue(databaseName, out Db d) ? d : EmptyDb;
        }

        private static InMemorySchemaCatalog Shop(params string[] tables)
        {
            var c = new InMemorySchemaCatalog("Shop");
            foreach (string t in tables) c.AddObject("dbo", t, ObjectKinds.Table);
            return c;
        }

        private static List<string> Names(CompletionResult r, CompletionItemKind kind)
        {
            var l = new List<string>();
            foreach (var i in r.Items) if (i.Kind == kind) l.Add(i.DisplayText);
            return l;
        }

        private static CompletionResult Run(string text, ISchemaCatalog cat, IUsageScores usage, int maxItems = 500) =>
            CompletionAssert.Run(text, cat, new CompletionOptions { Usage = usage, MaxItems = maxItems });

        [Fact]
        public void Empty_filter_puts_used_objects_first_by_level_then_the_plain_order()
        {
            var cat = Shop("Alpha", "Beta", "Gamma", "Delta", "Zeta");
            var usage = new FakeUsage().Object("Shop", "dbo", "Zeta", 50).Object("Shop", "dbo", "Gamma", 20);
            var plain = Names(Run("SELECT * FROM |", cat, null), CompletionItemKind.Table);
            var used = Names(Run("SELECT * FROM |", cat, usage), CompletionItemKind.Table);
            Assert.Equal(new[] { "Zeta", "Gamma" }, used.GetRange(0, 2));
            plain.Remove("Zeta");
            plain.Remove("Gamma");
            Assert.Equal(plain, used.GetRange(2, used.Count - 2));
            // Used tables precede everything else, not just the other tables.
            var r = Run("SELECT * FROM |", cat, usage);
            Assert.Equal("Zeta", r.Items[0].DisplayText);
            Assert.Equal("Gamma", r.Items[1].DisplayText);
        }

        [Theory]
        [InlineData("INSERT INTO |")]
        [InlineData("SELECT * FROM dbo.Orders o JOIN |")]
        public void Empty_filter_order_applies_to_other_object_positions(string text)
        {
            var cat = Shop("Alpha", "Zeta", "Orders");
            var r = Run(text, cat, new FakeUsage().Object("Shop", "dbo", "Zeta", 5));
            Assert.Equal("Zeta", r.Items[0].DisplayText);
        }

        [Fact]
        public void Used_item_outside_the_cached_top_K_is_offered_and_the_cache_stays_usage_free()
        {
            var names = new List<string>();
            for (int i = 1; i <= 30; i++) names.Add("T" + i.ToString("00"));
            var cat = Shop(names.ToArray());
            var plainBefore = Names(Run("SELECT * FROM |", cat, null, 3), CompletionItemKind.Table);
            var usage = new FakeUsage().Object("Shop", "dbo", "T30", 3).Object("Shop", "dbo", "T29", 2);
            Assert.DoesNotContain("T30", plainBefore);
            var r = Run("SELECT * FROM |", cat, usage, 3);
            Assert.Equal("T30", r.Items[0].DisplayText);
            Assert.Equal("T29", r.Items[1].DisplayText);
            Assert.Equal(3, r.Items.Count);
            // No duplicates, and the same catalog without usage gives the same list as before (usage is not cached).
            var distinct = new HashSet<string>();
            foreach (var i in r.Items) distinct.Add(i.DisplayText);
            Assert.Equal(3, distinct.Count);
            Assert.Equal(plainBefore, Names(Run("SELECT * FROM |", cat, null, 3), CompletionItemKind.Table));
            // A used item that is inside the cached K is not offered twice.
            var inside = Run("SELECT * FROM |", cat, new FakeUsage().Object("Shop", "dbo", plainBefore[0], 9), 50);
            int count = 0;
            foreach (var i in inside.Items) if (i.DisplayText == plainBefore[0]) count++;
            Assert.Equal(1, count);
            Assert.Equal(plainBefore[0], inside.Items[0].DisplayText);
        }

        [Fact]
        public void Typed_filter_keeps_match_quality_and_usage_breaks_ties_within_a_tier()
        {
            // SubTable: prefix. MySubTable: word start. Xsubtable: plain substring. All heavily used except SubTable.
            var cat = Shop("SubTable", "MySubTable", "Xsubtable");
            var usage = new FakeUsage().Object("Shop", "dbo", "MySubTable", 200).Object("Shop", "dbo", "Xsubtable", 200);
            var r = Run("SELECT * FROM Sub|", cat, usage);
            Assert.Equal(new[] { "SubTable", "MySubTable", "Xsubtable" }, Names(r, CompletionItemKind.Table));
        }

        [Fact]
        public void Typed_filter_usage_beats_length_inside_the_same_match_tier()
        {
            var cat = Shop("SubB", "SubAlphaLongerName", "SubC");
            var plain = Names(Run("SELECT * FROM Sub|", cat, null), CompletionItemKind.Table);
            Assert.Equal(new[] { "SubB", "SubC", "SubAlphaLongerName" }, plain);
            var usage = new FakeUsage().Object("Shop", "dbo", "SubAlphaLongerName", 1);
            Assert.Equal(new[] { "SubAlphaLongerName", "SubB", "SubC" }, Names(Run("SELECT * FROM Sub|", cat, usage), CompletionItemKind.Table));
            var usage2 = new FakeUsage().Object("Shop", "dbo", "SubAlphaLongerName", 5).Object("Shop", "dbo", "SubC", 7);
            Assert.Equal(new[] { "SubC", "SubAlphaLongerName", "SubB" }, Names(Run("SELECT * FROM Sub|", cat, usage2), CompletionItemKind.Table));
        }

        [Fact]
        public void A_much_more_used_weak_match_never_outranks_a_prefix_match()
        {
            // The typed word matches Subsidy as a prefix; Approved only weakly (substring of "ApprovedSub") or not at all.
            var cat = new InMemorySchemaCatalog("Shop");
            cat.AddObject("Subsidy", "Item", ObjectKinds.Table);
            cat.AddObject("Approved", "Item", ObjectKinds.Table);
            cat.AddObject("dbo", "Subsidy", ObjectKinds.Table);
            cat.AddObject("dbo", "ApprovedSubsidy", ObjectKinds.Table);
            cat.AddObject("dbo", "Approved", ObjectKinds.Table);
            var usage = new FakeUsage().Object("Shop", "Approved", "Item", 200).Object("Shop", "dbo", "ApprovedSubsidy", 200)
                .Object("Shop", "dbo", "Approved", 200);
            var r = Run("SELECT * FROM Sub|", cat, usage);
            Assert.Equal("Subsidy", r.Items[0].DisplayText);
            Assert.DoesNotContain("Approved", Names(r, CompletionItemKind.Table));
            Assert.Equal(new[] { "Subsidy", "ApprovedSubsidy" }, Names(r, CompletionItemKind.Table).GetRange(0, 2));
        }

        [Fact]
        public void No_item_of_a_worse_match_kind_precedes_a_better_one_of_the_same_kind_whatever_the_usage()
        {
            var catalog = Fixture.Large(3000, 4, 7);
            var rnd = new Random(42);
            var usage = new FakeUsage();
            string db = catalog.DatabaseName;
            foreach (var o in catalog.Objects)
                if (rnd.Next(3) == 0) usage.Object(db, o.Schema, o.Name, 1 + rnd.Next(UsageBoost.MaxLevel));
            int tables = 0;
            foreach (string filter in new[] { "Cus", "ord", "Sub", "item", "Pro", "tbl", "Ac" })
            {
                var r = CompletionAssert.Run("SELECT * FROM " + filter + "|", catalog, new CompletionOptions { Usage = usage, MaxItems = 2000 });
                MatchKind last = MatchKind.Exact;
                foreach (var i in r.Items)
                {
                    if (i.Kind != CompletionItemKind.Table) continue;
                    MatchKind mk = Matcher.Match(i.DisplayText.AsSpan(), filter.AsSpan());
                    Assert.True(mk <= last, "'" + i.DisplayText + "' (" + mk + ") after a " + last + " match for filter " + filter);
                    last = mk;
                    tables++;
                }
            }

            Assert.True(tables > 50, "only " + tables + " table rows checked");
        }

        [Fact]
        public void Fk_join_condition_stays_above_heavily_used_columns_after_on()
        {
            var cat = new InMemorySchemaCatalog("Shop");
            int item = cat.AddObject("Approved", "Item", ObjectKinds.Table);
            cat.AddColumn(item, "ID", "int", ColumnFlags.PrimaryKey);
            cat.AddColumn(item, "StateID", "int");
            int state = cat.AddObject("Approved", "State", ObjectKinds.Table);
            cat.AddColumn(state, "ID", "int", ColumnFlags.PrimaryKey);
            cat.AddForeignKey("FK_Item_State", item, new[] { "StateID" }, state, new[] { "ID" });
            var usage = new FakeUsage().Column("Shop", "Approved", "Item", "ID", 200).Column("Shop", "Approved", "State", "ID", 200);

            var r = Run("SELECT * FROM Approved.Item I LEFT JOIN Approved.State S ON |", cat, usage);
            Assert.Equal(CompletionItemKind.JoinCondition, r.Items[0].Kind);
            Assert.Equal("I.StateID = S.ID", r.Items[0].DisplayText);

        }

        [Fact]
        public void Columns_rank_by_usage_unqualified_and_after_a_qualifier()
        {
            var cat = new InMemorySchemaCatalog("Shop");
            int orders = cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            foreach (string c in new[] { "OrderId", "Amount", "CreatedAt", "Note" }) cat.AddColumn(orders, c, "int");
            var usage = new FakeUsage().Column("Shop", "dbo", "Orders", "Note", 10).Column("Shop", "dbo", "Orders", "Amount", 4);

            var plainCols = Names(Run("SELECT o.| FROM dbo.Orders o", cat, null), CompletionItemKind.Column);
            var qualified = Names(Run("SELECT o.| FROM dbo.Orders o", cat, usage), CompletionItemKind.Column);
            Assert.Equal(new[] { "Note", "Amount" }, qualified.GetRange(0, 2));
            plainCols.Remove("Note");
            plainCols.Remove("Amount");
            Assert.Equal(plainCols, qualified.GetRange(2, 2));

            var open = Run("SELECT | FROM dbo.Orders o", cat, usage);
            Assert.Equal("Note", open.Items[0].DisplayText);
            Assert.Equal("Amount", open.Items[1].DisplayText);

            // Typed: a prefix match still beats a used non-prefix match.
            var typed = Names(Run("SELECT o.A| FROM dbo.Orders o", cat, new FakeUsage().Column("Shop", "dbo", "Orders", "CreatedAt", 200)), CompletionItemKind.Column);
            Assert.Equal("Amount", typed[0]);
        }

        [Fact]
        public void Used_column_in_an_insert_list_comes_first()
        {
            var cat = new InMemorySchemaCatalog("Shop");
            int orders = cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            foreach (string c in new[] { "OrderId", "Amount", "Note" }) cat.AddColumn(orders, c, "int");
            var r = Run("INSERT INTO dbo.Orders (|", cat, new FakeUsage().Column("Shop", "dbo", "Orders", "Note", 3));
            Assert.Equal("Note", r.Items[0].DisplayText);
        }

        [Fact]
        public void Items_carry_the_usage_identity_only_for_catalog_objects_and_columns()
        {
            var cat = new InMemorySchemaCatalog("Shop");
            int orders = cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            cat.AddColumn(orders, "OrderId", "int");
            var r = Run("WITH c AS (SELECT 1 a) SELECT * FROM |", cat, new FakeUsage());
            foreach (var i in r.Items)
            {
                bool has = i.TryGetUsage(out UsageRef u);
                if (i.DisplayText == "Orders")
                {
                    Assert.True(has);
                    Assert.Equal(UsageGroup.Object, u.Group);
                    Assert.Equal("Shop", u.Database);
                    Assert.Equal("dbo", u.Schema);
                    Assert.Equal("Orders", u.Name);
                    Assert.Null(u.Column);
                }
                else
                {
                    Assert.False(has, i.DisplayText + " (" + i.Kind + ") must not be counted");
                }
            }

            var col = Run("SELECT o.| FROM dbo.Orders o", cat, new FakeUsage());
            Assert.True(col.Items[0].TryGetUsage(out UsageRef cu));
            Assert.Equal(UsageGroup.Column, cu.Group);
            Assert.Equal("dbo", cu.Schema);
            Assert.Equal("Orders", cu.Name);
            Assert.Equal("OrderId", cu.Column);

            // Script-local names are never counted: temp table columns.
            var temp = Run("CREATE TABLE #t (a int); SELECT t.| FROM #t t", cat, new FakeUsage());
            Assert.NotEmpty(temp.Items);
            Assert.False(temp.Items[0].TryGetUsage(out _));
            // A keyword is not counted either.
            var kw = Run("SELECT * FROM dbo.Orders |", cat, new FakeUsage());
            foreach (var i in kw.Items) if (i.Kind == CompletionItemKind.Keyword) Assert.False(i.TryGetUsage(out _));
        }

        [Fact]
        public void Cross_database_objects_use_and_report_their_own_database()
        {
            var shop = new InMemorySchemaCatalog("Shop");
            shop.AddObject("dbo", "Local", ObjectKinds.Table);
            var arch = new InMemorySchemaCatalog("Arch");
            arch.AddObject("dbo", "A_First", ObjectKinds.Table);
            arch.AddObject("dbo", "Zed", ObjectKinds.Table);
            var cat = new FakeCrossDbCatalog(shop).Add(arch);
            var usage = new FakeUsage().Object("Arch", "dbo", "Zed", 30).Object("Shop", "dbo", "Zed", 99);
            var r = Run("SELECT * FROM Arch.dbo.|", cat, usage);
            Assert.Equal("Zed", r.Items[0].DisplayText);
            Assert.True(r.Items[0].TryGetUsage(out UsageRef u));
            Assert.Equal("Arch", u.Database);
            Assert.Equal("dbo", u.Schema);
        }

        [Theory]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT * FROM Or|")]
        [InlineData("SELECT | FROM dbo.Orders o")]
        [InlineData("SELECT o.| FROM dbo.Orders o")]
        public void Empty_usage_gives_the_same_order_as_no_usage(string text)
        {
            var cat = new InMemorySchemaCatalog("Shop");
            int orders = cat.AddObject("dbo", "Orders", ObjectKinds.Table);
            cat.AddObject("dbo", "OrderLines", ObjectKinds.View);
            foreach (string c in new[] { "OrderId", "Amount", "Note" }) cat.AddColumn(orders, c, "int");
            var a = CompletionAssert.Run(text, cat, new CompletionOptions());
            var b = CompletionAssert.Run(text, cat, new CompletionOptions { Usage = new FakeUsage() });
            Assert.Equal(a.Items.Count, b.Items.Count);
            for (int i = 0; i < a.Items.Count; i++)
            {
                Assert.Equal(a.Items[i].DisplayText, b.Items[i].DisplayText);
                Assert.Equal(a.Items[i].Score, b.Items[i].Score);
                Assert.False(a.Items[i].TryGetUsage(out _));
            }
        }

        [Fact]
        public void Usage_off_is_not_affected_by_a_usage_aware_run_of_the_same_catalog()
        {
            var cat = Shop("Alpha", "Beta", "Gamma");
            var before = Names(Run("SELECT * FROM |", cat, null), CompletionItemKind.Table);
            Run("SELECT * FROM |", cat, new FakeUsage().Object("Shop", "dbo", "Gamma", 100));
            Assert.Equal(before, Names(Run("SELECT * FROM |", cat, null), CompletionItemKind.Table));
        }

        [Fact]
        public void Usage_levels_map_monotonically_and_the_bonus_scale_is_tier_safe()
        {
            Assert.Equal(0, UsageBoost.LevelOf(0));
            int prev = 0;
            for (double s = 0.5; s < 100000; s *= 1.3)
            {
                int l = UsageBoost.LevelOf(s);
                Assert.InRange(l, prev, UsageBoost.MaxLevel);
                prev = l;
            }

            Assert.Equal(0, UsageBoost.Bonus(0, false));
            Assert.Equal(201, UsageBoost.Bonus(1, false));
            Assert.Equal(400, UsageBoost.Bonus(UsageBoost.MaxLevel, false));
            Assert.Equal(400, UsageBoost.Bonus(5000, false));
            Assert.True(UsageBoost.Bonus(1, true) > 2000);
        }

        [Fact]
        public void GetCompletions_with_usage_on_still_allocates_less_than_64KB_per_call()
        {
#if NET10_0_OR_GREATER
            var catalog = Fixture.Large(10000, 10, 1);
            var usage = new FakeUsage();
            string db = catalog.DatabaseName;
            for (int i = 0; i < 200; i++) usage.Object(db, catalog.Objects[i * 37].Schema, catalog.Objects[i * 37].Name, 1 + i % 100);
            foreach (string sql in new[] { "SELECT * FROM Cus", "SELECT * FROM " })
            {
                using (var doc = new DocumentState(new StringTextSource(sql)))
                {
                    var options = new CompletionOptions { Usage = usage };
                    for (int i = 0; i < 20; i++) CompletionEngine.GetCompletions(doc, sql.Length, catalog, options);
                    const int calls = 50;
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < calls; i++) CompletionEngine.GetCompletions(doc, sql.Length, catalog, options);
                    long perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / calls;
                    Assert.True(perCall < 64 * 1024, "'" + sql + "' allocated " + perCall + " bytes per call");
                }
            }
#endif
        }
    }
}
