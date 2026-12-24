using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Scopes;
using SsmsIntelis.Core.Statements;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>
    /// Produces candidates for the kinds a <see cref="CompletionContext"/> allows and offers them to a <see cref="Ranker"/>
    /// (matcher-ranker.md section 2). One instance per request; no CompletionItem is created here.
    /// </summary>
    internal sealed partial class CandidateProvider
    {
        private static readonly string[] SetOptionNames =
        {
            "NOCOUNT", "XACT_ABORT", "ANSI_NULLS", "ANSI_NULL_DFLT_ON", "ANSI_NULL_DFLT_OFF", "ANSI_PADDING", "ANSI_WARNINGS",
            "QUOTED_IDENTIFIER", "ARITHABORT", "ARITHIGNORE", "NUMERIC_ROUNDABORT", "CONCAT_NULL_YIELDS_NULL",
            "CURSOR_CLOSE_ON_COMMIT", "DATEFIRST", "DATEFORMAT", "DEADLOCK_PRIORITY", "LANGUAGE", "LOCK_TIMEOUT",
            "IMPLICIT_TRANSACTIONS", "NOEXEC", "PARSEONLY", "FMTONLY", "FORCEPLAN", "FIPS_FLAGGER", "CONTEXT_INFO",
            "QUERY_GOVERNOR_COST_LIMIT", "REMOTE_PROC_TRANSACTIONS", "RESULT_SET_CACHING", "SHOWPLAN_ALL", "SHOWPLAN_TEXT",
            "SHOWPLAN_XML", "OFFSETS",
        };

        private readonly DocumentState _doc;
        private readonly CompletionContext _ctx;
        private readonly ISchemaCatalog? _cat;
        private readonly BuiltinCatalog _builtin;
        private readonly Ranker _rk;
        private readonly string _filter;
        private readonly int _caret;
        private readonly CompletionOptions? _opts;
        private readonly int _scopeToken;
        private StatementScope? _scope;
        private ScriptSymbols? _symbols;
        private QueryBlock? _inner;
        private bool _scopeReady;

        // Mutable struct: always used through this field, never copied.
        private CatalogResolver _resolver;

        public CandidateProvider(DocumentState doc, CompletionContext ctx, int caret, ISchemaCatalog? catalog, Ranker ranker, bool crossDatabase = true, CompletionOptions? options = null)
        {
            _resolver = new CatalogResolver(catalog, crossDatabase ? catalog as ICrossDatabaseCatalog : null);
            _doc = doc;
            _ctx = ctx;
            _cat = catalog;
            _builtin = BuiltinCatalog.Default;
            _rk = ranker;
            _filter = ctx.Filter;
            _caret = caret;
            _opts = options;

            TokenBuffer tokens = doc.Tokens;
            int ti = ctx.CaretTokenIndex;
            if (ti >= tokens.Count) ti = tokens.Count - 1;
            if (ti >= 0 && tokens[ti].Start >= caret) ti--;
            _scopeToken = ti < 0 ? 0 : ti;
        }

        private StatementScope Scope
        {
            get
            {
                EnsureScope();
                return _scope!;
            }
        }

        private ScriptSymbols Symbols
        {
            get
            {
                if (_symbols == null)
                {
                    _symbols = _doc.Tokens.Count == 0 ? ScriptSymbols.Empty : ScriptSymbols.Get(_doc, _scopeToken);
                }

                return _symbols;
            }
        }

        private string? DefaultSchema => _cat?.DefaultSchema;

        /// <summary>Collects all candidates for the context.</summary>
        public void Collect()
        {
            if (_ctx.Kind == ContextKind.Member)
            {
                CollectMember();
                return;
            }

            CandidateKinds a = _ctx.Allowed;
            if ((a & CandidateKinds.DateParts) != 0)
            {
                AddDateParts();
                return;
            }

            if ((a & CandidateKinds.Keywords) != 0) AddKeywords();
            if (_ctx.Clause == ClauseKind.SetStatement && _ctx.Kind == ContextKind.Keyword && (a & CandidateKinds.Variables) != 0) AddSetOptions();
            AddBuiltinFunctions(a);
            if ((a & CandidateKinds.SystemVariables) != 0) AddSystemVariables();
            if ((a & CandidateKinds.DataTypes) != 0) AddDataTypes();
            if ((a & CandidateKinds.Variables) != 0) AddVariables(false);
            if ((a & CandidateKinds.TableVariables) != 0) AddVariables(true);
            if ((a & CandidateKinds.TempTables) != 0) AddTempTables();
            if ((a & CandidateKinds.Ctes) != 0) AddCtes();
            if (_cat != null)
            {
                AddCatalogObjects(a);
                if ((a & CandidateKinds.Schemas) != 0) AddNames(_cat.Schemas, CompletionItemKind.Schema);
                if ((a & CandidateKinds.Databases) != 0) AddNames(_cat.Databases, CompletionItemKind.Database);
            }

            if ((a & CandidateKinds.Aliases) != 0) AddAliases();
            if ((a & CandidateKinds.Columns) != 0)
            {
                if (_ctx.Kind == ContextKind.InsertColumns) AddInsertColumns();
                else AddVisibleColumns();
            }

            if ((a & CandidateKinds.Parameters) != 0) AddParameters();
            if ((a & CandidateKinds.JoinConditions) != 0) AddJoinConditions();
            if ((a & CandidateKinds.GroupByAll) != 0) AddGroupByAll();
            if ((a & CandidateKinds.Snippets) != 0) AddSnippets();
            if ((a & CandidateKinds.StarExpansion) != 0) AddStarExpansion();
        }

        // ------------------------------------------------------------------ simple sources

        private void AddKeywords()
        {
            IReadOnlyList<Keyword> list = _ctx.AllowedKeywords;
            CandidateKinds a = _ctx.Allowed;
            bool checkFunctions = (a & (CandidateKinds.ScalarFunctions | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions)) != 0;
            for (int i = 0; i < list.Count; i++)
            {
                string text = KeywordTable.GetText(list[i]);
                if (text.Length == 0) continue;
                if (checkFunctions && _builtin.TryGetFunction(text, out BuiltinFunction f) && FunctionAllowed(f.Category, a)) continue;
                _rk.Add(text, CompletionItemKind.Keyword, 0, null, null, CandidateFlags.Raw);
            }
        }

        private void AddDateParts()
        {
            int mask = DateParts.Mask(_ctx.DatePartFunction);
            for (int i = 0; i < DateParts.Names.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                _rk.AddWithAliases(DateParts.Names[i], DateParts.Abbreviations[i], CompletionItemKind.Keyword, DateParts.Details[i], CandidateFlags.Raw);
            }
        }

        private void AddSetOptions()
        {
            for (int i = 0; i < SetOptionNames.Length; i++)
            {
                _rk.Add(SetOptionNames[i], CompletionItemKind.Keyword, 0, null, null, CandidateFlags.Raw);
            }
        }

        private static bool FunctionAllowed(FunctionCategory category, CandidateKinds a)
        {
            switch (category)
            {
                case FunctionCategory.Scalar: return (a & CandidateKinds.ScalarFunctions) != 0;
                case FunctionCategory.Aggregate: return (a & CandidateKinds.AggregateFunctions) != 0;
                case FunctionCategory.Window: return (a & CandidateKinds.WindowFunctions) != 0;
                case FunctionCategory.Rowset: return (a & CandidateKinds.RowsetFunctions) != 0;
                default: return false;
            }
        }

        private void AddBuiltinFunctions(CandidateKinds a)
        {
            const CandidateKinds anyFunction = CandidateKinds.ScalarFunctions | CandidateKinds.AggregateFunctions | CandidateKinds.WindowFunctions | CandidateKinds.RowsetFunctions;
            if ((a & anyFunction) == 0) return;
            IReadOnlyList<BuiltinFunction> functions = _builtin.Functions;
            for (int i = 0; i < functions.Count; i++)
            {
                BuiltinFunction f = functions[i];
                if (!FunctionAllowed(f.Category, a)) continue;
                CompletionItemKind kind;
                switch (f.Category)
                {
                    case FunctionCategory.Aggregate: kind = CompletionItemKind.AggregateFunction; break;
                    case FunctionCategory.Window: kind = CompletionItemKind.WindowFunction; break;
                    case FunctionCategory.Rowset: kind = CompletionItemKind.RowsetFunction; break;
                    default: kind = CompletionItemKind.ScalarFunction; break;
                }

                _rk.Add(f.Name, kind, 0, null, null, CandidateFlags.Raw);
            }
        }

        private void AddSystemVariables()
        {
            IReadOnlyList<string> vars = _builtin.SystemVariables;
            for (int i = 0; i < vars.Count; i++)
            {
                _rk.Add(vars[i], CompletionItemKind.SystemVariable, 0, null, null, CandidateFlags.Raw);
            }
        }

        private void AddDataTypes()
        {
            IReadOnlyList<BuiltinType> types = _builtin.DataTypes;
            for (int i = 0; i < types.Count; i++)
            {
                _rk.Add(types[i].Name, CompletionItemKind.DataType, 0, null, null, CandidateFlags.Raw);
            }
        }

        private void AddNames(IReadOnlyList<string> names, CompletionItemKind kind)
        {
            for (int i = 0; i < names.Count; i++)
            {
                _rk.Add(names[i], kind);
            }
        }

        private void AddVariables(bool tableOnly)
        {
            IReadOnlyList<VariableSymbol> vars = Symbols.Variables;
            for (int i = 0; i < vars.Count; i++)
            {
                VariableSymbol v = vars[i];
                if (tableOnly)
                {
                    if (v.IsTable) _rk.Add(v.Name, CompletionItemKind.TableVariable, 0, null, null, CandidateFlags.Raw);
                }
                else
                {
                    _rk.Add(v.Name, CompletionItemKind.Variable, 0, v.TypeName ?? (v.IsTable ? "table" : string.Empty), null, CandidateFlags.Raw);
                }
            }
        }

        private void AddTempTables()
        {
            IReadOnlyList<TempTableSymbol> temps = Symbols.TempTables;
            for (int i = 0; i < temps.Count; i++)
            {
                _rk.Add(temps[i].Name, CompletionItemKind.TempTable);
            }
        }

        private void AddCtes()
        {
            IReadOnlyList<CteDefinition> ctes = Scope.Ctes;
            for (int i = 0; i < ctes.Count; i++)
            {
                _rk.Add(ctes[i].Name, CompletionItemKind.Cte);
            }
        }

        // ------------------------------------------------------------------ catalog objects

        private static ObjectKinds WantedObjectKinds(CandidateKinds a)
        {
            ObjectKinds w = ObjectKinds.None;
            if ((a & CandidateKinds.Tables) != 0) w |= ObjectKinds.Table;
            if ((a & CandidateKinds.Views) != 0) w |= ObjectKinds.View;
            if ((a & CandidateKinds.TableFunctions) != 0) w |= ObjectKinds.TableFunction;
            if ((a & CandidateKinds.ScalarFunctions) != 0) w |= ObjectKinds.ScalarFunction;
            if ((a & CandidateKinds.AggregateFunctions) != 0) w |= ObjectKinds.AggregateFunction;
            if ((a & CandidateKinds.Procedures) != 0) w |= ObjectKinds.Procedure;
            if ((a & CandidateKinds.Synonyms) != 0) w |= ObjectKinds.Synonym;
            if ((a & CandidateKinds.TableTypes) != 0) w |= ObjectKinds.TableType;
            if ((a & CandidateKinds.Triggers) != 0) w |= ObjectKinds.Trigger;
            return w;
        }

        private static CompletionItemKind ItemKindOf(ObjectKinds kind)
        {
            switch (kind)
            {
                case ObjectKinds.Table: return CompletionItemKind.Table;
                case ObjectKinds.View: return CompletionItemKind.View;
                case ObjectKinds.TableFunction: return CompletionItemKind.TableFunction;
                case ObjectKinds.ScalarFunction: return CompletionItemKind.ScalarFunction;
                case ObjectKinds.AggregateFunction: return CompletionItemKind.AggregateFunction;
                case ObjectKinds.Procedure: return CompletionItemKind.Procedure;
                case ObjectKinds.Synonym: return CompletionItemKind.Synonym;
                case ObjectKinds.TableType: return CompletionItemKind.TableType;
                case ObjectKinds.Trigger: return CompletionItemKind.Trigger;
                default: return CompletionItemKind.Table;
            }
        }

        /// <summary>Unqualified object positions: objects of every schema (default schema first through a bonus).</summary>
        private void AddCatalogObjects(CandidateKinds a)
        {
            ObjectKinds wanted = WantedObjectKinds(a);
            if (wanted == ObjectKinds.None) return;
            IReadOnlyList<CatalogObject> objects = _cat!.Objects;
            string defaultSchema = _cat.DefaultSchema;
            if (_rk.Filter.Length == 0 && _rk.Ranked && _rk.Capacity > 0)
            {
                // Empty filter: every object scores by kind weight and name length only. The sorted top-K per snapshot is cached,
                // so the typing path does not score and heap-sort the whole catalog again.
                Candidate[] cached = EmptyFilterCache.Get(objects, wanted, defaultSchema, _rk.Context, _rk.Capacity);
                IDatabaseUsage? used = _rk.Usage?.ForDatabase(_cat.DatabaseName);
                if (used == null || used.ObjectCount == 0)
                {
                    for (int i = 0; i < cached.Length; i++) _rk.Offer(in cached[i]);
                    return;
                }

                // Usage is never baked into the cache: the cached base top-K is offered except for used items, and the used items
                // are offered again with their boosted score (also those that were outside the cached K).
                for (int i = 0; i < cached.Length; i++)
                {
                    ref readonly Candidate c = ref cached[i];
                    if ((c.Flags & CandidateFlags.Usage) != 0 && c.Detail != null && used.ObjectLevel(c.Detail, c.Name) > 0) continue;
                    _rk.Offer(in c);
                }

                int n = used.ObjectCount;
                for (int i = 0; i < n; i++)
                {
                    used.GetObject(i, out string schema, out string name, out _);
                    if (!_cat.TryGetObject(schema, name, out CatalogObject o) || (o.Kind & wanted) == 0) continue;
                    if (!string.Equals(o.Schema, schema, StringComparison.OrdinalIgnoreCase)) continue;
                    AddCatalogObject(_rk, in o, defaultSchema, used);
                }

                return;
            }

            AddCatalogObjectsTo(_rk, objects, wanted, defaultSchema, _rk.Usage?.ForDatabase(_cat.DatabaseName));
        }

        private const ObjectKinds CountedObjectKinds = ObjectKinds.Table | ObjectKinds.View | ObjectKinds.TableFunction
            | ObjectKinds.ScalarFunction | ObjectKinds.AggregateFunction | ObjectKinds.Procedure | ObjectKinds.Synonym;

        internal static void AddCatalogObjectsTo(Ranker rk, IReadOnlyList<CatalogObject> objects, ObjectKinds wanted, string defaultSchema,
            IDatabaseUsage? du = null)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                CatalogObject o = objects[i];
                if ((o.Kind & wanted) == 0) continue;
                AddCatalogObject(rk, in o, defaultSchema, du);
            }
        }

        private static void AddCatalogObject(Ranker rk, in CatalogObject o, string defaultSchema, IDatabaseUsage? du)
        {
            int bonus = string.Equals(o.Schema, defaultSchema, StringComparison.OrdinalIgnoreCase) ? 3 : 0;
            if (o.Kind == ObjectKinds.Trigger)
            {
                rk.Add(o.Name, CompletionItemKind.Trigger, bonus, o.ParentName ?? string.Empty, o.Schema, CandidateFlags.Qualify | CandidateFlags.SchemaInInsert);
                return;
            }

            byte flags = (o.Kind == ObjectKinds.ScalarFunction || o.Kind == ObjectKinds.AggregateFunction) ? CandidateFlags.AlwaysQualify : CandidateFlags.Qualify;
            if ((o.Kind & CountedObjectKinds) != 0)
            {
                flags |= CandidateFlags.Usage;
                rk.AddUsable(o.Name, ItemKindOf(o.Kind), bonus, o.Schema, null, flags, du, null);
                return;
            }

            rk.Add(o.Name, ItemKindOf(o.Kind), bonus, o.Schema, null, flags);
        }

        /// <summary>Objects of one schema after a qualifier; the schema is already typed, so only the name is inserted.</summary>
        private void AddSchemaObjects(string schema, CandidateKinds a, ISchemaCatalog? source = null)
        {
            ObjectKinds wanted = WantedObjectKinds(a);
            ISchemaCatalog? cat = source ?? _cat;
            if (wanted == ObjectKinds.None || cat == null) return;
            IReadOnlyList<CatalogObject> objects = cat.Objects;
            IDatabaseUsage? du = _rk.Usage?.ForDatabase(cat.DatabaseName);
            UsageOwner? owner = _rk.Usage != null && source != null && !ReferenceEquals(source, _cat) ? new UsageOwner(source.DatabaseName) : null;
            for (int i = 0; i < objects.Count; i++)
            {
                CatalogObject o = objects[i];
                if ((o.Kind & wanted) == 0) continue;
                if (!string.Equals(o.Schema, schema, StringComparison.OrdinalIgnoreCase)) continue;
                if (_rk.Usage != null && (o.Kind & CountedObjectKinds) != 0)
                {
                    _rk.AddUsable(o.Name, ItemKindOf(o.Kind), 0, o.Schema, null, CandidateFlags.Usage, du, owner);
                    continue;
                }

                _rk.Add(o.Name, ItemKindOf(o.Kind), 0, o.Kind == ObjectKinds.Trigger ? o.ParentName ?? string.Empty : o.Schema);
            }
        }

        private void AddSystemObjects(string schema, CandidateKinds a)
        {
            ObjectKinds wanted = WantedObjectKinds(a);
            if (wanted == ObjectKinds.None) return;
            IReadOnlyList<CatalogObject> objects = _builtin.SystemObjects;
            for (int i = 0; i < objects.Count; i++)
            {
                CatalogObject o = objects[i];
                if ((o.Kind & wanted) == 0) continue;
                if (!string.Equals(o.Schema, schema, StringComparison.OrdinalIgnoreCase)) continue;
                _rk.Add(o.Name, ItemKindOf(o.Kind), 0, o.Schema);
            }
        }

        // ------------------------------------------------------------------ scope access

        private void EnsureScope()
        {
            if (_scopeReady) return;
            _scopeReady = true;
            StatementInfo stmt = _doc.Statements.LocateForCaret(_caret);
            _scope = StatementScope.Build(_doc.Tokens, _doc.Text, stmt);
            _inner = _scope.FindInnermost(_scopeToken);
        }

        private QueryBlock? Inner
        {
            get
            {
                EnsureScope();
                return _inner;
            }
        }

        private static bool Eq(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool IsSystemSchema(string name)
        {
            return string.Equals(name, "sys", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "INFORMATION_SCHEMA", StringComparison.OrdinalIgnoreCase);
        }
    }
}
