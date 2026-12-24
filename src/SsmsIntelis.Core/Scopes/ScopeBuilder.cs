using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>
    /// Tolerant single-pass scope builder (scopes-symbols.md section 2). Unknown constructs are skipped by balanced
    /// parentheses (P-03); every loop consumes at least one token per iteration, so incomplete SQL cannot hang or throw.
    /// </summary>
    internal sealed class ScopeBuilder
    {
        private const int MaxNesting = 48;

        private static readonly string[] RowsetNames =
        {
            "OPENJSON", "OPENROWSET", "OPENQUERY", "OPENDATASOURCE", "OPENXML", "STRING_SPLIT", "GENERATE_SERIES",
            "CONTAINSTABLE", "FREETEXTTABLE", "SEMANTICKEYPHRASETABLE", "SEMANTICSIMILARITYTABLE", "SEMANTICSIMILARITYDETAILSTABLE",
        };

        private readonly TokenBuffer _tokens;
        private readonly ITextSource _text;
        private readonly int _first;
        private readonly int _end;
        private readonly List<CteDefinition> _ctes = new List<CteDefinition>();
        private readonly List<QueryBlock> _blocks = new List<QueryBlock>();
        private QueryBlock? _root;
        private SourceRef? _target;
        private int _nesting;

        public ScopeBuilder(TokenBuffer tokens, ITextSource text, StatementInfo statement)
        {
            _tokens = tokens;
            _text = text;
            _first = statement.FirstToken < 0 ? 0 : statement.FirstToken;
            int end = statement.LastToken + 1;
            _end = end > tokens.Count ? tokens.Count : end;
            if (_end < _first) _end = _first;
        }

        public StatementScope Build()
        {
            try
            {
                ParseStatement();
            }
            catch (Exception)
            {
                StatementScope.InternalErrors++;
            }

            QueryBlock root = _root ?? NewBlock(null, _first);
            Finish(root);
            return new StatementScope(_ctes, root, _target, _blocks);
        }

        /// <summary>Creates the column for a select item; deferred to a catalog column where possible. Null for items without a name or for '*'.</summary>
        public static ColumnSymbol? MakeColumn(SelectItem item, QueryBlock block)
        {
            if (item.IsStar || item.Name == null) return null;
            var col = new ColumnSymbol(item.Name, item.InferredType);
            if (col.TypeName == null && item.ColumnRef != null) ResolveColumnRef(col, item.ColumnRef, block);
            return col;
        }

        /// <summary>Finds a source of the block by its exposed name (OrdinalIgnoreCase).</summary>
        public static SourceRef? FindSource(QueryBlock block, string exposedName)
        {
            for (int i = 0; i < block.Sources.Count; i++)
            {
                string? n = block.Sources[i].ExposedName;
                if (n != null && string.Equals(n, exposedName, StringComparison.OrdinalIgnoreCase)) return block.Sources[i];
            }

            return null;
        }

        private static void ResolveColumnRef(ColumnSymbol col, MultiPartName colRef, QueryBlock block)
        {
            SourceRef? src = null;
            string colName = colRef.Last;
            if (colRef.Count >= 2) src = FindSource(block, colRef.Parts[colRef.Count - 2]);
            else if (block.Sources.Count == 1) src = block.Sources[0];
            if (src == null) return;

            if (src.Columns != null)
            {
                for (int i = 0; i < src.Columns.Count; i++)
                {
                    ColumnSymbol sc = src.Columns[i];
                    if (string.Equals(sc.Name, colName, StringComparison.OrdinalIgnoreCase))
                    {
                        col.TypeName = sc.TypeName;
                        col.DeferredTable = sc.DeferredTable;
                        col.DeferredColumn = sc.DeferredColumn;
                        return;
                    }
                }

                return;
            }

            if (src.Kind == SourceKind.CatalogObject && src.Name != null)
            {
                col.DeferredTable = src.Name;
                col.DeferredColumn = colName;
            }
        }

        private static bool IsKw(in Token t, Keyword kw) => t.Kind == TokenKind.Word && t.Keyword == kw;

        private static bool IsClauseWord(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.SELECT: case Keyword.FROM: case Keyword.WHERE: case Keyword.GROUP: case Keyword.HAVING: case Keyword.ORDER:
                case Keyword.UNION: case Keyword.EXCEPT: case Keyword.INTERSECT: case Keyword.JOIN: case Keyword.INNER: case Keyword.LEFT:
                case Keyword.RIGHT: case Keyword.FULL: case Keyword.CROSS: case Keyword.OUTER: case Keyword.APPLY: case Keyword.ON:
                case Keyword.SET: case Keyword.INTO: case Keyword.VALUES: case Keyword.OPTION: case Keyword.PIVOT: case Keyword.UNPIVOT:
                case Keyword.FOR: case Keyword.USING: case Keyword.WHEN: case Keyword.THEN: case Keyword.OUTPUT:
                    return true;
                default:
                    return false;
            }
        }

        private static bool EndsSelectItem(Keyword kw)
        {
            switch (kw)
            {
                case Keyword.FROM: case Keyword.INTO: case Keyword.WHERE: case Keyword.GROUP: case Keyword.HAVING: case Keyword.ORDER:
                case Keyword.UNION: case Keyword.EXCEPT: case Keyword.INTERSECT: case Keyword.OPTION: case Keyword.FOR:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsOperandEnd(in Token t)
        {
            switch (t.Kind)
            {
                case TokenKind.Word:
                    switch (t.Keyword)
                    {
                        case Keyword.AND: case Keyword.OR: case Keyword.NOT: case Keyword.LIKE: case Keyword.IN: case Keyword.IS:
                        case Keyword.BETWEEN: case Keyword.ESCAPE: case Keyword.ALL: case Keyword.ANY: case Keyword.SOME: case Keyword.EXISTS:
                        case Keyword.THEN: case Keyword.ELSE: case Keyword.WHEN: case Keyword.CASE: case Keyword.DISTINCT: case Keyword.COLLATE:
                        case Keyword.OVER: case Keyword.AT: case Keyword.SELECT: case Keyword.TOP: case Keyword.BY: case Keyword.ON:
                            return false;
                        default:
                            return true;
                    }

                case TokenKind.QuotedIdentifier:
                case TokenKind.Variable:
                case TokenKind.SystemVariable:
                case TokenKind.Number:
                case TokenKind.String:
                case TokenKind.UnicodeString:
                case TokenKind.Binary:
                case TokenKind.CloseParen:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsRowsetName(string name)
        {
            for (int i = 0; i < RowsetNames.Length; i++)
            {
                if (string.Equals(RowsetNames[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        private TokenCursor Cursor(int start) => new TokenCursor(_tokens, _text, start, _end);

        private QueryBlock NewBlock(QueryBlock? parent, int first)
        {
            var b = new QueryBlock { Parent = parent, FirstToken = first, LastToken = first };
            _blocks.Add(b);
            return b;
        }

        private int PrevNc(int i, int floor) => TokenUtil.PrevNc(_tokens, i < _first ? _first : i, floor);

        private bool IsSubqueryStart(in TokenCursor c)
        {
            return c.Is(TokenKind.OpenParen) && IsKw(c.Peek(1), Keyword.SELECT);
        }

        // ------------------------------------------------------------------ statement level

        private void ParseStatement()
        {
            TokenCursor c = Cursor(_first);
            if (c.AtEnd)
            {
                _root = NewBlock(null, _first);
                return;
            }

            if (c.Is(Keyword.WITH) && !IsKw(c.Peek(1), Keyword.XMLNAMESPACES)) ParseCtes(ref c);
            else if (c.Is(Keyword.WITH)) SkipXmlNamespaces(ref c);

            if (c.AtEnd)
            {
                _root = NewBlock(null, PrevNc(_end - 1, _first));
                return;
            }

            Token t = c.Current;
            if (t.Kind == TokenKind.Word && (t.Keyword == Keyword.INSERT || t.Keyword == Keyword.UPDATE || t.Keyword == Keyword.DELETE || t.Keyword == Keyword.MERGE))
            {
                ParseDml(ref c);
            }
            else if (IsKw(t, Keyword.SELECT) || IsSubqueryStart(c))
            {
                _root = ParseQuery(ref c, null);
                ScanRoot(ref c, _root, true);
            }
            else
            {
                _root = NewBlock(null, c.Index);
                ScanRoot(ref c, _root, false);
            }
        }

        private void ScanRoot(ref TokenCursor c, QueryBlock root, bool selectBlock)
        {
            // Stray ')' or ';' stops ScanBlock; step over it and keep looking for subqueries.
            while (!c.AtEnd)
            {
                if (selectBlock && (c.Is(Keyword.UNION) || c.Is(Keyword.EXCEPT) || c.Is(Keyword.INTERSECT)))
                {
                    c.Next();
                    if (c.Is(Keyword.ALL)) c.Next();
                    ParseQueryTerm(ref c, null);
                    continue;
                }

                ScanBlock(ref c, root, false);
                if (!c.AtEnd) c.Next();
            }
        }

        private void SkipXmlNamespaces(ref TokenCursor c)
        {
            c.Next();
            c.Next();
            if (c.Is(TokenKind.OpenParen)) c.SkipBalancedParens();
            if (c.Is(TokenKind.Comma))
            {
                c.Next();
                ParseCteList(ref c);
            }
        }

        private void ParseCtes(ref TokenCursor c)
        {
            c.Next();
            ParseCteList(ref c);
        }

        private void ParseCteList(ref TokenCursor c)
        {
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind != TokenKind.Word && t.Kind != TokenKind.QuotedIdentifier) break;
                if (t.Kind == TokenKind.Word && (t.Flags & TokenFlags.Reserved) != 0) break;

                var def = new CteDefinition(TokenText.GetIdentifierName(_text, t));
                _ctes.Add(def);
                c.Next();
                List<ColumnSymbol>? explicitCols = null;
                if (c.Is(TokenKind.OpenParen)) explicitCols = ReadNameList(ref c);
                if (c.Is(Keyword.AS)) c.Next();
                if (c.Is(TokenKind.OpenParen))
                {
                    if (IsSubqueryStart(c) && _nesting < MaxNesting)
                    {
                        c.Next();
                        def.Body = ParseQuery(ref c, null);
                        if (c.Is(TokenKind.CloseParen)) c.Next();
                    }
                    else
                    {
                        c.SkipBalancedParens();
                    }
                }

                def.Columns = explicitCols != null && explicitCols.Count > 0 ? explicitCols : MakeColumns(def.Body);
                if (c.Is(TokenKind.Comma))
                {
                    c.Next();
                    continue;
                }

                break;
            }
        }

        private List<ColumnSymbol> MakeColumns(QueryBlock? block)
        {
            var list = new List<ColumnSymbol>();
            if (block == null) return list;
            for (int i = 0; i < block.SelectItems.Count; i++)
            {
                ColumnSymbol? col = MakeColumn(block.SelectItems[i], block);
                if (col != null) list.Add(col);
            }

            return list;
        }

        private List<ColumnSymbol> ReadNameList(ref TokenCursor c)
        {
            var list = new List<ColumnSymbol>();
            c.Next();
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind == TokenKind.CloseParen)
                {
                    c.Next();
                    break;
                }

                if (t.Kind == TokenKind.Word || t.Kind == TokenKind.QuotedIdentifier) list.Add(new ColumnSymbol(TokenText.GetIdentifierName(_text, t)));
                c.Next();
            }

            return list;
        }

        // ------------------------------------------------------------------ DML

        private void ParseDml(ref TokenCursor c)
        {
            Keyword kw = c.Current.Keyword;
            QueryBlock root = NewBlock(null, c.Index);
            _root = root;
            c.Next();
            SkipTop(ref c);
            SourceRef? target;
            switch (kw)
            {
                case Keyword.INSERT:
                    if (c.Is(Keyword.INTO)) c.Next();
                    target = ReadDmlTarget(ref c);
                    SkipHints(ref c);
                    if (c.Is(TokenKind.OpenParen) && !IsSubqueryStart(c)) c.SkipBalancedParens();
                    break;
                case Keyword.DELETE:
                    if (c.Is(Keyword.FROM)) c.Next();
                    target = ReadDmlTarget(ref c);
                    SkipHints(ref c);
                    break;
                case Keyword.MERGE:
                    if (c.Is(Keyword.INTO)) c.Next();
                    target = ReadDmlTarget(ref c);
                    SkipHints(ref c);
                    if (target != null)
                    {
                        if (c.TryReadAlias(out string? alias)) target.Alias = alias;
                        target.LastToken = PrevNc(c.Index - 1, target.FirstToken);
                        root.Sources.Add(target);
                    }

                    break;
                default:
                    target = ReadDmlTarget(ref c);
                    SkipHints(ref c);
                    break;
            }

            ScanRoot(ref c, root, false);

            if ((kw == Keyword.UPDATE || kw == Keyword.DELETE) && target != null)
            {
                SourceRef? match = null;
                if (target.Name != null && target.Name.Count == 1)
                {
                    for (int i = 0; i < root.Sources.Count; i++)
                    {
                        string? n = root.Sources[i].ExposedName;
                        if (n != null && string.Equals(n, target.Name.Last, StringComparison.OrdinalIgnoreCase))
                        {
                            match = root.Sources[i];
                            break;
                        }
                    }
                }

                if (match != null) target = match;
                else root.Sources.Insert(0, target);
            }

            _target = target;
            if (root.OutputToken >= 0)
            {
                if (kw != Keyword.DELETE) root.Sources.Add(MakePseudo(SourceKind.Inserted, "inserted", target, root.OutputToken));
                if (kw != Keyword.INSERT) root.Sources.Add(MakePseudo(SourceKind.Deleted, "deleted", target, root.OutputToken));
            }
        }

        private static SourceRef MakePseudo(SourceKind kind, string alias, SourceRef? target, int token)
        {
            return new SourceRef
            {
                Kind = kind,
                Alias = alias,
                Name = target?.Name,
                Columns = target?.Columns,
                FirstToken = token,
                LastToken = token,
            };
        }

        private void SkipTop(ref TokenCursor c)
        {
            if (!c.Is(Keyword.TOP)) return;
            c.Next();
            if (c.Is(TokenKind.OpenParen)) c.SkipBalancedParens();
            else if (!c.AtEnd) c.Next();
            if (c.Is(Keyword.PERCENT)) c.Next();
            if (c.Is(Keyword.WITH) && IsKw(c.Peek(1), Keyword.TIES))
            {
                c.Next();
                c.Next();
            }
        }

        private void SkipHints(ref TokenCursor c)
        {
            if (c.Is(Keyword.WITH) && c.Peek(1).Kind == TokenKind.OpenParen)
            {
                c.Next();
                c.SkipBalancedParens();
            }
        }

        private SourceRef? ReadDmlTarget(ref TokenCursor c)
        {
            if (c.AtEnd) return null;
            Token t = c.Current;
            int start = c.Index;
            MultiPartName? name = null;
            if (t.Kind == TokenKind.Variable)
            {
                name = new MultiPartName(new[] { TokenText.GetString(_text, t) });
                c.Next();
            }
            else if (t.Kind == TokenKind.Word || t.Kind == TokenKind.QuotedIdentifier)
            {
                if (t.Kind == TokenKind.Word && IsClauseWord(t.Keyword)) return null;
                if (!c.TryReadMultiPartName(out name, out _)) return null;
            }

            if (name == null) return null;
            return new SourceRef { Name = name, Kind = Classify(name), FirstToken = start, LastToken = PrevNc(c.Index - 1, start) };
        }

        private SourceKind Classify(MultiPartName name)
        {
            string last = name.Last;
            if (last.Length > 0)
            {
                if (last[0] == '#') return SourceKind.TempTable;
                if (last[0] == '@') return SourceKind.TableVariable;
                if (name.Count == 1 && FindCte(last) != null) return SourceKind.Cte;
            }

            return SourceKind.CatalogObject;
        }

        private CteDefinition? FindCte(string name)
        {
            for (int i = 0; i < _ctes.Count; i++)
            {
                if (string.Equals(_ctes[i].Name, name, StringComparison.OrdinalIgnoreCase)) return _ctes[i];
            }

            return null;
        }

        // ------------------------------------------------------------------ queries

        private QueryBlock ParseQuery(ref TokenCursor c, QueryBlock? parent)
        {
            QueryBlock first = ParseQueryTerm(ref c, parent);
            while (!c.AtEnd && (c.Is(Keyword.UNION) || c.Is(Keyword.EXCEPT) || c.Is(Keyword.INTERSECT)))
            {
                c.Next();
                if (c.Is(Keyword.ALL)) c.Next();
                ParseQueryTerm(ref c, parent);
            }

            return first;
        }

        private QueryBlock ParseQueryTerm(ref TokenCursor c, QueryBlock? parent)
        {
            if (c.Is(TokenKind.OpenParen))
            {
                if (_nesting >= MaxNesting)
                {
                    QueryBlock skipped = NewBlock(parent, c.Index);
                    c.SkipBalancedParens();
                    skipped.LastToken = PrevNc(c.Index - 1, skipped.FirstToken);
                    return skipped;
                }

                _nesting++;
                c.Next();
                QueryBlock inner = ParseQuery(ref c, parent);
                if (c.Is(TokenKind.CloseParen)) c.Next();
                _nesting--;
                return inner;
            }

            if (c.Is(Keyword.SELECT)) return ParseSelect(ref c, parent);

            return NewBlock(parent, c.AtEnd ? PrevNc(_end - 1, _first) : c.Index);
        }

        private QueryBlock ParseSelect(ref TokenCursor c, QueryBlock? parent)
        {
            _nesting++;
            QueryBlock block = NewBlock(parent, c.Index);
            c.Next();
            if (c.Is(Keyword.DISTINCT) || c.Is(Keyword.ALL)) c.Next();
            SkipTop(ref c);
            ParseSelectItems(ref c, block);
            ScanBlock(ref c, block, true);
            block.LastToken = PrevNc(c.Index - 1, block.FirstToken);
            _nesting--;
            return block;
        }

        private void ParseSelectItems(ref TokenCursor c, QueryBlock block)
        {
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind == TokenKind.CloseParen || t.Kind == TokenKind.Semicolon) return;
                if (t.Kind == TokenKind.Word && EndsSelectItem(t.Keyword)) return;
                ParseSelectItem(ref c, block);
                if (c.Is(TokenKind.Comma)) c.Next();
                else return;
            }
        }

        private void ParseSelectItem(ref TokenCursor c, QueryBlock block)
        {
            int first = c.Index;
            int depth = 0;
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind == TokenKind.OpenParen)
                {
                    if (IsSubqueryStart(c)) ParseSubquery(ref c, block);
                    else
                    {
                        depth++;
                        c.Next();
                    }

                    continue;
                }

                if (t.Kind == TokenKind.CloseParen)
                {
                    if (depth == 0) break;
                    depth--;
                }
                else if (depth == 0)
                {
                    if (t.Kind == TokenKind.Comma || t.Kind == TokenKind.Semicolon) break;
                    if (t.Kind == TokenKind.Word && EndsSelectItem(t.Keyword)) break;
                }

                c.Next();
            }

            if (c.Index == first) return;
            int last = PrevNc(c.Index - 1, first);
            AnalyzeItem(block, first, last);
        }

        private void ParseSubquery(ref TokenCursor c, QueryBlock block)
        {
            if (_nesting >= MaxNesting)
            {
                c.SkipBalancedParens();
                return;
            }

            c.Next();
            ParseQuery(ref c, block);
            if (c.Is(TokenKind.CloseParen)) c.Next();
        }

        private void AnalyzeItem(QueryBlock block, int first, int last)
        {
            var item = new SelectItem { FirstToken = first, LastToken = last };
            TokenCursor c = new TokenCursor(_tokens, _text, first, last + 1);
            int exprFirst = c.Index;
            string? alias = null;
            if (!c.AtEnd)
            {
                Token t0 = c.Current;
                Token t1 = c.Peek(1);
                if (t1.Kind == TokenKind.Equals)
                {
                    if (t0.Kind == TokenKind.QuotedIdentifier || (t0.Kind == TokenKind.Word && (t0.Flags & TokenFlags.Reserved) == 0))
                    {
                        alias = TokenText.GetIdentifierName(_text, t0);
                        c.Next();
                        c.Next();
                        exprFirst = c.Index;
                    }
                    else if (t0.Kind == TokenKind.Variable)
                    {
                        c.Next();
                        c.Next();
                        exprFirst = c.Index;
                    }
                }
            }

            int exprLast = last;
            if (exprFirst <= last && alias == null)
            {
                // trailing alias: [AS] name
                Token lastTok = _tokens[last];
                int p = PrevNc(last - 1, first);
                if (p >= exprFirst && p < last)
                {
                    Token pt = _tokens[p];
                    bool nameLike = lastTok.Kind == TokenKind.QuotedIdentifier || lastTok.Kind == TokenKind.Word || lastTok.Kind == TokenKind.String;
                    if (nameLike && IsKw(pt, Keyword.AS))
                    {
                        alias = lastTok.Kind == TokenKind.String ? StringContent(lastTok) : TokenText.GetIdentifierName(_text, lastTok);
                        exprLast = PrevNc(p - 1, first);
                        if (exprLast < exprFirst) exprLast = exprFirst - 1;
                    }
                    else if ((lastTok.Kind == TokenKind.QuotedIdentifier || (lastTok.Kind == TokenKind.Word && (lastTok.Flags & TokenFlags.Reserved) == 0))
                        && IsOperandEnd(pt))
                    {
                        alias = TokenText.GetIdentifierName(_text, lastTok);
                        exprLast = p;
                    }
                }
            }

            item.FirstToken = exprFirst;
            item.LastToken = exprLast < exprFirst ? exprFirst : exprLast;
            if (exprFirst <= exprLast)
            {
                TokenCursor e = new TokenCursor(_tokens, _text, exprFirst, exprLast + 1);
                Token t = e.Current;
                if (t.Kind == TokenKind.Star && e.Peek(1).Kind == TokenKind.None)
                {
                    item.IsStar = true;
                }
                else if (t.Kind == TokenKind.QuotedIdentifier || (t.Kind == TokenKind.Word && (t.Flags & TokenFlags.Reserved) == 0))
                {
                    if (e.TryReadMultiPartName(out MultiPartName? name, out _) && name != null)
                    {
                        if (e.AtEnd)
                        {
                            item.ColumnRef = name;
                        }
                        else if (e.Is(TokenKind.Dot))
                        {
                            e.Next();
                            if (e.Is(TokenKind.Star) && e.Peek(1).Kind == TokenKind.None)
                            {
                                item.IsStar = true;
                                item.StarQualifier = name;
                            }
                        }
                    }
                }

                if (!item.IsStar && item.ColumnRef == null) item.InferredType = TypeInference.Infer(_tokens, _text, exprFirst, exprLast, null);
            }

            item.Name = item.IsStar ? null : alias ?? item.ColumnRef?.Last;
            block.SelectItems.Add(item);
        }

        private string StringContent(in Token t)
        {
            int start = t.Start + 1;
            int end = t.End;
            if ((t.Flags & TokenFlags.Unterminated) == 0 && end > start) end--;
            return TypeNames.Slice(_text, start, end);
        }

        // ------------------------------------------------------------------ clauses

        private void ScanBlock(ref TokenCursor c, QueryBlock block, bool selectBlock)
        {
            int depth = 0;
            int groupDepth = 0;
            bool inFrom = false;
            while (!c.AtEnd)
            {
                Token t = c.Current;
                switch (t.Kind)
                {
                    case TokenKind.CloseParen:
                        if (depth == 0)
                        {
                            if (groupDepth == 0) return;
                            groupDepth--;
                            c.Next();
                            continue;
                        }

                        depth--;
                        c.Next();
                        continue;
                    case TokenKind.Semicolon:
                        return;
                    case TokenKind.OpenParen:
                        if (IsSubqueryStart(c)) ParseSubquery(ref c, block);
                        else
                        {
                            depth++;
                            c.Next();
                        }

                        continue;
                    case TokenKind.Comma:
                        c.Next();
                        if (depth == 0 && inFrom) ParseSource(ref c, block, ref groupDepth);
                        continue;
                    case TokenKind.Word:
                        break;
                    default:
                        c.Next();
                        continue;
                }

                Keyword kw = t.Keyword;
                if (kw == Keyword.SELECT)
                {
                    ParseQuery(ref c, block);
                    continue;
                }

                if (depth != 0)
                {
                    c.Next();
                    continue;
                }

                switch (kw)
                {
                    case Keyword.UNION:
                    case Keyword.EXCEPT:
                    case Keyword.INTERSECT:
                        if (selectBlock) return;
                        c.Next();
                        break;
                    case Keyword.FROM:
                    case Keyword.USING:
                    case Keyword.JOIN:
                        inFrom = true;
                        c.Next();
                        ParseSource(ref c, block, ref groupDepth);
                        break;
                    case Keyword.APPLY:
                        inFrom = true;
                        c.Next();
                        ParseSource(ref c, block, ref groupDepth);
                        break;
                    case Keyword.ON:
                        if (inFrom && block.Sources.Count > 0 && block.Sources[block.Sources.Count - 1].OnToken < 0) block.Sources[block.Sources.Count - 1].OnToken = c.Index;
                        c.Next();
                        break;
                    case Keyword.PIVOT:
                    case Keyword.UNPIVOT:
                        ParsePivot(ref c, block);
                        break;
                    case Keyword.INTO:
                        c.Next();
                        if (selectBlock && block.IntoTarget == null) block.IntoTarget = ReadIntoTarget(ref c);
                        inFrom = false;
                        break;
                    case Keyword.OUTPUT:
                        if (!selectBlock && block.OutputToken < 0) block.OutputToken = c.Index;
                        inFrom = false;
                        c.Next();
                        break;
                    case Keyword.WHERE:
                    case Keyword.GROUP:
                    case Keyword.HAVING:
                    case Keyword.ORDER:
                    case Keyword.OPTION:
                    case Keyword.WINDOW:
                    case Keyword.FOR:
                    case Keyword.WHEN:
                    case Keyword.SET:
                        inFrom = false;
                        c.Next();
                        break;
                    default:
                        c.Next();
                        break;
                }
            }
        }

        private MultiPartName? ReadIntoTarget(ref TokenCursor c)
        {
            if (c.AtEnd) return null;
            Token t = c.Current;
            if (t.Kind == TokenKind.Variable)
            {
                c.Next();
                return new MultiPartName(new[] { TokenText.GetString(_text, t) });
            }

            if ((t.Kind == TokenKind.Word && !IsClauseWord(t.Keyword)) || t.Kind == TokenKind.QuotedIdentifier)
            {
                if (c.TryReadMultiPartName(out MultiPartName? name, out _)) return name;
            }

            return null;
        }

        // ------------------------------------------------------------------ sources

        private void ParseSource(ref TokenCursor c, QueryBlock block, ref int groupDepth)
        {
            if (c.AtEnd) return;
            int start = c.Index;
            Token t = c.Current;
            SourceRef? s = null;
            bool allowColumnList = false;
            bool allowHints = false;

            if (t.Kind == TokenKind.OpenParen)
            {
                Token n = c.Peek(1);
                if (IsKw(n, Keyword.SELECT))
                {
                    if (_nesting >= MaxNesting)
                    {
                        c.SkipBalancedParens();
                        return;
                    }

                    c.Next();
                    QueryBlock inner = ParseQuery(ref c, block);
                    if (c.Is(TokenKind.CloseParen)) c.Next();
                    s = new SourceRef { Kind = SourceKind.Derived, Inner = inner };
                    allowColumnList = true;
                }
                else if (IsKw(n, Keyword.VALUES))
                {
                    int close = TokenUtil.MatchParen(_tokens, c.Index, _end);
                    c = Cursor(close >= 0 ? close + 1 : _end);
                    s = new SourceRef { Kind = SourceKind.Values };
                    allowColumnList = true;
                }
                else
                {
                    if (_nesting >= MaxNesting)
                    {
                        c.SkipBalancedParens();
                        return;
                    }

                    // parenthesized join group: FROM (a JOIN b ON ...) JOIN c; the ')' is consumed by ScanBlock
                    groupDepth++;
                    _nesting++;
                    c.Next();
                    ParseSource(ref c, block, ref groupDepth);
                    _nesting--;
                    return;
                }
            }
            else if (t.Kind == TokenKind.Variable)
            {
                s = new SourceRef { Kind = SourceKind.TableVariable, Name = new MultiPartName(new[] { TokenText.GetString(_text, t) }) };
                c.Next();
            }
            else if (t.Kind == TokenKind.QuotedIdentifier || (t.Kind == TokenKind.Word && !IsClauseWord(t.Keyword)))
            {
                if (!c.TryReadMultiPartName(out MultiPartName? name, out _) || name == null) return;
                if (c.Is(TokenKind.OpenParen))
                {
                    s = ParseFunctionSource(ref c, name);
                    allowColumnList = true;
                }
                else
                {
                    s = new SourceRef { Name = name, Kind = Classify(name) };
                    allowHints = true;
                }
            }
            else
            {
                return;
            }

            if (c.TryReadAlias(out string? alias))
            {
                s.Alias = alias;
                if (allowColumnList && c.Is(TokenKind.OpenParen))
                {
                    List<ColumnSymbol> cols = ReadNameList(ref c);
                    if (cols.Count > 0) s.Columns = cols;
                }
            }

            SkipSourceSuffix(ref c, allowHints);
            if (s.Kind == SourceKind.Derived && s.Columns == null) s.Columns = MakeColumns(s.Inner);
            s.FirstToken = start;
            s.LastToken = PrevNc(c.Index - 1, start);
            block.Sources.Add(s);
        }

        private void SkipSourceSuffix(ref TokenCursor c, bool allowLegacyHints)
        {
            while (!c.AtEnd)
            {
                if (c.Is(Keyword.WITH) && c.Peek(1).Kind == TokenKind.OpenParen)
                {
                    c.Next();
                    c.SkipBalancedParens();
                }
                else if (c.Is(Keyword.TABLESAMPLE))
                {
                    c.Next();
                    if (c.IsWord("SYSTEM")) c.Next();
                    if (c.Is(TokenKind.OpenParen)) c.SkipBalancedParens();
                    if (c.IsWord("REPEATABLE"))
                    {
                        c.Next();
                        if (c.Is(TokenKind.OpenParen)) c.SkipBalancedParens();
                    }
                }
                else if (allowLegacyHints && c.Is(TokenKind.OpenParen) && !IsSubqueryStart(c))
                {
                    c.SkipBalancedParens();
                }
                else
                {
                    return;
                }
            }
        }

        private SourceRef ParseFunctionSource(ref TokenCursor c, MultiPartName name)
        {
            int open = c.Index;
            int close = TokenUtil.MatchParen(_tokens, open, _end);
            int args = 0;
            if (close >= 0 && close > open + 1)
            {
                args = 1;
                int depth = 0;
                for (int i = open; i < close; i++)
                {
                    TokenKind k = _tokens[i].Kind;
                    if (k == TokenKind.OpenParen) depth++;
                    else if (k == TokenKind.CloseParen) depth--;
                    else if (k == TokenKind.Comma && depth == 1) args++;
                }
            }

            c.SkipBalancedParens();
            string last = name.Last;
            bool single = name.Count == 1;
            var s = new SourceRef { Name = name, Kind = SourceKind.TableFunction };
            if (single && string.Equals(last, "OPENJSON", StringComparison.OrdinalIgnoreCase))
            {
                s.Kind = SourceKind.OpenJson;
                s.Opaque = true;
                if (c.Is(Keyword.WITH) && c.Peek(1).Kind == TokenKind.OpenParen)
                {
                    c.Next();
                    c.Next();
                    var cols = new List<ColumnSymbol>();
                    ColumnDefParser.Parse(ref c, _tokens, _text, cols);
                    if (c.Is(TokenKind.CloseParen)) c.Next();
                    s.Columns = cols;
                }
                else
                {
                    s.Columns = new[] { new ColumnSymbol("key", "nvarchar(4000)"), new ColumnSymbol("value", "nvarchar(max)"), new ColumnSymbol("type", "int") };
                }
            }
            else if (single && IsRowsetName(last))
            {
                s.Kind = SourceKind.RowsetFunction;
                s.Opaque = true;
                if (string.Equals(last, "STRING_SPLIT", StringComparison.OrdinalIgnoreCase))
                {
                    s.Columns = args >= 3
                        ? new[] { new ColumnSymbol("value"), new ColumnSymbol("ordinal", "bigint") }
                        : new[] { new ColumnSymbol("value") };
                }
                else if (string.Equals(last, "GENERATE_SERIES", StringComparison.OrdinalIgnoreCase))
                {
                    s.Columns = new[] { new ColumnSymbol("value") };
                }
            }

            return s;
        }

        private void ParsePivot(ref TokenCursor c, QueryBlock block)
        {
            bool isPivot = c.Is(Keyword.PIVOT);
            c.Next();
            if (!c.Is(TokenKind.OpenParen) || block.Sources.Count == 0) return;

            SourceRef prev = block.Sources[block.Sources.Count - 1];
            int open = c.Index;
            int close = TokenUtil.MatchParen(_tokens, open, _end);
            int innerEnd = close >= 0 ? close : _end;
            TokenCursor p = new TokenCursor(_tokens, _text, open + 1, innerEnd);

            string? valueCol = null;
            string? pivotCol = null;
            var inNames = new List<string>();
            if (isPivot)
            {
                // agg(x) FOR col IN ([a], [b])
                if (p.Is(TokenKind.Word)) p.Next();
                if (p.Is(TokenKind.OpenParen))
                {
                    TokenCursor q = p;
                    q.Next();
                    if (q.TryReadMultiPartName(out MultiPartName? vn, out _) && vn != null) valueCol = vn.Last;
                    p.SkipBalancedParens();
                }
            }
            else
            {
                // v FOR n IN (a, b)
                if (p.TryReadMultiPartName(out MultiPartName? vn, out _) && vn != null) valueCol = vn.Last;
            }

            if (p.Is(Keyword.FOR))
            {
                p.Next();
                if (p.TryReadMultiPartName(out MultiPartName? pn, out _) && pn != null) pivotCol = pn.Last;
            }

            if (p.Is(Keyword.IN))
            {
                p.Next();
                if (p.Is(TokenKind.OpenParen))
                {
                    p.Next();
                    while (!p.AtEnd)
                    {
                        Token t = p.Current;
                        if (t.Kind == TokenKind.CloseParen) break;
                        if (t.Kind == TokenKind.Word || t.Kind == TokenKind.QuotedIdentifier) inNames.Add(TokenText.GetIdentifierName(_text, t));
                        else if (t.Kind == TokenKind.Number) inNames.Add(TokenText.GetString(_text, t));
                        p.Next();
                    }
                }
            }

            c = Cursor(close >= 0 ? close + 1 : _end);
            var cols = new List<ColumnSymbol>();
            if (isPivot)
            {
                if (prev.Columns != null)
                {
                    for (int i = 0; i < prev.Columns.Count; i++)
                    {
                        string n = prev.Columns[i].Name;
                        if (valueCol != null && string.Equals(n, valueCol, StringComparison.OrdinalIgnoreCase)) continue;
                        if (pivotCol != null && string.Equals(n, pivotCol, StringComparison.OrdinalIgnoreCase)) continue;
                        cols.Add(prev.Columns[i]);
                    }
                }

                for (int i = 0; i < inNames.Count; i++) cols.Add(new ColumnSymbol(inNames[i]));
            }
            else
            {
                if (prev.Columns != null)
                {
                    for (int i = 0; i < prev.Columns.Count; i++)
                    {
                        if (ContainsIgnoreCase(inNames, prev.Columns[i].Name)) continue;
                        cols.Add(prev.Columns[i]);
                    }
                }

                if (valueCol != null) cols.Add(new ColumnSymbol(valueCol));
                if (pivotCol != null) cols.Add(new ColumnSymbol(pivotCol));
            }

            var s = new SourceRef
            {
                Kind = isPivot ? SourceKind.Pivot : SourceKind.Unpivot,
                Opaque = true,
                Columns = cols,
                FirstToken = prev.FirstToken,
            };
            if (c.TryReadAlias(out string? alias)) s.Alias = alias;
            s.LastToken = PrevNc(c.Index - 1, prev.FirstToken);
            block.Sources[block.Sources.Count - 1] = s;
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        // ------------------------------------------------------------------ finishing

        private void Finish(QueryBlock root)
        {
            // DML and generic roots cover the whole statement; query roots keep the range of their first term.
            if (root.SelectItems.Count == 0 && _end > _first) root.LastToken = _end - 1;
            else if (root.LastToken < root.FirstToken) root.LastToken = root.FirstToken;

            for (int b = 0; b < _blocks.Count; b++)
            {
                List<SourceRef> sources = _blocks[b].Sources;
                for (int i = 0; i < sources.Count; i++) FixCte(sources[i]);
            }

            if (_target != null) FixCte(_target);
        }

        private void FixCte(SourceRef s)
        {
            if (s.Kind != SourceKind.Cte || s.Name == null) return;
            CteDefinition? def = FindCte(s.Name.Last);
            if (def == null) return;
            if (s.Columns == null) s.Columns = def.Columns;
            if (s.Inner == null) s.Inner = def.Body;
        }
    }
}
