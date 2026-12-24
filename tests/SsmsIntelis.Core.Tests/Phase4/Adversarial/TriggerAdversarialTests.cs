using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.TestKit;
using Xunit;
using static SsmsIntelis.Core.Tests.Phase4.Adversarial.AdversarialKit;

namespace SsmsIntelis.Core.Tests.Phase4.Adversarial
{
    /// <summary>Trigger names (CORE-010) in hostile positions: strings, comments, CREATE, ordinary object lists.</summary>
    public class TriggerAdversarialTests
    {
        private sealed class TriggerCatalog : ISchemaCatalog
        {
            private readonly CatalogObject[] _objects =
            {
                new CatalogObject(1, "dbo", "T", ObjectKinds.Table),
                new CatalogObject(2, "dbo", "trg_A", ObjectKinds.Trigger, -1, "dbo.T"),
                new CatalogObject(3, "dbo", "trg x", ObjectKinds.Trigger, -1, "dbo.T"),
                new CatalogObject(4, "Sales", "trg_B", ObjectKinds.Trigger, -1, "Sales.Orders"),
                new CatalogObject(5, string.Empty, "trg_ddl", ObjectKinds.Trigger, -1, "DATABASE"),
            };

            public string DatabaseName => "Db";
            public string DefaultSchema => "dbo";
            public IReadOnlyList<string> Databases => new[] { "Db" };
            public IReadOnlyList<string> Schemas => new[] { "dbo", "Sales" };
            public IReadOnlyList<CatalogObject> Objects => _objects;
            public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj) { obj = default; return false; }
            public IReadOnlyList<CatalogColumn> GetColumns(int objectId) => new CatalogColumn[0];
            public IReadOnlyList<CatalogParameter> GetParameters(int objectId) => new CatalogParameter[0];
            public IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => new CatalogForeignKey[0];
        }

        private static readonly ISchemaCatalog Cat = new TriggerCatalog();

        [Theory]
        [InlineData("DISABLE TRIGGER '|'")]
        [InlineData("DISABLE TRIGGER 'trg|'")]
        [InlineData("-- DISABLE TRIGGER |")]
        [InlineData("/* ENABLE TRIGGER | */")]
        [InlineData("SELECT 'ENABLE TRIGGER |'")]
        public void Trigger_nothing_in_strings_and_comments(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret, Cat);

        [Theory]
        [InlineData("CREATE TRIGGER |")]
        [InlineData("CREATE OR ALTER TRIGGER |")]
        public void Trigger_create_names_a_new_object_so_nothing_is_offered(string sqlWithCaret) => CompletionAssert.Empty(sqlWithCaret, Cat);

        [Theory]
        [InlineData("SELECT * FROM |")]
        [InlineData("SELECT * FROM dbo.|")]
        [InlineData("EXEC |")]
        [InlineData("SELECT |")]
        [InlineData("INSERT INTO |")]
        public void Trigger_never_leaks_into_ordinary_object_lists(string sqlWithCaret) =>
            CompletionAssert.DoesNotContain(sqlWithCaret, Cat, "trg_A", "trg x", "trg_B", "trg_ddl");

        [Fact] public void Trigger_after_enable_lists_triggers_but_no_tables() { CompletionAssert.Contains("ENABLE TRIGGER |", Cat, "trg_A", "trg_B", "trg_ddl"); CompletionAssert.DoesNotContain("ENABLE TRIGGER |", Cat, "T"); }
        [Fact] public void Trigger_name_needing_brackets_is_bracketed() => Assert.Equal("[trg x]", Insert("DISABLE TRIGGER |", "trg x", Cat));
        [Fact] public void Trigger_other_schema_is_qualified() => Assert.Equal("Sales.trg_B", Insert("DISABLE TRIGGER |", "trg_B", Cat));
        [Fact] public void Trigger_after_on_lists_tables_and_not_triggers() { CompletionAssert.Contains("DISABLE TRIGGER trg_A ON |", Cat, "T"); CompletionAssert.DoesNotContain("DISABLE TRIGGER trg_A ON |", Cat, "trg_A", "trg_B"); }
        [Fact] public void Trigger_after_on_offers_database_and_all() => CompletionAssert.Contains("DISABLE TRIGGER trg_A ON |", Cat, "DATABASE", "ALL");
        [Fact] public void Trigger_filter_is_ordinal_ignore_case() => CompletionAssert.Contains("DISABLE TRIGGER TRG_|", Cat, "trg_A", "trg_B");
        [Fact] public void Trigger_items_have_no_plan_and_no_alias() { CompletionItem i = Item("DISABLE TRIGGER |", "trg_A", Cat); Assert.Null(i.Plan); Assert.Equal("trg_A", i.InsertText); }
        [Fact] public void Trigger_detail_is_the_parent() => CompletionAssert.ItemDetail("DISABLE TRIGGER |", Cat, "trg_A", "dbo.T");
    }
}
