using System;
using System.Collections.Generic;
using System.Text;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Scopes;

namespace SsmsIntelis.Core.Completion
{
    internal sealed partial class CandidateProvider
    {
        private const string GroupByAllText = "All non-aggregated columns";

        // ------------------------------------------------------------------ EXEC parameters

        private void AddParameters()
        {
            MultiPartName? target = _ctx.TargetObject;
            if (target == null) return;
            if (!ResolveObject(target, out CatalogObject obj, out bool isSystem, out ISchemaCatalog? owner)) return;
            IReadOnlyList<CatalogParameter> ps = isSystem ? _builtin.GetSystemParameters(obj.Id) : (owner ?? _cat!).GetParameters(obj.Id);
            IReadOnlyList<string> used = _ctx.UsedNames;
            for (int i = 0; i < ps.Count; i++)
            {
                CatalogParameter p = ps[i];
                bool isUsed = false;
                for (int u = 0; u < used.Count; u++)
                {
                    if (Eq(used[u], p.Name)) { isUsed = true; break; }
                }

                if (isUsed) continue;
                string detail = p.IsOutput ? p.TypeName + " OUTPUT" : p.TypeName;
                _rk.Add(p.Name, CompletionItemKind.Parameter, 0, detail, null, CandidateFlags.Raw);
            }
        }

        // ------------------------------------------------------------------ JoinConditions (matcher-ranker.md section 4)

        private static int EffectiveId(in CatalogObject o) => o.Kind == ObjectKinds.Synonym && o.SynonymTargetId > 0 ? o.SynonymTargetId : o.Id;

        private bool ResolveJoinSource(SourceRef src, out CatalogObject obj, out ISchemaCatalog owner)
        {
            obj = default;
            owner = null!;
            if (src.Opaque || src.Kind != SourceKind.CatalogObject || src.Name == null) return false;
            if (!ResolveObject(src.Name, out obj, out bool isSystem, out ISchemaCatalog? o) || isSystem || o == null) return false;
            owner = o;
            return !string.IsNullOrEmpty(src.ExposedName);
        }

        private void AddJoinConditions()
        {
            if (_cat == null || _ctx.Qualifier != null) return;
            JoinRules rules = _opts == null ? JoinRules.All : _opts.JoinConditions;
            if (rules == JoinRules.None) return;
            QueryBlock? b = Inner;
            if (b == null || b.Sources.Count < 2) return;
            int k = _ctx.Clause == ClauseKind.On ? b.OnClauseLimit(_scopeToken) : b.Sources.Count - 1;
            if (k < 1 || k >= b.Sources.Count) return;
            SourceRef r = b.Sources[k];
            if (!ResolveJoinSource(r, out CatalogObject ro, out ISchemaCatalog rOwner)) return;
            string rn = r.ExposedName!;
            int rid = EffectiveId(in ro);
            IReadOnlyList<CatalogForeignKey>? fks = null;
            IReadOnlyList<CatalogColumn>? rcols = null;

            for (int i = 0; i < k; i++)
            {
                SourceRef l = b.Sources[i];
                if (!ResolveJoinSource(l, out CatalogObject lo, out ISchemaCatalog lOwner)) continue;
                string ln = l.ExposedName!;
                int lid = EffectiveId(in lo);
                bool found = false;
                // Object ids collide across databases: foreign keys and "same object" only make sense inside one owner.
                bool sameOwner = ReferenceEquals(lOwner, rOwner);
                if (sameOwner && fks == null) fks = rOwner.GetForeignKeys(ro.Id);
                int fkCount = sameOwner ? fks!.Count : 0;
                for (int f = 0; f < fkCount; f++)
                {
                    CatalogForeignKey fk = fks![f];
                    if (lid == rid)
                    {
                        if (fk.FromObjectId == lid && fk.ToObjectId == lid)
                        {
                            if ((rules & JoinRules.ForeignKeys) != 0)
                            {
                                AddCondition(ln, fk.FromColumns, rn, fk.ToColumns, 950, fk.Name);
                                AddCondition(ln, fk.ToColumns, rn, fk.FromColumns, 949, fk.Name);
                            }

                            found = true;
                        }
                    }
                    else if (fk.FromObjectId == lid && fk.ToObjectId == rid)
                    {
                        if ((rules & JoinRules.ForeignKeys) != 0) AddCondition(ln, fk.FromColumns, rn, fk.ToColumns, 950, fk.Name);
                        found = true;
                    }
                    else if (fk.FromObjectId == rid && fk.ToObjectId == lid)
                    {
                        if ((rules & JoinRules.ForeignKeys) != 0) AddCondition(ln, fk.ToColumns, rn, fk.FromColumns, 950, fk.Name);
                        found = true;
                    }
                }

                if (found || (sameOwner && lid == rid)) continue;
                if (rcols == null) rcols = rOwner.GetColumns(ro.Id);
                IReadOnlyList<CatalogColumn> lcols = lOwner.GetColumns(lo.Id);
                if ((rules & JoinRules.SameNamePk) != 0)
                {
                    for (int x = 0; x < lcols.Count; x++)
                    {
                        CatalogColumn lc = lcols[x];
                        for (int y = 0; y < rcols.Count; y++)
                        {
                            CatalogColumn rc = rcols[y];
                            if (!Eq(lc.Name, rc.Name)) continue;
                            if (((lc.Flags | rc.Flags) & ColumnFlags.PrimaryKey) == 0) break;
                            string text = NameQuoting.Quote(ln, false) + "." + NameQuoting.Quote(lc.Name, false) + " = " + NameQuoting.Quote(rn, false) + "." + NameQuoting.Quote(rc.Name, false);
                            _rk.AddWeighted(text, CompletionItemKind.JoinCondition, 930, 0, "same name", text, CandidateFlags.Raw);
                            break;
                        }
                    }
                }

                if ((rules & JoinRules.NamePattern) != 0 && !found)
                {
                    AddNamePattern(ln, lo.Name, lcols, rn, ro.Name, rcols, (rules & JoinRules.SameNamePk) != 0);
                }
            }
        }

        // E7 NamePattern: a column "<R.Name>Id" or "<R.Name>_Id" on one side that points at the other side's single-column primary key.
        private void AddNamePattern(string ln, string lname, IReadOnlyList<CatalogColumn> lcols, string rn, string rname, IReadOnlyList<CatalogColumn> rcols, bool dupOfSameName)
        {
            if (TrySinglePk(rcols, out string rpk))
            {
                for (int x = 0; x < lcols.Count; x++)
                {
                    if (!IsPatternName(lcols[x].Name, rname)) continue;
                    if (dupOfSameName && Eq(lcols[x].Name, rpk)) continue;
                    AddPattern(ln, lcols[x].Name, rn, rpk);
                    break;
                }
            }

            if (TrySinglePk(lcols, out string lpk))
            {
                for (int y = 0; y < rcols.Count; y++)
                {
                    if (!IsPatternName(rcols[y].Name, lname)) continue;
                    if (dupOfSameName && Eq(rcols[y].Name, lpk)) continue;
                    AddPattern(ln, lpk, rn, rcols[y].Name);
                    break;
                }
            }
        }

        private void AddPattern(string ln, string lcol, string rn, string rcol)
        {
            string text = NameQuoting.Quote(ln, false) + "." + NameQuoting.Quote(lcol, false) + " = " + NameQuoting.Quote(rn, false) + "." + NameQuoting.Quote(rcol, false);
            _rk.AddWeighted(text, CompletionItemKind.JoinCondition, 920, 0, "name pattern", text, CandidateFlags.Raw);
        }

        private static bool IsPatternName(string column, string table)
        {
            int n = table.Length;
            if (column.Length == n + 2) return string.Compare(column, 0, table, 0, n, StringComparison.OrdinalIgnoreCase) == 0 && string.Compare(column, n, "Id", 0, 2, StringComparison.OrdinalIgnoreCase) == 0;
            if (column.Length == n + 3) return string.Compare(column, 0, table, 0, n, StringComparison.OrdinalIgnoreCase) == 0 && string.Compare(column, n, "_Id", 0, 3, StringComparison.OrdinalIgnoreCase) == 0;
            return false;
        }

        private static bool TrySinglePk(IReadOnlyList<CatalogColumn> cols, out string name)
        {
            name = string.Empty;
            int count = 0;
            for (int i = 0; i < cols.Count; i++)
            {
                if ((cols[i].Flags & ColumnFlags.PrimaryKey) == 0) continue;
                count++;
                name = cols[i].Name;
            }

            return count == 1;
        }

        private void AddCondition(string left, IReadOnlyList<string> leftColumns, string right, IReadOnlyList<string> rightColumns, int weight, string fkName)
        {
            int n = leftColumns.Count < rightColumns.Count ? leftColumns.Count : rightColumns.Count;
            if (n == 0) return;
            var sb = new StringBuilder();
            string lq = NameQuoting.Quote(left, false);
            string rq = NameQuoting.Quote(right, false);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(" AND ");
                sb.Append(lq).Append('.').Append(NameQuoting.Quote(leftColumns[i], false)).Append(" = ")
                  .Append(rq).Append('.').Append(NameQuoting.Quote(rightColumns[i], false));
            }

            string text = sb.ToString();
            _rk.AddWeighted(text, CompletionItemKind.JoinCondition, weight, 0, fkName, text, CandidateFlags.Raw);
        }

        // ------------------------------------------------------------------ GroupByAll (matcher-ranker.md section 5, P-10)

        private void AddGroupByAll()
        {
            if (_filter.Length != 0 || _ctx.Qualifier != null) return;
            QueryBlock? b = Inner;
            if (b == null) return;
            StringBuilder? sb = null;
            for (int i = 0; i < b.SelectItems.Count; i++)
            {
                SelectItem item = b.SelectItems[i];
                if (!Groupable(item)) continue;
                string text = SliceTokens(item.FirstToken, item.LastToken);
                if (text.Length == 0) continue;
                if (sb == null) sb = new StringBuilder();
                else sb.Append(", ");
                sb.Append(text);
            }

            if (sb == null) return;
            _rk.Add(GroupByAllText, CompletionItemKind.GroupByAll, 0, null, sb.ToString(), CandidateFlags.Raw);
        }

        private string SliceTokens(int first, int last)
        {
            TokenBuffer tokens = _doc.Tokens;
            int start = tokens[first].Start;
            int end = tokens[last].End;
            if (end <= start) return string.Empty;
            var buffer = new char[end - start];
            _doc.Text.CopyTo(start, buffer, 0, buffer.Length);
            return new string(buffer).Trim();
        }

        private bool Groupable(SelectItem item)
        {
            if (item.IsStar) return false;
            TokenBuffer tokens = _doc.Tokens;
            int first = item.FirstToken;
            int last = item.LastToken;
            if (first < 0 || last < first || last >= tokens.Count) return false;

            if (first == last)
            {
                ref readonly Token only = ref tokens[first];
                switch (only.Kind)
                {
                    case TokenKind.Number:
                    case TokenKind.String:
                    case TokenKind.UnicodeString:
                    case TokenKind.Binary:
                    case TokenKind.Variable:
                    case TokenKind.SystemVariable:
                        return false;
                    case TokenKind.Word:
                        if (only.Keyword == Keyword.NULL) return false;
                        break;
                }
            }

            for (int i = first; i <= last; i++)
            {
                ref readonly Token t = ref tokens[i];
                if (t.Kind == TokenKind.OpenParen)
                {
                    int n = i + 1;
                    while (n <= last && (tokens[n].Kind == TokenKind.LineComment || tokens[n].Kind == TokenKind.BlockComment)) n++;
                    if (n <= last && tokens[n].Kind == TokenKind.Word && tokens[n].Keyword == Keyword.SELECT) return false;
                }
                else if (t.Kind == TokenKind.Word)
                {
                    if (t.Keyword == Keyword.OVER) return false;
                    int n = i + 1;
                    if (n <= last && tokens[n].Kind == TokenKind.OpenParen && IsAggregate(TokenText.GetString(_doc.Text, in t))) return false;
                }
            }

            return true;
        }

        private bool IsAggregate(string name)
        {
            if (_builtin.TryGetFunction(name, out BuiltinFunction f) && f.IsAggregate) return true;
            return _cat != null && _cat.TryGetObject(null, name, out CatalogObject o) && o.Kind == ObjectKinds.AggregateFunction;
        }
    }
}
