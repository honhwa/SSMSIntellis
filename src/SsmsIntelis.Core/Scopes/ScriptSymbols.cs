using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Scopes
{
    /// <summary>A variable, table variable or module parameter.</summary>
    internal sealed class VariableSymbol
    {
        /// <summary>Creates a variable.</summary>
        /// <param name="name">Name including '@'.</param>
        public VariableSymbol(string name)
        {
            Name = name;
        }

        /// <summary>Name including '@'.</summary>
        public string Name { get; }

        /// <summary>Type in catalog format; null for table variables or unknown types.</summary>
        public string? TypeName { get; set; }

        /// <summary>True for TABLE variables.</summary>
        public bool IsTable { get; set; }

        /// <summary>Columns of a table variable.</summary>
        public IReadOnlyList<ColumnSymbol>? Columns { get; set; }

        /// <summary>True for procedure and function parameters.</summary>
        public bool IsParameter { get; set; }
    }

    /// <summary>A temp table known from the script.</summary>
    internal sealed class TempTableSymbol
    {
        /// <summary>Creates a temp table.</summary>
        /// <param name="name">Name including '#'.</param>
        public TempTableSymbol(string name)
        {
            Name = name;
        }

        /// <summary>Name including '#' or '##'.</summary>
        public string Name { get; }

        /// <summary>Columns.</summary>
        public List<ColumnSymbol> Columns { get; } = new List<ColumnSymbol>();
    }

    /// <summary>Variables and temp tables visible at the caret (scopes-symbols.md section 3, P-11).</summary>
    internal sealed class ScriptSymbols
    {
        private static readonly ConditionalWeakTable<DocumentState, CacheEntry> Cache = new ConditionalWeakTable<DocumentState, CacheEntry>();

        private ScriptSymbols(List<VariableSymbol> variables, List<TempTableSymbol> tempTables)
        {
            Variables = variables;
            TempTables = tempTables;
        }

        /// <summary>Symbols of an empty script.</summary>
        public static ScriptSymbols Empty { get; } = new ScriptSymbols(new List<VariableSymbol>(), new List<TempTableSymbol>());

        /// <summary>Variables of the current batch declared before the caret.</summary>
        public IReadOnlyList<VariableSymbol> Variables { get; }

        /// <summary>Temp tables of the whole script before the caret, after ALTER/DROP.</summary>
        public IReadOnlyList<TempTableSymbol> TempTables { get; }

        /// <summary>Finds a variable (OrdinalIgnoreCase), later declarations win.</summary>
        /// <param name="name">Name including '@'.</param>
        public VariableSymbol? FindVariable(string name)
        {
            for (int i = Variables.Count - 1; i >= 0; i--)
            {
                if (string.Equals(Variables[i].Name, name, StringComparison.OrdinalIgnoreCase)) return Variables[i];
            }

            return null;
        }

        /// <summary>Finds a temp table (OrdinalIgnoreCase).</summary>
        /// <param name="name">Name including '#'.</param>
        public TempTableSymbol? FindTempTable(string name)
        {
            for (int i = TempTables.Count - 1; i >= 0; i--)
            {
                if (string.Equals(TempTables[i].Name, name, StringComparison.OrdinalIgnoreCase)) return TempTables[i];
            }

            return null;
        }

        /// <summary>Builds the symbols visible at <paramref name="caretToken"/>. Never throws on incomplete SQL.</summary>
        /// <param name="tokens">Tokens.</param>
        /// <param name="text">Text.</param>
        /// <param name="index">Statement index over the tokens.</param>
        /// <param name="caretToken">Caret token index (the token at or before the caret).</param>
        public static ScriptSymbols Build(TokenBuffer tokens, ITextSource text, StatementIndex index, int caretToken)
        {
            if (tokens.Count == 0) return Empty;
            int ct = Clamp(caretToken, tokens.Count);
            StatementInfo cs = index.Locate(ct);
            return BuildCore(tokens, text, index, cs, ct, IncludesCaretStatement(tokens, cs, ct));
        }

        /// <summary>Cached build for a document, keyed by (Version, batch, caret statement).</summary>
        /// <param name="document">Document.</param>
        /// <param name="caretToken">Caret token index.</param>
        public static ScriptSymbols Get(DocumentState document, int caretToken)
        {
            TokenBuffer tokens = document.Tokens;
            if (tokens.Count == 0) return Empty;
            int ct = Clamp(caretToken, tokens.Count);
            StatementInfo cs = document.Statements.Locate(ct);
            return GetCached(document, cs, ct, IncludesCaretStatement(tokens, cs, ct));
        }

        /// <summary>Cached build for the symbols visible in <paramref name="statement"/> (declarations of the statement itself included).</summary>
        /// <param name="document">Document.</param>
        /// <param name="statement">Caret statement.</param>
        public static ScriptSymbols Get(DocumentState document, StatementInfo statement)
        {
            if (document.Tokens.Count == 0) return Empty;
            return GetCached(document, statement, statement.LastToken, false);
        }

        private static ScriptSymbols GetCached(DocumentState document, StatementInfo cs, int caretToken, bool includeCaret)
        {
            CacheEntry entry = Cache.GetOrCreateValue(document);
            int declareKey = cs.Kind == StatementKind.Declare ? caretToken : -1;
            if (entry.Value != null && entry.Version == document.Version && entry.Batch == cs.BatchIndex && entry.StatementFirst == cs.FirstToken
                && entry.DeclareKey == declareKey && entry.IncludeCaret == includeCaret)
            {
                return entry.Value;
            }

            ScriptSymbols value = BuildCore(document.Tokens, document.Text, document.Statements, cs, caretToken, includeCaret);
            entry.Version = document.Version;
            entry.Batch = cs.BatchIndex;
            entry.StatementFirst = cs.FirstToken;
            entry.DeclareKey = declareKey;
            entry.IncludeCaret = includeCaret;
            entry.Value = value;
            return value;
        }

        private static int Clamp(int token, int count) => token < 0 ? 0 : token >= count ? count - 1 : token;

        // A caret on the ';' that ends a statement is after that statement.
        private static bool IncludesCaretStatement(TokenBuffer tokens, StatementInfo cs, int caretToken)
        {
            return !cs.IsEmpty && caretToken == cs.LastToken && tokens[caretToken].Kind == TokenKind.Semicolon;
        }

        private static ScriptSymbols BuildCore(TokenBuffer tokens, ITextSource text, StatementIndex index, StatementInfo cs, int caretToken, bool includeCaret)
        {
            var walker = new SymbolWalker(tokens, text, cs.BatchIndex);
            int endToken = includeCaret ? cs.LastToken : cs.FirstToken - 1;
            if (endToken >= 0) index.ForEachStatement(0, endToken, walker.Visitor);
            if (!includeCaret && cs.Kind == StatementKind.Declare && !cs.IsEmpty)
            {
                walker.ParseDeclare(cs, Math.Min(caretToken, cs.LastToken) + 1);
            }

            return new ScriptSymbols(walker.Variables, walker.TempTables);
        }

        private sealed class CacheEntry
        {
            public int Version = -1;
            public int Batch;
            public int StatementFirst;
            public int DeclareKey;
            public bool IncludeCaret;
            public ScriptSymbols? Value;
        }
    }

    /// <summary>Walks statements before the caret and collects variables and temp tables.</summary>
    internal sealed class SymbolWalker
    {
        private readonly TokenBuffer _tokens;
        private readonly ITextSource _text;
        private readonly int _batch;

        public SymbolWalker(TokenBuffer tokens, ITextSource text, int batch)
        {
            _tokens = tokens;
            _text = text;
            _batch = batch;
            Visitor = Visit;
        }

        public StatementVisitor Visitor { get; }

        public List<VariableSymbol> Variables { get; } = new List<VariableSymbol>();

        public List<TempTableSymbol> TempTables { get; } = new List<TempTableSymbol>();

        private void Visit(in StatementInfo st)
        {
            if (st.IsEmpty) return;
            switch (st.Kind)
            {
                case StatementKind.Declare:
                    if (st.BatchIndex == _batch) ParseDeclare(st, st.LastToken + 1);
                    break;
                case StatementKind.ModuleHeader:
                    if (st.BatchIndex == _batch) ParseModuleHeader(st);
                    break;
                case StatementKind.Create:
                    ParseCreateTable(st);
                    break;
                case StatementKind.Alter:
                    ParseAlterTable(st);
                    break;
                case StatementKind.Drop:
                    ParseDropTable(st);
                    break;
                case StatementKind.Select:
                case StatementKind.With:
                    if (HasInto(st)) ParseSelectInto(st);
                    break;
            }
        }

        // ------------------------------------------------------------------ variables

        public void ParseDeclare(in StatementInfo st, int limit)
        {
            var c = new TokenCursor(_tokens, _text, st.FirstToken, limit);
            if (!c.Is(Keyword.DECLARE)) return;
            c.Next();
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind != TokenKind.Variable) return;
                var v = new VariableSymbol(TokenText.GetString(_text, t));
                c.Next();
                if (c.Is(Keyword.AS)) c.Next();
                if (c.Is(Keyword.TABLE))
                {
                    c.Next();
                    v.IsTable = true;
                    v.Columns = ReadTableBody(ref c);
                }
                else
                {
                    v.TypeName = TypeNames.ReadType(ref c, _tokens, _text);
                }

                AddVariable(v);
                ColumnDefParser.SkipToListSeparator(ref c);
                if (c.AtEnd) return;
                c.Next();
            }
        }

        private List<ColumnSymbol> ReadTableBody(ref TokenCursor c)
        {
            var cols = new List<ColumnSymbol>();
            if (c.Is(TokenKind.OpenParen))
            {
                c.Next();
                ColumnDefParser.Parse(ref c, _tokens, _text, cols);
                if (c.Is(TokenKind.CloseParen)) c.Next();
            }

            return cols;
        }

        private void ParseModuleHeader(in StatementInfo st)
        {
            var c = new TokenCursor(_tokens, _text, st.FirstToken, st.LastToken + 1);
            c.Next();
            if (c.Is(Keyword.OR))
            {
                c.Next();
                if (c.Is(Keyword.ALTER)) c.Next();
            }

            bool isFunction = c.Is(Keyword.FUNCTION);
            if (!isFunction && !c.Is(Keyword.PROC) && !c.Is(Keyword.PROCEDURE)) return;
            c.Next();
            c.TryReadMultiPartName(out _, out _);
            bool paren = c.Is(TokenKind.OpenParen);
            if (paren) c.Next();
            ReadParameters(ref c, paren);
            if (paren && c.Is(TokenKind.CloseParen)) c.Next();
            if (!isFunction) return;

            while (!c.AtEnd && !c.Is(Keyword.RETURNS)) c.Next();
            if (!c.Is(Keyword.RETURNS)) return;
            c.Next();
            if (c.Is(TokenKind.Variable))
            {
                var v = new VariableSymbol(TokenText.GetString(_text, c.Current));
                c.Next();
                if (c.Is(Keyword.TABLE))
                {
                    c.Next();
                    v.IsTable = true;
                    v.Columns = ReadTableBody(ref c);
                    AddVariable(v);
                }
            }
        }

        private void ReadParameters(ref TokenCursor c, bool paren)
        {
            while (!c.AtEnd)
            {
                Token t = c.Current;
                if (t.Kind == TokenKind.Comma)
                {
                    c.Next();
                    continue;
                }

                if (t.Kind != TokenKind.Variable) return;
                var v = new VariableSymbol(TokenText.GetString(_text, t)) { IsParameter = true };
                c.Next();
                if (c.Is(Keyword.AS)) c.Next();
                v.TypeName = TypeNames.ReadType(ref c, _tokens, _text);
                AddVariable(v);
                int depth = 0;
                while (!c.AtEnd)
                {
                    Token u = c.Current;
                    if (u.Kind == TokenKind.Comma && depth == 0) break;
                    if (u.Kind == TokenKind.CloseParen && depth == 0) break;
                    if (!paren && depth == 0 && u.Kind == TokenKind.Word && (u.Keyword == Keyword.AS || u.Keyword == Keyword.WITH || u.Keyword == Keyword.FOR)) break;
                    if (u.Kind == TokenKind.OpenParen) depth++;
                    else if (u.Kind == TokenKind.CloseParen) depth--;
                    c.Next();
                }

                if (!c.Is(TokenKind.Comma)) return;
            }
        }

        private void AddVariable(VariableSymbol v)
        {
            for (int i = 0; i < Variables.Count; i++)
            {
                if (string.Equals(Variables[i].Name, v.Name, StringComparison.OrdinalIgnoreCase))
                {
                    Variables.RemoveAt(i);
                    break;
                }
            }

            Variables.Add(v);
        }

        // ------------------------------------------------------------------ temp tables

        private TempTableSymbol? FindTemp(string name)
        {
            for (int i = 0; i < TempTables.Count; i++)
            {
                if (string.Equals(TempTables[i].Name, name, StringComparison.OrdinalIgnoreCase)) return TempTables[i];
            }

            return null;
        }

        private void SetTemp(string name, List<ColumnSymbol> columns)
        {
            TempTableSymbol? old = FindTemp(name);
            if (old != null) TempTables.Remove(old);
            var sym = new TempTableSymbol(name);
            sym.Columns.AddRange(columns);
            TempTables.Add(sym);
        }

        private static bool IsTempName(MultiPartName? name) => name != null && name.Count >= 1 && name.Last.Length > 0 && name.Last[0] == '#';

        private void ParseCreateTable(in StatementInfo st)
        {
            var c = new TokenCursor(_tokens, _text, st.FirstToken, st.LastToken + 1);
            if (!c.Is(Keyword.CREATE)) return;
            c.Next();
            if (!c.Is(Keyword.TABLE)) return;
            c.Next();
            if (!c.TryReadMultiPartName(out MultiPartName? name, out _) || !IsTempName(name)) return;
            List<ColumnSymbol> cols = ReadTableBody(ref c);
            SetTemp(name!.Last, cols);
        }

        private void ParseAlterTable(in StatementInfo st)
        {
            var c = new TokenCursor(_tokens, _text, st.FirstToken, st.LastToken + 1);
            if (!c.Is(Keyword.ALTER)) return;
            c.Next();
            if (!c.Is(Keyword.TABLE)) return;
            c.Next();
            if (!c.TryReadMultiPartName(out MultiPartName? name, out _) || !IsTempName(name)) return;
            TempTableSymbol? sym = FindTemp(name!.Last);
            if (sym == null) return;

            if (c.Is(Keyword.ADD))
            {
                c.Next();
                var added = new List<ColumnSymbol>();
                ColumnDefParser.Parse(ref c, _tokens, _text, added);
                for (int i = 0; i < added.Count; i++) PutColumn(sym, added[i]);
            }
            else if (c.Is(Keyword.DROP))
            {
                c.Next();
                if (!c.Is(Keyword.COLUMN)) return;
                c.Next();
                if (c.Is(Keyword.IF))
                {
                    c.Next();
                    if (c.Is(Keyword.EXISTS)) c.Next();
                }

                while (!c.AtEnd)
                {
                    Token t = c.Current;
                    if (t.Kind == TokenKind.Word || t.Kind == TokenKind.QuotedIdentifier)
                    {
                        RemoveColumn(sym, TokenText.GetIdentifierName(_text, t));
                    }
                    else if (t.Kind != TokenKind.Comma)
                    {
                        return;
                    }

                    c.Next();
                }
            }
            else if (c.Is(Keyword.ALTER))
            {
                c.Next();
                if (c.Is(Keyword.COLUMN)) c.Next();
                if (c.AtEnd) return;
                Token t = c.Current;
                if (t.Kind != TokenKind.Word && t.Kind != TokenKind.QuotedIdentifier) return;
                string colName = TokenText.GetIdentifierName(_text, t);
                c.Next();
                string? type = TypeNames.ReadType(ref c, _tokens, _text);
                PutColumn(sym, new ColumnSymbol(colName, type));
            }
        }

        private static void PutColumn(TempTableSymbol sym, ColumnSymbol col)
        {
            for (int i = 0; i < sym.Columns.Count; i++)
            {
                if (string.Equals(sym.Columns[i].Name, col.Name, StringComparison.OrdinalIgnoreCase))
                {
                    sym.Columns[i] = col;
                    return;
                }
            }

            sym.Columns.Add(col);
        }

        private static void RemoveColumn(TempTableSymbol sym, string name)
        {
            for (int i = 0; i < sym.Columns.Count; i++)
            {
                if (string.Equals(sym.Columns[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    sym.Columns.RemoveAt(i);
                    return;
                }
            }
        }

        private void ParseDropTable(in StatementInfo st)
        {
            var c = new TokenCursor(_tokens, _text, st.FirstToken, st.LastToken + 1);
            if (!c.Is(Keyword.DROP)) return;
            c.Next();
            if (!c.Is(Keyword.TABLE)) return;
            c.Next();
            if (c.Is(Keyword.IF))
            {
                c.Next();
                if (c.Is(Keyword.EXISTS)) c.Next();
            }

            while (!c.AtEnd)
            {
                if (!c.TryReadMultiPartName(out MultiPartName? name, out _)) return;
                if (IsTempName(name))
                {
                    TempTableSymbol? sym = FindTemp(name!.Last);
                    if (sym != null) TempTables.Remove(sym);
                }

                if (!c.Is(TokenKind.Comma)) return;
                c.Next();
            }
        }

        // ------------------------------------------------------------------ SELECT INTO

        private bool HasInto(in StatementInfo st)
        {
            int depth = 0;
            int last = st.LastToken < _tokens.Count ? st.LastToken : _tokens.Count - 1;
            for (int i = st.FirstToken; i <= last; i++)
            {
                ref readonly Token t = ref _tokens[i];
                if (t.Kind == TokenKind.OpenParen)
                {
                    depth++;
                }
                else if (t.Kind == TokenKind.CloseParen)
                {
                    depth--;
                }
                else if (depth == 0 && t.Kind == TokenKind.Word)
                {
                    if (t.Keyword == Keyword.INTO) return true;
                    if (t.Keyword == Keyword.FROM) return false;
                }
            }

            return false;
        }

        private void ParseSelectInto(in StatementInfo st)
        {
            StatementScope scope = StatementScope.Build(_tokens, _text, st);
            QueryBlock root = scope.Root;
            MultiPartName? into = root.IntoTarget;
            if (!IsTempName(into)) return;

            var cols = new List<ColumnSymbol>();
            for (int i = 0; i < root.SelectItems.Count; i++)
            {
                SelectItem item = root.SelectItems[i];
                if (item.IsStar)
                {
                    ExpandStar(root, item, cols);
                    continue;
                }

                ColumnSymbol? col = ScopeBuilder.MakeColumn(item, root);
                if (col == null) continue;
                if (col.TypeName == null && col.DeferredTable == null) ResolveLocally(col, item, root);
                cols.Add(col);
            }

            SetTemp(into!.Last, cols);
        }

        private void ResolveLocally(ColumnSymbol col, SelectItem item, QueryBlock block)
        {
            if (item.ColumnRef == null)
            {
                col.TypeName = TypeInference.Infer(_tokens, _text, item.FirstToken, item.LastToken, Variables);
                return;
            }

            MultiPartName r = item.ColumnRef;
            SourceRef? src = null;
            if (r.Count >= 2) src = ScopeBuilder.FindSource(block, r.Parts[r.Count - 2]);
            else if (block.Sources.Count == 1) src = block.Sources[0];
            if (src == null || src.Name == null) return;

            IReadOnlyList<ColumnSymbol>? known = null;
            if (src.Kind == SourceKind.TempTable)
            {
                TempTableSymbol? t = FindTemp(src.Name.Last);
                if (t != null) known = t.Columns;
            }
            else if (src.Kind == SourceKind.TableVariable)
            {
                for (int i = Variables.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(Variables[i].Name, src.Name.Last, StringComparison.OrdinalIgnoreCase))
                    {
                        known = Variables[i].Columns;
                        break;
                    }
                }
            }

            if (known == null) return;
            for (int i = 0; i < known.Count; i++)
            {
                if (string.Equals(known[i].Name, r.Last, StringComparison.OrdinalIgnoreCase))
                {
                    col.TypeName = known[i].TypeName;
                    col.DeferredTable = known[i].DeferredTable;
                    col.DeferredColumn = known[i].DeferredColumn;
                    return;
                }
            }
        }

        private void ExpandStar(QueryBlock root, SelectItem item, List<ColumnSymbol> cols)
        {
            for (int s = 0; s < root.Sources.Count; s++)
            {
                SourceRef src = root.Sources[s];
                if (item.StarQualifier != null)
                {
                    string? exposed = src.ExposedName;
                    if (exposed == null || !string.Equals(exposed, item.StarQualifier.Last, StringComparison.OrdinalIgnoreCase)) continue;
                }

                IReadOnlyList<ColumnSymbol>? known = src.Columns;
                if (known == null && src.Name != null)
                {
                    if (src.Kind == SourceKind.TempTable)
                    {
                        TempTableSymbol? t = FindTemp(src.Name.Last);
                        if (t != null) known = t.Columns;
                    }
                    else if (src.Kind == SourceKind.TableVariable)
                    {
                        for (int i = Variables.Count - 1; i >= 0; i--)
                        {
                            if (string.Equals(Variables[i].Name, src.Name.Last, StringComparison.OrdinalIgnoreCase))
                            {
                                known = Variables[i].Columns;
                                break;
                            }
                        }
                    }
                }

                if (known != null)
                {
                    for (int i = 0; i < known.Count; i++)
                    {
                        ColumnSymbol k = known[i];
                        cols.Add(new ColumnSymbol(k.Name, k.TypeName) { DeferredTable = k.DeferredTable, DeferredColumn = k.DeferredColumn });
                    }
                }
                else if (src.Kind == SourceKind.CatalogObject && src.Name != null)
                {
                    // Whole catalog table: resolved at completion time.
                    cols.Add(new ColumnSymbol("*") { DeferredTable = src.Name, DeferredColumn = "*" });
                }
            }
        }
    }
}
