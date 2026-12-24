using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Scopes;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Names of the built-in system objects (sys.*, INFORMATION_SCHEMA.*), indexed by schema and name.</summary>
    internal static class SystemObjectIndex
    {
        private static readonly Lazy<Dictionary<string, CatalogObject>> Index = new Lazy<Dictionary<string, CatalogObject>>(Build, true);

        public static bool TryGet(string schema, string name, out CatalogObject obj)
        {
            return Index.Value.TryGetValue(schema + "." + name, out obj);
        }

        private static Dictionary<string, CatalogObject> Build()
        {
            IReadOnlyList<CatalogObject> all = BuiltinCatalog.Default.SystemObjects;
            var map = new Dictionary<string, CatalogObject>(all.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < all.Count; i++)
            {
                map[all[i].Schema + "." + all[i].Name] = all[i];
            }

            return map;
        }
    }

    internal sealed partial class CandidateProvider
    {
        private const int MaxStarDepth = 6;

        private const CandidateKinds DatabaseQualifierKinds = CandidateKinds.Tables | CandidateKinds.Views | CandidateKinds.Procedures
            | CandidateKinds.Synonyms | CandidateKinds.TableTypes;

        private struct ColRec
        {
            public string Name;
            public string? Type;
            public ColumnFlags Flags;

            // Usage identity: the catalog table that owns the column (null for CTE, temp, variable and system columns).
            public UsageOwner? Owner;
            public IDatabaseUsage? OwnerUsage;
        }

        private sealed class ColEntry
        {
            public UsageOwner? UsageOwner;
            public IDatabaseUsage? UsageSource;
            public int UsageLevel;
            public string Name = string.Empty;
            public string Type = string.Empty;
            public int Bonus;
            public int LastSource = -1;
            public int NamedCount;
            public string? FirstSource;
            public List<string>? MoreSources;
        }

        // ------------------------------------------------------------------ object resolution

        /// <summary>Resolves a (possibly multi-part) object name through the catalog, or through BuiltinCatalog for sys / INFORMATION_SCHEMA.</summary>
        private bool ResolveObject(MultiPartName name, out CatalogObject obj, out bool isSystem, out ISchemaCatalog? owner)
        {
            obj = default;
            isSystem = false;
            owner = null;
            IReadOnlyList<string> p = name.Parts;
            // System objects (sys, INFORMATION_SCHEMA) are builtin: bare, or qualified by the current database.
            string? sysSchema = null;
            string sysName = string.Empty;
            if (p.Count == 2) { sysSchema = p[0]; sysName = p[1]; }
            else if (p.Count == 3 && _cat != null && Eq(p[0], _cat.DatabaseName)) { sysSchema = p[1]; sysName = p[2]; }
            if (sysSchema != null && sysName.Length != 0 && IsSystemSchema(sysSchema))
            {
                if (!SystemObjectIndex.TryGet(sysSchema, sysName, out obj)) return false;
                isSystem = true;
                return true;
            }

            if (_cat == null) return false;
            return _resolver.TryResolve(name, out owner!, out obj);
        }

        private string? FindSchema(string name) => _cat == null ? null : FindSchemaIn(_cat, name);

        private static string? FindSchemaIn(ISchemaCatalog cat, string name)
        {
            IReadOnlyList<string> schemas = cat.Schemas;
            for (int i = 0; i < schemas.Count; i++)
            {
                if (Eq(schemas[i], name)) return schemas[i];
            }

            return null;
        }

        // ------------------------------------------------------------------ column resolution

        private void GetObjectColumns(in CatalogObject obj, bool isSystem, ISchemaCatalog? owner, List<ColRec> output)
        {
            IReadOnlyList<CatalogColumn> cols = isSystem ? _builtin.GetSystemColumns(obj.Id) : (owner ?? _cat!).GetColumns(obj.Id);
            UsageOwner? ownerKey = null;
            IDatabaseUsage? ownerUsage = null;
            if (!isSystem && _rk.Usage != null)
            {
                ISchemaCatalog? oc = owner ?? _cat;
                if (oc != null)
                {
                    ownerKey = new UsageOwner(oc.DatabaseName, obj.Schema, obj.Name);
                    ownerUsage = _rk.Usage.ForDatabase(oc.DatabaseName);
                }
            }

            for (int i = 0; i < cols.Count; i++)
            {
                CatalogColumn c = cols[i];
                if ((c.Flags & (ColumnFlags.Hidden | ColumnFlags.GraphInternal)) != 0) continue;
                output.Add(new ColRec
                {
                    Name = c.Name, Type = c.TypeName, Flags = c.Flags,
                    Owner = ownerKey, OwnerUsage = ownerUsage,
                });
            }
        }

        private bool GetNamedObjectColumns(MultiPartName name, List<ColRec> output)
        {
            if (!ResolveObject(name, out CatalogObject obj, out bool isSystem, out ISchemaCatalog? owner)) return false;
            GetObjectColumns(in obj, isSystem, owner, output);
            return true;
        }

        private string? LookupDeferredType(ColumnSymbol cs)
        {
            if (cs.DeferredTable == null || cs.DeferredColumn == null) return null;
            if (!ResolveObject(cs.DeferredTable, out CatalogObject o, out bool isSystem, out ISchemaCatalog? owner)) return null;
            IReadOnlyList<CatalogColumn> cols = isSystem ? _builtin.GetSystemColumns(o.Id) : (owner ?? _cat!).GetColumns(o.Id);
            for (int i = 0; i < cols.Count; i++)
            {
                if (Eq(cols[i].Name, cs.DeferredColumn)) return cols[i].TypeName;
            }

            return null;
        }

        private void AddSymbol(ColumnSymbol cs, List<ColRec> output)
        {
            if (cs.DeferredTable != null && cs.DeferredColumn != null)
            {
                if (cs.DeferredColumn == "*")
                {
                    GetNamedObjectColumns(cs.DeferredTable, output);
                    return;
                }

                output.Add(new ColRec { Name = cs.Name, Type = cs.TypeName ?? LookupDeferredType(cs) });
                return;
            }

            if (cs.Name.Length == 0 || cs.Name == "*") return;
            output.Add(new ColRec { Name = cs.Name, Type = cs.TypeName });
        }

        private void AddSymbols(IReadOnlyList<ColumnSymbol> cols, List<ColRec> output)
        {
            for (int i = 0; i < cols.Count; i++) AddSymbol(cols[i], output);
        }

        private static bool HasStar(QueryBlock block)
        {
            for (int i = 0; i < block.SelectItems.Count; i++)
            {
                if (block.SelectItems[i].IsStar) return true;
            }

            return false;
        }

        private static int CountNamedNonStar(QueryBlock block)
        {
            int n = 0;
            for (int i = 0; i < block.SelectItems.Count; i++)
            {
                SelectItem it = block.SelectItems[i];
                if (!it.IsStar && it.Name != null) n++;
            }

            return n;
        }

        // The scope builder lists the named items only; with a '*' inside we rebuild the list in select-list order.
        private static bool NeedsStarExpansion(IReadOnlyList<ColumnSymbol>? explicitColumns, QueryBlock? inner)
        {
            if (inner == null || !HasStar(inner)) return false;
            return explicitColumns == null || explicitColumns.Count == CountNamedNonStar(inner);
        }

        private void ExpandBlock(QueryBlock block, List<ColRec> output, int depth)
        {
            for (int i = 0; i < block.SelectItems.Count; i++)
            {
                SelectItem item = block.SelectItems[i];
                if (item.IsStar)
                {
                    for (int s = 0; s < block.Sources.Count; s++)
                    {
                        SourceRef src = block.Sources[s];
                        if (item.StarQualifier != null && !Eq(src.ExposedName, item.StarQualifier.Last)) continue;
                        GetSourceColumns(src, output, depth + 1);
                    }
                }
                else if (item.Name != null)
                {
                    ColumnSymbol? cs = ScopeBuilder.MakeColumn(item, block);
                    if (cs != null) AddSymbol(cs, output);
                }
            }
        }

        private CteDefinition? FindCte(string name)
        {
            IReadOnlyList<CteDefinition> ctes = Scope.Ctes;
            for (int i = ctes.Count - 1; i >= 0; i--)
            {
                if (Eq(ctes[i].Name, name)) return ctes[i];
            }

            return null;
        }

        private void GetCteColumns(CteDefinition def, List<ColRec> output, int depth)
        {
            if (def.Body != null && depth < MaxStarDepth && NeedsStarExpansion(def.Columns, def.Body))
            {
                ExpandBlock(def.Body, output, depth);
                return;
            }

            AddSymbols(def.Columns, output);
        }

        private void GetSourceColumns(SourceRef src, List<ColRec> output, int depth)
        {
            if (depth > MaxStarDepth) return;
            if (src.Inner != null && depth < MaxStarDepth && NeedsStarExpansion(src.Columns, src.Inner))
            {
                ExpandBlock(src.Inner, output, depth);
                return;
            }

            if (src.Columns != null)
            {
                AddSymbols(src.Columns, output);
                return;
            }

            MultiPartName? name = src.Name;
            if (name == null) return;
            switch (src.Kind)
            {
                case SourceKind.TempTable:
                {
                    TempTableSymbol? t = Symbols.FindTempTable(name.Last);
                    if (t != null) AddSymbols(t.Columns, output);
                    return;
                }

                case SourceKind.TableVariable:
                {
                    VariableSymbol? v = Symbols.FindVariable(name.Last);
                    if (v != null && v.Columns != null) AddSymbols(v.Columns, output);
                    return;
                }

                case SourceKind.Cte:
                {
                    CteDefinition? def = name.Count == 1 ? FindCte(name.Last) : null;
                    if (def != null) GetCteColumns(def, output, depth);
                    return;
                }

                default:
                    GetNamedObjectColumns(name, output);
                    return;
            }
        }

        // ------------------------------------------------------------------ visible sources

        private int LimitFor(QueryBlock block, int depth)
        {
            return depth == 0 && _ctx.Clause == ClauseKind.On ? block.OnClauseLimit(_scopeToken) : block.Sources.Count - 1;
        }

        private SourceRef? FindVisibleSource(string exposedName)
        {
            QueryBlock? b = Inner;
            int depth = 0;
            while (b != null)
            {
                int limit = LimitFor(b, depth);
                for (int i = 0; i <= limit && i < b.Sources.Count; i++)
                {
                    if (Eq(b.Sources[i].ExposedName, exposedName)) return b.Sources[i];
                }

                b = b.Parent;
                depth++;
            }

            return null;
        }

        private void AddAliases()
        {
            QueryBlock? b = Inner;
            int depth = 0;
            List<string>? seen = null;
            while (b != null)
            {
                int limit = LimitFor(b, depth);
                for (int i = 0; i <= limit && i < b.Sources.Count; i++)
                {
                    SourceRef src = b.Sources[i];
                    string? exposed = src.ExposedName;
                    if (string.IsNullOrEmpty(exposed) || src.Alias == null) continue;
                    if (seen == null) seen = new List<string>();
                    bool dup = false;
                    for (int k = 0; k < seen.Count; k++)
                    {
                        if (Eq(seen[k], exposed)) { dup = true; break; }
                    }

                    if (dup) continue;
                    seen.Add(exposed!);
                    _rk.Add(exposed!, CompletionItemKind.Alias, 0, src.Name?.ToString() ?? string.Empty);
                }

                b = b.Parent;
                depth++;
            }
        }

        // ------------------------------------------------------------------ unqualified columns (P-04, P-09)

        private void AddVisibleColumns()
        {
            QueryBlock? inner = Inner;
            if (inner == null) return;
            var entries = new Dictionary<string, ColEntry>(StringComparer.OrdinalIgnoreCase);
            var order = new List<ColEntry>();
            var recs = new List<ColRec>();
            bool hasParents = inner.Parent != null;
            bool inSet = _ctx.Clause == ClauseKind.Set;
            SourceRef? target = inSet ? Scope.Target : null;
            QueryBlock? b = inner;
            int depth = 0;
            int ordinal = 0;
            while (b != null)
            {
                int limit = LimitFor(b, depth);
                int blockBonus = !hasParents ? 0 : depth == 0 ? 100 : depth == 1 ? 40 : 0;
                for (int s = 0; s <= limit && s < b.Sources.Count; s++, ordinal++)
                {
                    SourceRef src = b.Sources[s];
                    recs.Clear();
                    GetSourceColumns(src, recs, 0);
                    string? exposed = src.ExposedName;
                    int bonus = blockBonus;
                    if (target != null && ReferenceEquals(src, target)) bonus += 100;
                    for (int r = 0; r < recs.Count; r++)
                    {
                        ColRec rec = recs[r];
                        if (rec.Name.Length == 0) continue;
                        if (!entries.TryGetValue(rec.Name, out ColEntry? e) || e == null)
                        {
                            e = new ColEntry { Name = rec.Name, Type = rec.Type ?? string.Empty, Bonus = bonus };
                            entries.Add(rec.Name, e);
                            order.Add(e);
                        }
                        else if (e.LastSource == ordinal)
                        {
                            continue;
                        }
                        else if (bonus > e.Bonus)
                        {
                            e.Bonus = bonus;
                        }

                        if (rec.Owner != null)
                        {
                            // The owner with the highest usage level represents the column (the first owner when none was picked).
                            int lvl = rec.OwnerUsage != null && rec.OwnerUsage.Count > 0
                                ? rec.OwnerUsage.ColumnLevel(rec.Owner.Schema!, rec.Owner.Table!, rec.Name) : 0;
                            if (e.UsageOwner == null || lvl > e.UsageLevel)
                            {
                                e.UsageOwner = rec.Owner;
                                e.UsageSource = rec.OwnerUsage;
                                e.UsageLevel = lvl;
                            }
                        }

                        e.LastSource = ordinal;
                        if (!string.IsNullOrEmpty(exposed))
                        {
                            e.NamedCount++;
                            if (e.FirstSource == null) e.FirstSource = exposed;
                            else (e.MoreSources ??= new List<string>()).Add(exposed!);
                        }
                    }
                }

                b = b.Parent;
                depth++;
            }

            for (int i = 0; i < order.Count; i++)
            {
                ColEntry e = order[i];
                string detail = e.NamedCount >= 2 ? JoinSources(e) : e.Type;
                byte flags = (byte)(CandidateFlags.ColumnQualifier | (e.NamedCount >= 2 ? CandidateFlags.Collapsed : 0));
                if (e.UsageOwner != null)
                {
                    flags |= CandidateFlags.Usage;
                    _rk.AddUsable(e.Name, CompletionItemKind.Column, e.Bonus, detail, e.FirstSource, flags, e.UsageSource, e.UsageOwner);
                    continue;
                }

                _rk.Add(e.Name, CompletionItemKind.Column, e.Bonus, detail, e.FirstSource, flags);
            }

            if (_ctx.Clause == ClauseKind.OrderBy) AddSelectAliases(inner, entries);
        }

        private static string JoinSources(ColEntry e)
        {
            var sb = new System.Text.StringBuilder(e.FirstSource);
            if (e.MoreSources != null)
            {
                for (int i = 0; i < e.MoreSources.Count; i++) sb.Append(", ").Append(e.MoreSources[i]);
            }

            return sb.ToString();
        }

        // ORDER BY may use select-list aliases (matcher-ranker.md section 3); a name already offered as a column is not repeated.
        private void AddSelectAliases(QueryBlock block, Dictionary<string, ColEntry> offered)
        {
            for (int i = 0; i < block.SelectItems.Count; i++)
            {
                SelectItem item = block.SelectItems[i];
                if (item.IsStar || string.IsNullOrEmpty(item.Name)) continue;
                if (offered.ContainsKey(item.Name!)) continue;
                string? type = item.InferredType;
                if (type == null)
                {
                    ColumnSymbol? cs = ScopeBuilder.MakeColumn(item, block);
                    if (cs != null) type = cs.TypeName ?? LookupDeferredType(cs);
                }

                _rk.Add(item.Name!, CompletionItemKind.Column, 100, type ?? string.Empty);
            }
        }

        // ------------------------------------------------------------------ INSERT column list

        private void AddInsertColumns()
        {
            MultiPartName? target = _ctx.TargetObject;
            if (target == null) return;
            var recs = new List<ColRec>();
            if (!TryGetLocalColumns(target, recs)) GetNamedObjectColumns(target, recs);
            IReadOnlyList<string> used = _ctx.UsedNames;
            for (int i = 0; i < recs.Count; i++)
            {
                ColRec rec = recs[i];
                if ((rec.Flags & (ColumnFlags.Computed | ColumnFlags.RowVersion | ColumnFlags.GeneratedAlways)) != 0) continue;
                bool isUsed = false;
                for (int u = 0; u < used.Count; u++)
                {
                    if (Eq(used[u], rec.Name)) { isUsed = true; break; }
                }

                if (isUsed) continue;
                AddCatalogColumn(in rec);
            }
        }

        // A column of one named object (qualifier or INSERT target): counted by usage when the object comes from a catalog.
        private void AddCatalogColumn(in ColRec rec)
        {
            if (rec.Owner != null)
            {
                _rk.AddUsable(rec.Name, CompletionItemKind.Column, 0, rec.Type ?? string.Empty, null, CandidateFlags.Usage, rec.OwnerUsage, rec.Owner);
                return;
            }

            _rk.Add(rec.Name, CompletionItemKind.Column, 0, rec.Type ?? string.Empty);
        }

        // #temp, @tablevar and CTE names that are not sources (INSERT targets, qualifiers).
        private bool TryGetLocalColumns(MultiPartName name, List<ColRec> output)
        {
            if (name.Count != 1) return false;
            string n = name.Last;
            if (n.Length == 0) return false;
            if (n[0] == '#')
            {
                TempTableSymbol? t = Symbols.FindTempTable(n);
                if (t == null) return false;
                AddSymbols(t.Columns, output);
                return true;
            }

            if (n[0] == '@')
            {
                VariableSymbol? v = Symbols.FindVariable(n);
                if (v == null || v.Columns == null) return false;
                AddSymbols(v.Columns, output);
                return true;
            }

            CteDefinition? def = FindCte(n);
            if (def == null) return false;
            GetCteColumns(def, output, 0);
            return true;
        }

        // ------------------------------------------------------------------ qualifier (P-14)

        private void EmitColumns(List<ColRec> recs)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < recs.Count; i++)
            {
                ColRec rec = recs[i];
                if (rec.Name.Length == 0 || !seen.Add(rec.Name)) continue;
                AddCatalogColumn(in rec);
            }
        }

        private void CollectMember()
        {
            MultiPartName? q = _ctx.Qualifier;
            if (q == null) return;
            CandidateKinds a = _ctx.Allowed;
            IReadOnlyList<string> p = q.Parts;
            bool columns = (a & CandidateKinds.Columns) != 0;
            var recs = new List<ColRec>();

            if (p.Count == 1)
            {
                string q0 = p[0];
                if (columns)
                {
                    SourceRef? src = FindVisibleSource(q0);
                    if (src != null)
                    {
                        GetSourceColumns(src, recs, 0);
                        EmitColumns(recs);
                        return;
                    }

                    if (TryGetLocalColumns(q, recs))
                    {
                        EmitColumns(recs);
                        return;
                    }
                }

                if (IsSystemSchema(q0))
                {
                    AddSystemObjects(q0, a);
                    return;
                }

                if (_cat == null) return;
                string? schema = FindSchema(q0);
                if (schema != null)
                {
                    AddSchemaObjects(schema, a);
                    return;
                }

                if ((a & DatabaseQualifierKinds) == 0) return;
                if (Eq(q0, _cat.DatabaseName))
                {
                    AddNames(_cat.Schemas, CompletionItemKind.Schema);
                }
                else if (_resolver.IsOtherDatabase(q0) && _resolver.TryGetDatabase(q0, out ISchemaCatalog other))
                {
                    IReadOnlyList<string> schemas = other.Schemas;
                    for (int i = 0; i < schemas.Count; i++) _rk.Add(schemas[i], CompletionItemKind.Schema, 0, other.DatabaseName);
                }

                return;
            }

            if (p.Count == 2)
            {
                if (columns)
                {
                    if (GetNamedObjectColumns(q, recs))
                    {
                        EmitColumns(recs);
                        return;
                    }

                    // "db.schema." is also a column-position qualifier in some clauses: fall through to the database rule only
                    // when the object kinds of a name position are allowed.
                    if ((a & DatabaseQualifierKinds) == 0) return;
                }

                if (_cat == null) return;
                if (Eq(p[0], _cat.DatabaseName))
                {
                    string? schema = p[1].Length == 0 ? _cat.DefaultSchema : FindSchema(p[1]);
                    if (schema != null) AddSchemaObjects(schema, a);
                }
                else if (_resolver.IsOtherDatabase(p[0]) && _resolver.TryGetDatabase(p[0], out ISchemaCatalog other))
                {
                    string? schema = p[1].Length == 0 ? other.DefaultSchema : FindSchemaIn(other, p[1]);
                    if (schema != null) AddSchemaObjects(schema, a, other);
                }

                return;
            }

            if (p.Count == 3 && columns)
            {
                if (GetNamedObjectColumns(q, recs)) EmitColumns(recs);
            }
        }
    }
}
