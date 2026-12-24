using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Expanders;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Scopes;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Expanders I (CORE-011): alias, column qualification, function parentheses, "*". Applied to top-K items only.</summary>
    internal sealed partial class CandidateProvider : IItemExpander
    {
        private byte _aliasOk;               // 0 = unknown, 1 = yes, 2 = no
        private List<string>? _usedNames;
        private ExpansionState? _aliasState;
        private ExpansionState? _plainState;

        private FunctionParensState? _parensState;

        private ExpansionState PlainState() => _plainState ?? (_plainState = new ExpansionState(new AliasOptions(), new List<string>(), _ctx.FilterIsBracketed));

        /// <inheritdoc />
        public CompletionItem? Expand(in Candidate c, string insert)
        {
            CompletionOptions? o = _opts;
            if (o == null) return null;
            switch (c.Kind)
            {
                case CompletionItemKind.Column:
                    return (c.Flags & CandidateFlags.ColumnQualifier) != 0 ? ExpandColumn(in c, insert, o) : null;
                case CompletionItemKind.Table:
                case CompletionItemKind.View:
                case CompletionItemKind.Synonym:
                case CompletionItemKind.Cte:
                case CompletionItemKind.TempTable:
                case CompletionItemKind.TableVariable:
                    return _ctx.Clause == ClauseKind.InsertTarget ? ExpandInsert(in c, insert, o) : ExpandAlias(in c, insert, o);
                case CompletionItemKind.Procedure:
                    return ExpandExec(in c, insert, o);
                case CompletionItemKind.ScalarFunction:
                case CompletionItemKind.AggregateFunction:
                case CompletionItemKind.WindowFunction:
                case CompletionItemKind.RowsetFunction:
                case CompletionItemKind.TableFunction:
                    return ExpandFunction(in c, insert, o);
                default:
                    return null;
            }
        }

        // ------------------------------------------------------------------ E1 alias

        private CompletionItem? ExpandAlias(in Candidate c, string insert, CompletionOptions o)
        {
            AliasOptions ao = o.Alias;
            if (ao == null || !ao.Enabled) return null;
            switch (_ctx.Clause)
            {
                case ClauseKind.From:
                case ClauseKind.Join:
                case ClauseKind.Using:
                case ClauseKind.MergeTarget:
                    break;
                default:
                    return null;
            }

            if (!AliasPositionOk()) return null;
            if (_aliasState == null) _aliasState = new ExpansionState(ao, UsedNames(), _ctx.FilterIsBracketed);
            return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, _aliasState, CompletionItem.ModeAlias, null);
        }

        private bool AliasPositionOk()
        {
            if (_aliasOk == 0)
            {
                TokenBuffer tokens = _doc.Tokens;
                int ni = ExpanderSupport.NextSignificant(tokens, _ctx.CaretTokenIndex, _ctx.ReplaceSpan.End);
                bool ok = ExpanderSupport.IsStatementEnd(tokens, ni);
                if (!ok)
                {
                    ref readonly Token t = ref tokens[ni];
                    ok = t.Kind == TokenKind.Comma || t.Kind == TokenKind.CloseParen
                        || (t.Kind == TokenKind.Word && ExpanderSupport.IsClauseKeyword(t.Keyword));
                }

                _aliasOk = ok ? (byte)1 : (byte)2;
            }

            return _aliasOk == 1;
        }

        // Exposed names of the sources visible from the caret, except the one being typed.
        private List<string> UsedNames()
        {
            if (_usedNames != null) return _usedNames;
            var used = new List<string>();
            int typed = _ctx.CaretTokenIndex;
            QueryBlock? b = Inner;
            while (b != null)
            {
                for (int i = 0; i < b.Sources.Count; i++)
                {
                    SourceRef src = b.Sources[i];
                    if (typed >= src.FirstToken && typed <= src.LastToken) continue;
                    string? exposed = src.ExposedName;
                    if (!string.IsNullOrEmpty(exposed)) used.Add(exposed!);
                }

                b = b.Parent;
            }

            _usedNames = used;
            return used;
        }

        // ------------------------------------------------------------------ E2 column qualification

        private CompletionItem? ExpandColumn(in Candidate c, string insert, CompletionOptions o)
        {
            if (o.QualifyColumns == ColumnQualification.Never || c.Insert == null || c.Insert.Length == 0) return null;
            if (_ctx.Qualifier != null || !ColumnQualifier.AppliesTo(_ctx.Clause)) return null;
            if (!ColumnQualifier.Wanted(o.QualifyColumns, (c.Flags & CandidateFlags.Collapsed) != 0)) return null;
            if (_ctx.Clause == ClauseKind.Set && IsSetLeftSide()) return null;
            return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, PlainState(), CompletionItem.ModeQualify, c.Insert);
        }

        // UPDATE ... SET |col = ...: the first word of an assignment (after SET or a comma at the statement's level).
        private bool IsSetLeftSide()
        {
            TokenBuffer tokens = _doc.Tokens;
            int k = _ctx.CaretTokenIndex;
            if (k >= tokens.Count) k = tokens.Count - 1;
            int start = _ctx.ReplaceSpan.Start;
            while (k >= 0 && tokens[k].Start >= start) k--;
            int depth = 0;
            int first = _ctx.StatementFirstToken < 0 ? 0 : _ctx.StatementFirstToken;
            for (; k >= first; k--)
            {
                ref readonly Token t = ref tokens[k];
                switch (t.Kind)
                {
                    case TokenKind.CloseParen:
                        depth++;
                        break;
                    case TokenKind.OpenParen:
                        if (depth == 0) return false;
                        depth--;
                        break;
                    case TokenKind.Comma:
                        if (depth == 0) return true;
                        break;
                    case TokenKind.Equals:
                        if (depth == 0) return false;
                        break;
                    case TokenKind.Operator:
                        if (depth == 0 && t.Length == 2 && _doc.Text[t.End - 1] == '=') return false;
                        break;
                    case TokenKind.Word:
                        if (depth == 0 && t.Keyword == Keyword.SET) return true;
                        break;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ E5 INSERT, E6 EXEC (CORE-012)

        private byte _insertShape;           // 0 = unknown, 1 = columns + VALUES, 2 = columns only, 3 = plain
        private PlanExpansionState? _insertState;
        private PlanExpansionState? _execState;
        private string? _indent;
        private int _nextIdx = -2;

        private int NextTokenIndex()
        {
            if (_nextIdx == -2) _nextIdx = ExpanderSupport.NextSignificant(_doc.Tokens, _ctx.CaretTokenIndex, _ctx.ReplaceSpan.End);
            return _nextIdx;
        }

        // Leading whitespace of the caret's line; every line after the first of a multi-line plan gets it.
        private string LineIndent()
        {
            if (_indent != null) return _indent;
            ITextSource text = _doc.Text;
            int pos = _ctx.ReplaceSpan.Start;
            if (pos > text.Length) pos = text.Length;
            int start = pos;
            while (start > 0 && text[start - 1] != '\n' && text[start - 1] != '\r') start--;
            int end = start;
            while (end < pos && (text[end] == ' ' || text[end] == '\t')) end++;
            if (end == start)
            {
                _indent = string.Empty;
            }
            else
            {
                var buffer = new char[end - start];
                text.CopyTo(start, buffer, 0, buffer.Length);
                _indent = new string(buffer);
            }

            return _indent;
        }

        // 1: next token is absent, ";", GO or a statement start other than SELECT/WITH/EXEC/EXECUTE; 2: SELECT/WITH/EXEC/EXECUTE; 3: anything else.
        private byte InsertShape()
        {
            if (_insertShape != 0) return _insertShape;
            TokenBuffer tokens = _doc.Tokens;
            int ni = NextTokenIndex();
            byte shape = 3;
            if (ni < 0)
            {
                shape = 1;
            }
            else
            {
                ref readonly Token t = ref tokens[ni];
                if (t.Kind == TokenKind.Semicolon || t.Kind == TokenKind.BatchSeparator)
                {
                    shape = 1;
                }
                else if (t.Kind == TokenKind.Word && ExpanderSupport.IsStatementStart(t.Keyword))
                {
                    switch (t.Keyword)
                    {
                        case Keyword.SELECT:
                        case Keyword.EXEC:
                        case Keyword.EXECUTE:
                            shape = 2;
                            break;
                        case Keyword.WITH:
                        {
                            // "INSERT INTO t WITH (TABLOCK)": a table hint, not a CTE.
                            int h = ExpanderSupport.NextSignificant(tokens, ni + 1, t.End);
                            shape = h >= 0 && tokens[h].Kind == TokenKind.OpenParen ? (byte)3 : (byte)2;
                            break;
                        }

                        default:
                            shape = 1;
                            break;
                    }
                }
            }

            _insertShape = shape;
            return shape;
        }

        // The catalog that owns the objects listed after the typed qualifier (cross-database "db.schema.|").
        private ISchemaCatalog? ExpansionOwner()
        {
            MultiPartName? q = _ctx.Qualifier;
            if (q == null || q.Count != 2 || _cat == null) return _cat;
            string db = q.Parts[0];
            if (Eq(db, _cat.DatabaseName)) return _cat;
            if (_resolver.IsOtherDatabase(db) && _resolver.TryGetDatabase(db, out ISchemaCatalog other)) return other;
            return null;
        }

        private CompletionItem? ExpandInsert(in Candidate c, string insert, CompletionOptions o)
        {
            if (!o.ExpandInsert) return null;
            byte shape = InsertShape();
            if (shape == 3) return null;
            bool withValues = shape == 1;
            switch (c.Kind)
            {
                case CompletionItemKind.Table:
                case CompletionItemKind.View:
                case CompletionItemKind.Synonym:
                    if (_cat == null) return null;
                    if (_insertState == null)
                    {
                        ISchemaCatalog? owner = ExpansionOwner();
                        if (owner == null) return null;
                        _insertState = new PlanExpansionState(owner, false, o.InsertIncludeIdentity, withValues, LineIndent());
                    }

                    return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, _insertState, CompletionItem.ModePlan, null);
                case CompletionItemKind.TempTable:
                case CompletionItemKind.TableVariable:
                {
                    var recs = new List<ColRec>();
                    if (!TryGetLocalColumns(new MultiPartName(new[] { c.Name }), recs)) return null;
                    var cols = new List<SsmsIntelis.Core.Catalog.CatalogColumn>(recs.Count);
                    for (int i = 0; i < recs.Count; i++) cols.Add(new SsmsIntelis.Core.Catalog.CatalogColumn(recs[i].Name, recs[i].Type ?? string.Empty, i, recs[i].Flags));
                    InsertPlan? plan = InsertExpander.Build(insert, cols, o.InsertIncludeIdentity, withValues, LineIndent());
                    if (plan == null) return null;
                    return new CompletionItem(c.Name, plan.Text, c.Kind, c.Detail, c.Score, plan, false);
                }

                default:
                    return null;
            }
        }

        private CompletionItem? ExpandExec(in Candidate c, string insert, CompletionOptions o)
        {
            if (!o.ExpandExec || _ctx.Clause != ClauseKind.Exec) return null;
            if (!ExpanderSupport.IsStatementEnd(_doc.Tokens, NextTokenIndex())) return null;
            if (_execState == null)
            {
                ISchemaCatalog? owner = ExpansionOwner();
                _execState = new PlanExpansionState(owner, true, false, false, LineIndent());
            }

            return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, _execState, CompletionItem.ModePlan, null);
        }

        // ------------------------------------------------------------------ E3 function parentheses

        private CompletionItem? ExpandFunction(in Candidate c, string insert, CompletionOptions o)
        {
            if (!o.AddFunctionParentheses) return null;
            if ((c.Flags & CandidateFlags.Raw) != 0 && _builtin.TryGetFunction(c.Name, out BuiltinFunction f) && f.NoParentheses) return null;
            if (ExpanderSupport.NextCharIsOpenParen(_doc.Text, _ctx.ReplaceSpan.End)) return null;
            bool builtin = (c.Flags & CandidateFlags.Raw) != 0;
            if (_parensState == null) _parensState = new FunctionParensState(ExpansionOwner());
            return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, _parensState, CompletionItem.ModePlan,
                builtin ? FunctionParensState.BuiltinMarker : null);
        }

        // ------------------------------------------------------------------ E4 star

        private void AddStarExpansion()
        {
            if (_opts == null || !_opts.ExpandStar) return;
            TokenBuffer tokens = _doc.Tokens;
            int si = _ctx.CaretTokenIndex;
            if (si < 0 || si >= tokens.Count || tokens[si].Kind != TokenKind.Star) return;

            string? qualifier = null;
            int d = si - 1;
            while (d >= 0 && (tokens[d].Kind == TokenKind.LineComment || tokens[d].Kind == TokenKind.BlockComment)) d--;
            if (d >= 0 && tokens[d].Kind == TokenKind.Dot)
            {
                int w = d - 1;
                while (w >= 0 && (tokens[w].Kind == TokenKind.LineComment || tokens[w].Kind == TokenKind.BlockComment)) w--;
                if (w < 0 || (tokens[w].Kind != TokenKind.Word && tokens[w].Kind != TokenKind.QuotedIdentifier)) return;
                qualifier = TokenText.GetIdentifierName(_doc.Text, tokens[w]);
            }

            QueryBlock? block = Inner;
            if (block == null) return;
            var exposed = new List<string?>();
            var columns = new List<List<string>>();
            var recs = new List<ColRec>();
            for (int s = 0; s < block.Sources.Count; s++)
            {
                SourceRef src = block.Sources[s];
                if (qualifier != null && !Eq(src.ExposedName, qualifier)) continue;
                recs.Clear();
                GetSourceColumns(src, recs, 0);
                var names = new List<string>(recs.Count);
                for (int r = 0; r < recs.Count; r++)
                {
                    if (recs[r].Name.Length != 0 && recs[r].Name != "*") names.Add(recs[r].Name);
                }

                if (names.Count == 0) return;
                exposed.Add(src.ExposedName);
                columns.Add(names);
            }

            if (columns.Count == 0) return;
            string text = StarExpander.Compose(exposed, columns, qualifier != null || columns.Count > 1, out int count, out string detail);
            string display = "* (" + count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " columns)";
            _rk.Add(display, CompletionItemKind.StarExpansion, 0, detail, text, (byte)(CandidateFlags.Raw | CandidateFlags.TabOnly));
        }
    }
}
