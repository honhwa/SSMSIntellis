using System;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.TestKit;
using Xunit;

namespace SsmsIntelis.Core.Tests.Phase4.Contracts
{
    public class TriggerCandidateTests
    {
        private sealed class TriggerCatalog : ISchemaCatalog
        {
            private readonly CatalogObject[] _objects =
            {
                new CatalogObject(1, "dbo", "T", ObjectKinds.Table),
                new CatalogObject(2, "dbo", "trg_A", ObjectKinds.Trigger, -1, "dbo.T"),
                new CatalogObject(3, "Sales", "trg_B", ObjectKinds.Trigger, -1, "Sales.Orders"),
                new CatalogObject(4, string.Empty, "trg_ddl", ObjectKinds.Trigger, -1, "DATABASE"),
                new CatalogObject(5, "dbo", "trgTable", ObjectKinds.Table),
            };

            public string DatabaseName => "Db";
            public string DefaultSchema => "dbo";
            public System.Collections.Generic.IReadOnlyList<string> Databases => new[] { "Db" };
            public System.Collections.Generic.IReadOnlyList<string> Schemas => new[] { "dbo", "Sales" };
            public System.Collections.Generic.IReadOnlyList<CatalogObject> Objects => _objects;
            public bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj) { obj = default; return false; }
            public System.Collections.Generic.IReadOnlyList<CatalogColumn> GetColumns(int objectId) => new CatalogColumn[0];
            public System.Collections.Generic.IReadOnlyList<CatalogParameter> GetParameters(int objectId) => new CatalogParameter[0];
            public System.Collections.Generic.IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId) => new CatalogForeignKey[0];
        }

        private static CompletionItem[] Run(ContextKind kind, CandidateKinds allowed, string filter, string[] qualifier)
        {
            var b = new CompletionContext.Builder { Kind = kind, Allowed = allowed, Filter = filter };
            if (qualifier != null) b.Qualifier = new MultiPartName(qualifier);
            CompletionContext ctx = b.Build();
            using (var doc = new DocumentState(new StringTextSource(string.Empty)))
            using (var ranker = new Ranker(ctx.Kind, ctx.Filter, true, 100))
            {
                var cat = new TriggerCatalog();
                new CandidateProvider(doc, ctx, 0, cat, ranker).Collect();
                return ranker.Finish(cat.DefaultSchema, false);
            }
        }

        [Fact]
        public void Unqualified_default_schema_trigger()
        {
            CompletionItem[] items = Run(ContextKind.ObjectRef, CandidateKinds.Triggers, "trg_A", null);
            CompletionItem i = Assert.Single(items);
            Assert.Equal(CompletionItemKind.Trigger, i.Kind);
            Assert.Equal("trg_A", i.DisplayText);
            Assert.Equal("trg_A", i.InsertText);
            Assert.Equal("dbo.T", i.Detail);
        }

        [Fact]
        public void Unqualified_other_schema_is_qualified()
        {
            CompletionItem i = Assert.Single(Run(ContextKind.ObjectRef, CandidateKinds.Triggers, "trg_B", null));
            Assert.Equal("Sales.trg_B", i.InsertText);
            Assert.Equal("Sales.Orders", i.Detail);
        }

        [Fact]
        public void Ddl_trigger_is_never_qualified()
        {
            CompletionItem i = Assert.Single(Run(ContextKind.ObjectRef, CandidateKinds.Triggers, "trg_ddl", null));
            Assert.Equal("trg_ddl", i.InsertText);
            Assert.Equal("DATABASE", i.Detail);
        }

        [Fact]
        public void Filter_trg_returns_only_triggers_when_only_triggers_allowed()
        {
            CompletionItem[] items = Run(ContextKind.ObjectRef, CandidateKinds.Triggers, "trg", null);
            Assert.Equal(3, items.Length);
            foreach (CompletionItem i in items) Assert.Equal(CompletionItemKind.Trigger, i.Kind);
        }

        [Fact]
        public void Not_offered_when_not_allowed()
        {
            CompletionItem[] items = Run(ContextKind.ObjectRef, CandidateKinds.Tables, "trg", null);
            Assert.Single(items);
            Assert.Equal(CompletionItemKind.Table, items[0].Kind);
        }

        [Fact]
        public void Schema_member_lists_triggers_of_that_schema_by_name_only()
        {
            CompletionItem i = Assert.Single(Run(ContextKind.Member, CandidateKinds.Triggers, "trg", new[] { "Sales" }));
            Assert.Equal("trg_B", i.InsertText);
            Assert.Equal("Sales.Orders", i.Detail);
        }

        [Fact]
        public void Schema_member_excludes_ddl_triggers()
        {
            CompletionItem[] items = Run(ContextKind.Member, CandidateKinds.Triggers, string.Empty, new[] { "dbo" });
            CompletionItem i = Assert.Single(items);
            Assert.Equal("trg_A", i.DisplayText);
        }

        [Fact]
        public void Trigger_weight_equals_table_weight()
        {
            Assert.Equal(Weights.Of(ContextKind.ObjectRef, CompletionItemKind.Table), Weights.Of(ContextKind.ObjectRef, CompletionItemKind.Trigger));
            Assert.Equal(Weights.Of(ContextKind.Member, CompletionItemKind.Table), Weights.Of(ContextKind.Member, CompletionItemKind.Trigger));
        }

        [Fact]
        public void Snippet_weight_is_keyword_weight_minus_one()
        {
            foreach (ContextKind c in (ContextKind[])Enum.GetValues(typeof(ContextKind)))
            {
                Assert.Equal(Weights.Of(c, CompletionItemKind.Keyword) - 1, Weights.Of(c, CompletionItemKind.Snippet));
            }
        }

        [Fact]
        public void Old_ctor_has_no_parent()
        {
            Assert.Null(new CatalogObject(1, "dbo", "T", ObjectKinds.Table).ParentName);
            Assert.Equal(512, (int)ObjectKinds.Trigger);
        }
    }
}
