# Core contracts and engine rules (Phase 1)

Owner: lead-architect. Implemented by CORE-001 (types and stubs). All other Phase 1 cards code against these signatures. Changing a public signature requires a lead-architect note in this file.

## 1. Engine rules (apply to every file under `src/SsmsIntelis.Core/`)
- **E1 No host dependencies.** netstandard2.0. The only package is `System.Memory` (pinned in `eng/Versions.props`), plus analyzers. No `Microsoft.VisualStudio.*`, `Microsoft.SqlServer.*`, `SqlWorkbench.*` or `EnvDTE*` (D-014, enforced by a build guard).
- **E2 No I/O.** No file, network, registry, environment or clock reads in Core, except reading the embedded `BuiltinCatalog.txt` resource once (lazy) and `Stopwatch` in diagnostics.
- **E3 Ordinal only (P-13).** Use `StringComparison.Ordinal` / `OrdinalIgnoreCase` and `StringComparer.Ordinal` / `OrdinalIgnoreCase`. Never `ToUpper()`/`ToLower()` without `Invariant`, never culture-sensitive `Compare`/`StartsWith`/`IndexOf`. For char folding use `CharFold.ToUpperAscii` (ASCII fast path), else `char.ToUpperInvariant`. Banned-API analyzers enforce this.
- **E4 Hot path = lexing, relexing, matching.** No allocations per token or per candidate: no LINQ, no closures/lambdas capturing locals, no boxing, no `string` creation, no `params` arrays. Use `ReadOnlySpan<char>`, `stackalloc` (≤ 256 chars) and `ArrayPool<T>.Shared`. Allocation is allowed per **request** and bounded by statement size, not document size: analyzer/scope objects for the current statement, and the final ≤ `MaxItems` result items.
- **E5 Never throw out of the facade.** `CompletionEngine.*` catches every exception, returns `CompletionResult.Empty` / `CompletionContext.None`, and calls `options.ErrorSink?.Invoke(ex)` (D-019.7). Internal code may throw only on true bugs; tolerate any malformed SQL.
- **E6 Threading.** `DocumentState` is not thread-safe. The caller serializes `ApplyChange` and `GetCompletions` per document. This includes plain reads: `TokenBuffer` folds pending offset deltas on read (gap buffer, CORE-002 perf fix), so even token reads must not run concurrently with each other or with an edit. `BuiltinCatalog.Default` and `ISchemaCatalog` implementations are immutable and thread-safe.
- **E7 Determinism.** The same text, caret, catalog and options always give the same result order (stable tie-breaks, §6 of matcher-ranker.md).

## 2. Namespaces and folders
| Namespace | Folder | Card |
|---|---|---|
| `SsmsIntelis.Core.Text` | `Text/` | CORE-001 |
| `SsmsIntelis.Core.Lexing` | `Lexing/` | CORE-001 (types), CORE-002 (impl) |
| `SsmsIntelis.Core.Statements` | `Statements/` | CORE-004 |
| `SsmsIntelis.Core.Analysis` | `Analysis/` | CORE-005 |
| `SsmsIntelis.Core.Scopes` | `Scopes/` (incl. ScriptSymbols) | CORE-006 |
| `SsmsIntelis.Core.Catalog` | `Catalog/` | CORE-001 (contracts), CAT-002 (BuiltinCatalog reader) |
| `SsmsIntelis.Core.Matching` | `Matching/` | CORE-003 |
| `SsmsIntelis.Core.Completion` | `Completion/` | CORE-001 (types + stub facade), CORE-007 (impl) |

`InternalsVisibleTo`: `SsmsIntelis.Core.Tests`, `SsmsIntelis.Benchmarks`, `SsmsIntelis.Corpus`.

## 3. Public types (signatures are binding; XML docs required on public members)

### Text
```csharp
public readonly struct TextSpan : IEquatable<TextSpan> {
    public TextSpan(int start, int length);           // throws on negative (construction bug only)
    public int Start { get; } public int Length { get; } public int End => Start + Length;
    public bool Contains(int position) => position >= Start && position < End;
    public bool ContainsOrTouches(int position) => position >= Start && position <= End;
}
public interface ITextSource {                          // VS adapter wraps ITextSnapshot; Playground wraps AvalonEdit snapshot
    int Length { get; }
    char this[int index] { get; }
    void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count);
}
public sealed class StringTextSource : ITextSource { public StringTextSource(string text); public string Text { get; } }
public readonly struct TextChange { public TextChange(int start, int oldLength, int newLength); public int Start, OldLength, NewLength { get; } public int Delta => NewLength - OldLength; }
public static class CharFold { public static char ToUpperAscii(char c); public static bool EqualsIgnoreCase(char a, char b); } // non-ASCII → char.ToUpperInvariant
```

### Lexing (full rules in `lexer.md`)
```csharp
public enum TokenKind : byte { None, Word, QuotedIdentifier, Variable, SystemVariable, String, UnicodeString, Number, Binary,
    Operator, Star, Equals, Dot, Comma, Semicolon, OpenParen, CloseParen, DoubleColon,
    LineComment, BlockComment, BatchSeparator, SqlCmdCommand, SqlCmdVariable, Invalid }
[Flags] public enum TokenFlags : byte { None = 0, Unterminated = 1, PrecededByNewline = 2, TempTable = 4, GlobalTempTable = 8,
    Reserved = 16, DoubleQuoted = 32, NationalPrefix = 64 }
public enum Keyword : ushort { None = 0, /* alphabetical list from lexer.md §4 */ }
public readonly struct Token { public int Start { get; } public int Length { get; } public int End { get; }
    public TokenKind Kind { get; } public TokenFlags Flags { get; } public Keyword Keyword { get; } }   // 12 bytes, layout Sequential Pack=4
public sealed class TokenBuffer : IDisposable {              // pooled storage
    public int Count { get; }
    public ref readonly Token this[int index] { get; }
    public int FindIndexAtOrBefore(int position);            // binary search: last token with Start <= position, or -1
    public void Dispose();
}
public static class Lexer {
    public static void LexAll(ITextSource text, TokenBuffer into);
    public static RelexResult Relex(ITextSource newText, TokenBuffer tokens, TextChange change);
}
public readonly struct RelexResult { public int FirstChangedIndex { get; } public int RemovedCount { get; } public int InsertedCount { get; } }
public static class KeywordTable { public static bool TryGet(ReadOnlySpan<char> word, out Keyword keyword);
    public static bool IsReserved(Keyword keyword); public static string GetText(Keyword keyword); }
public static class TokenText {   // allocation only where documented
    public static string GetString(ITextSource text, in Token token);           // allocates
    public static string GetIdentifierName(ITextSource text, in Token token);   // unquotes [x]/"x", unescapes ]] / "" ; allocates
    public static bool EqualsIgnoreCase(ITextSource text, in Token token, string value);   // no allocation
}
```

### Catalog contracts (implemented by Metadata in Phase 2, by `InMemorySchemaCatalog` in TestKit now)
```csharp
[Flags] public enum ObjectKinds : ushort { None = 0, Table = 1, View = 2, TableFunction = 4, ScalarFunction = 8, Procedure = 16,
    Synonym = 32, TableType = 64, Sequence = 128, AggregateFunction = 256 }
[Flags] public enum ColumnFlags : ushort { None = 0, Nullable = 1, Identity = 2, Computed = 4, Hidden = 8, GeneratedAlways = 16,
    PrimaryKey = 32, RowVersion = 64, GraphInternal = 128 }
public readonly struct CatalogObject { public int Id; public string Schema; public string Name; public ObjectKinds Kind; public int SynonymTargetId; } // -1 = none (read-only props + ctor)
public readonly struct CatalogColumn { public string Name; public string TypeName; public int Ordinal; public ColumnFlags Flags; }
public readonly struct CatalogParameter { public string Name; public string TypeName; public int Ordinal; public bool IsOutput; public bool HasDefault; }
public sealed class CatalogForeignKey { public string Name; public int FromObjectId; public int ToObjectId;
    public IReadOnlyList<string> FromColumns; public IReadOnlyList<string> ToColumns; }
public interface ISchemaCatalog {
    string DatabaseName { get; }
    string DefaultSchema { get; }                         // e.g. "dbo"
    IReadOnlyList<string> Databases { get; }              // server level, includes DatabaseName
    IReadOnlyList<string> Schemas { get; }
    IReadOnlyList<CatalogObject> Objects { get; }         // user objects of the current database
    bool TryGetObject(string schemaOrNull, string name, out CatalogObject obj); // OrdinalIgnoreCase; null schema → DefaultSchema, then "dbo"
    IReadOnlyList<CatalogColumn> GetColumns(int objectId);        // tables, views, table functions, table types; synonyms resolve to target; else empty
    IReadOnlyList<CatalogParameter> GetParameters(int objectId);  // procs and functions; ordered by Ordinal
    IReadOnlyList<CatalogForeignKey> GetForeignKeys(int objectId); // where the object is From or To
}
```
Phase 1 resolves only the current database. Cross-database and linked-server names resolve to "unknown" (v1.x, P-14), and member completion after them returns nothing (never an error). **Phase 4 (D-028):** cross-database names resolve through `ICrossDatabaseCatalog`; see `phase4.md` §1–§2 for all Phase 4 contract additions.

### BuiltinCatalog (format in `builtin-catalog.md`)
```csharp
public enum FunctionCategory : byte { Scalar, Aggregate, Window, Rowset }
public readonly struct BuiltinFunction { public string Name; public FunctionCategory Category; public byte SinceMajor; public bool NoParentheses; public bool IsAggregate => Category == FunctionCategory.Aggregate; }
public readonly struct BuiltinType { public string Name; public byte SinceMajor; public BuiltinTypeFlags Flags; }  // Flags: Length=1, Max=2, Precision=4, Scale=8
public sealed class BuiltinCatalog {
    public static BuiltinCatalog Default { get; }          // Lazy<T>, ExecutionAndPublication; parses the embedded resource
    public static BuiltinCatalog Parse(TextReader reader); // for tests and CatalogGen round-trip
    public IReadOnlyList<BuiltinFunction> Functions { get; }   // sorted OrdinalIgnoreCase
    public IReadOnlyList<BuiltinType> DataTypes { get; }
    public IReadOnlyList<string> SystemVariables { get; }      // "@@ROWCOUNT", …
    public IReadOnlyList<CatalogObject> SystemObjects { get; } // sys.* / INFORMATION_SCHEMA.* (negative Ids)
    public bool TryGetFunction(string name, out BuiltinFunction function);   // OrdinalIgnoreCase
    public IReadOnlyList<CatalogColumn> GetSystemColumns(int systemObjectId);
    public IReadOnlyList<CatalogParameter> GetSystemParameters(int systemObjectId);
}
```

### Completion
```csharp
public enum ContextKind : byte { None, Keyword, ObjectRef, ColumnRef, Member, JoinOn, GroupBy, ExecTarget, ExecArgs, InsertColumns, Variable, DataType, Database }
[Flags] public enum CandidateKinds : uint { None = 0, Keywords = 1 << 0, Databases = 1 << 1, Schemas = 1 << 2, Tables = 1 << 3, Views = 1 << 4,
    TableFunctions = 1 << 5, ScalarFunctions = 1 << 6, AggregateFunctions = 1 << 7, WindowFunctions = 1 << 8, RowsetFunctions = 1 << 9,
    Procedures = 1 << 10, Synonyms = 1 << 11, Columns = 1 << 12, Variables = 1 << 13, SystemVariables = 1 << 14, DataTypes = 1 << 15,
    TableTypes = 1 << 16, TempTables = 1 << 17, TableVariables = 1 << 18, Ctes = 1 << 19, Aliases = 1 << 20, Parameters = 1 << 21,
    JoinConditions = 1 << 22, GroupByAll = 1 << 23 }
public enum ClauseKind : byte { None, StatementStart, Select, Into, From, Join, On, Where, GroupBy, Having, OrderBy, Window, Option, For,
    UpdateTarget, Set, Output, InsertTarget, InsertColumns, Values, DeleteTarget, MergeTarget, Using, MergeWhen, MergeAction,
    Declare, Exec, ExecArgs, Use, SetStatement, Condition, Return, Print, Ddl, Over, Expression }
public sealed class MultiPartName {           // parts left to right, unquoted and unescaped; "" for an empty part as in db..obj
    public MultiPartName(IReadOnlyList<string> parts);
    public IReadOnlyList<string> Parts { get; } public int Count { get; } public string Last { get; }
    public override string ToString();       // parts joined with '.', bracketed when needed
}
public sealed class CompletionContext {
    public static CompletionContext None { get; }
    public ContextKind Kind { get; } public CandidateKinds Allowed { get; } public ClauseKind Clause { get; }
    public TextSpan ReplaceSpan { get; }          // text the chosen item replaces (current word incl. '[' or '@')
    public string Filter { get; }                 // typed text from word start to caret, without '[' ; "" if none
    public bool FilterIsBracketed { get; }
    public MultiPartName Qualifier { get; }       // parts before the trailing '.', or null
    public MultiPartName TargetObject { get; }    // ExecArgs proc, InsertColumns table, JoinOn right-hand source name; else null
    public IReadOnlyList<string> UsedNames { get; }   // ExecArgs: parameters already given; InsertColumns: columns already listed; else empty
    public IReadOnlyList<Keyword> AllowedKeywords { get; } // when Allowed has Keywords
    public int StatementFirstToken { get; } public int StatementLastToken { get; } public int CaretTokenIndex { get; }
}
public enum CompletionItemKind : byte { Keyword, Database, Schema, Table, View, TableFunction, ScalarFunction, AggregateFunction,
    WindowFunction, RowsetFunction, Procedure, Synonym, Column, Variable, SystemVariable, Parameter, DataType, TableType,
    TempTable, TableVariable, Cte, Alias, JoinCondition, GroupByAll }
public sealed class CompletionItem { public string DisplayText; public string InsertText; public CompletionItemKind Kind; public string Detail; public int Score; } // read-only props + ctor
public sealed class CompletionResult { public static CompletionResult Empty { get; } public CompletionContext Context { get; } public IReadOnlyList<CompletionItem> Items { get; } }
public sealed class CompletionOptions { public bool Ranked { get; set; } = true; public int MaxItems { get; set; } = 500;
    public Action<Exception> ErrorSink { get; set; } public static CompletionOptions Default { get; } }
public sealed class DocumentState : IDisposable {
    public DocumentState(ITextSource initial);         // full lex
    public ITextSource Text { get; } public TokenBuffer Tokens { get; } public int Version { get; }
    public void ApplyChange(ITextSource newText, TextChange change);   // incremental relex, invalidates caches, Version++
    public void Reset(ITextSource text);                                // full relex
}
public static class CompletionEngine {
    public static CompletionContext Analyze(DocumentState document, int caret, CompletionOptions options);
    public static CompletionResult GetCompletions(DocumentState document, int caret, ISchemaCatalog catalogOrNull, CompletionOptions options);
}
```
`catalogOrNull == null` is **script-local mode**: keywords, built-ins, variables, temp tables, table variables, CTEs and derived-table columns only (P-21 fallback).

## 4. Pipeline (inside `GetCompletions`)
`DocumentState.Tokens` → `StatementIndex.Locate(caretTokenIndex)` → `ContextAnalyzer.Analyze` → `ScopeBuilder.Build(statement)` + `ScriptSymbols.Get(document, statement)` → `CandidateProvider.Collect(context, scope, symbols, catalog, BuiltinCatalog.Default)` → `Ranker` (top-K with `Matcher`) → `CompletionResult`.
