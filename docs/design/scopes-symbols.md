# ScopeBuilder and ScriptSymbols design

Card: CORE-006. Rules: PLAN §5.5 "ScopeBuilder", P-04, P-05, P-06, P-07, P-11, P-14; engine rules in `core-contracts.md`. Helpers: `TokenCursor` (`statement-locator.md` §5).

## 1. Types (namespace `SsmsIntelis.Core.Scopes`, internal)
```csharp
enum SourceKind : byte { CatalogObject /* table, view, synonym, or unknown name */, TableFunction, RowsetFunction, Derived, Values, Cte,
    TempTable, TableVariable, OpenJson, Pivot, Unpivot, Inserted, Deleted }
sealed class ColumnSymbol { string Name; string TypeName /* null = unknown */; MultiPartName DeferredTable; string DeferredColumn; }
     // Deferred*: SELECT … INTO #t columns copied from a catalog column, resolved at completion time
sealed class SourceRef {
    string Alias;                 // null if none
    MultiPartName Name;           // null for Derived/Values
    SourceKind Kind;
    IReadOnlyList<ColumnSymbol> Columns;   // explicit columns (derived, values, CTE, OPENJSON WITH, PIVOT); null → resolve via catalog / symbols
    QueryBlock Inner;             // derived-table body (for '*' expansion, P-07)
    bool Opaque;                  // PIVOT/UNPIVOT/rowset: no FK join suggestions (P-07)
    int FirstToken, LastToken;
    string ExposedName => Alias ?? Name?.Last;   // the qualifier users type
}
sealed class SelectItem { string Name /* alias or last name part; null if unknown expression */; MultiPartName ColumnRef; bool IsStar; MultiPartName StarQualifier; string InferredType; int FirstToken; int LastToken /* last token of the expression, before AS/alias; GroupByAll needs the verbatim span */; }
sealed class QueryBlock {
    QueryBlock Parent;            // enclosing block (correlated references, P-04)
    int FirstToken, LastToken;
    List<SourceRef> Sources;      // in textual order
    List<SelectItem> SelectItems;
    int OnClauseLimit(int caretToken);  // index into Sources: the last source visible from an ON clause at caretToken
}
sealed class CteDefinition { string Name; IReadOnlyList<ColumnSymbol> Columns; QueryBlock Body; }
sealed class StatementScope {
    IReadOnlyList<CteDefinition> Ctes;
    QueryBlock Root;
    SourceRef Target;             // UPDATE/DELETE/INSERT/MERGE target, resolved to its FROM alias where applicable (P-05)
    QueryBlock FindInnermost(int tokenIndex);
    static StatementScope Build(TokenBuffer tokens, ITextSource text, StatementInfo statement);
}
sealed class ScriptSymbols {
    IReadOnlyList<VariableSymbol> Variables;   // current batch, declared before the caret
    IReadOnlyList<TempTableSymbol> TempTables; // whole script before the caret (session scope), after ALTER/DROP
    static ScriptSymbols Build(TokenBuffer tokens, ITextSource text, StatementIndex index, int caretToken);
}
sealed class VariableSymbol { string Name /* "@x" */; string TypeName; bool IsTable; IReadOnlyList<ColumnSymbol> Columns; bool IsParameter; }
sealed class TempTableSymbol { string Name /* "#t" or "##t" */; List<ColumnSymbol> Columns; }
```
`DocumentState` caches `ScriptSymbols` per `(Version, batch, caret statement index)`. Rebuild is a linear walk over statements of kinds Declare, Create, Alter, Drop, Select (INTO only) and ModuleHeader. Other kinds are skipped by `StatementInfo.Kind` without token parsing.

## 2. ScopeBuilder rules
The builder scans the **whole statement**, including tokens after the caret (so `SELECT | FROM dbo.Orders` sees Orders).
1. **Query blocks:** each SELECT (statement level, after UNION/EXCEPT/INTERSECT, or inside `(`) opens a QueryBlock. A subquery's Parent is the block containing its `(`.
2. **Sources** in FROM / JOIN / APPLY / USING / UPDATE / DELETE / MERGE targets:
   - `name [AS] alias` (multi-part name) → CatalogObject, or TempTable (`#`), TableVariable (`@`), or Cte when the single-part name matches a CTE (OrdinalIgnoreCase).
   - `name(args) [AS] alias` → TableFunction, or RowsetFunction when the name is a Rowset builtin (OPENJSON, OPENROWSET, OPENQUERY, OPENDATASOURCE, OPENXML, STRING_SPLIT, GENERATE_SERIES, CONTAINSTABLE, FREETEXTTABLE…). Args are skipped with `SkipBalancedParens` (P-03).
   - `OPENJSON(…) WITH (col type ['path'] [AS JSON], …) alias` → OpenJson with the WITH columns. Without WITH → columns `key`, `value`, `type`.
   - `STRING_SPLIT(…)` → columns `value` (+ `ordinal` when a third argument exists). `GENERATE_SERIES(…)` → column `value`.
   - `(SELECT …) [AS] alias [(c1, c2)]` → Derived. Columns = the explicit list if present, else the inner block's SelectItems names (items without a name are skipped). `*` items keep `IsStar` and are expanded through `Inner` at completion time (P-07).
   - `(VALUES (…), (…)) [AS] alias (c1, c2, …)` → Values with the listed columns (P-06).
   - `… PIVOT (agg(x) FOR col IN ([a], [b])) [AS] p` → replaces the preceding source with Pivot (Opaque): columns = preceding source columns minus `x` and `col`, plus the IN-list names. When the preceding source's columns are unknown → only the IN-list names. `UNPIVOT (v FOR n IN (a, b)) u` → columns = preceding columns minus the IN list, plus `v` and `n`.
   - `CROSS APPLY (VALUES …) v(c1, c2)` → Values (P-06).
3. **CTEs:** `WITH name [(cols)] AS (body) [, …]`. Columns = the explicit list, else the SelectItems of the body's first query block (the anchor of a recursive CTE). A CTE is visible in all blocks of the statement and in later CTEs.
4. **DML targets (P-05):**
   - `UPDATE a SET … FROM dbo.T a …` → Target = the FROM source whose ExposedName equals `a`.
   - `UPDATE dbo.T SET …` (no FROM, or FROM without that alias) → Target = a CatalogObject source for `dbo.T`, also added to the root block's Sources so SET/WHERE columns resolve. `UPDATE T` without a schema resolves later through `TryGetObject(null, "T")` (default schema).
   - `DELETE [FROM] a FROM dbo.T a` and `DELETE FROM dbo.T WHERE` → same rules.
   - `INSERT [INTO] t …` → Target only (INSERT column list and SELECT body are separate).
   - `MERGE [INTO] t [AS] x USING s [AS] y ON …` → both are root sources; Target = t.
   - `OUTPUT` clause → pseudo sources `inserted` / `deleted` (Kind Inserted/Deleted) whose columns are the Target's columns.
5. **Correlation (P-04):** column candidates come from the innermost block first, then each Parent in turn (lower rank, see the ranker).
6. **ON visibility:** in the ON clause of the k-th join, only Sources[0..k] are visible (T-SQL rule). `OnClauseLimit` returns k.
7. **Select items:** `expr [AS] alias`, `alias = expr`, `x.col`, `col`, `*`, `x.*`. Name = the alias, else the last part of a plain column reference, else null. `InferredType` follows §4.
8. Robustness: the builder never fails. Unknown tokens are skipped. A missing alias or name gives a source with null fields, which CandidateProvider ignores.

## 3. ScriptSymbols rules (P-11)
- **Variables** (current batch only, declared before the caret statement or earlier in it): `DECLARE @a int [= …], @b varchar(10)`; `DECLARE @t TABLE (c1 int, c2 nvarchar(50), …)` (IsTable, Columns); module parameters when the batch begins with a ModuleHeader: `CREATE|ALTER PROC p @a int = 1, @b date OUTPUT AS` (IsParameter); function parameters `CREATE FUNCTION f (@a int)`; `RETURNS @r TABLE (…)` → table variable @r. Cursor names (no `@`) are not variables.
- **Temp tables** (whole script before the caret, in order):
  - `CREATE TABLE #t (col type …, CONSTRAINT …, PRIMARY KEY (…), INDEX …)` → columns from definitions; skip CONSTRAINT/PRIMARY/UNIQUE/INDEX/CHECK/FOREIGN/PERIOD entries. Computed column `c AS expr` → TypeName null.
  - `SELECT … INTO #t FROM …` → columns from the SelectItems; `*` → copies source columns where known (Deferred for catalog tables).
  - `ALTER TABLE #t ADD c1 int[, c2 …]` adds; `ALTER TABLE #t DROP COLUMN c1[, c2]` removes; `ALTER TABLE #t ALTER COLUMN c type` updates the type.
  - `DROP TABLE [IF EXISTS] #t[, #u]` removes the symbol.
  - A later `CREATE TABLE #t` replaces the earlier definition.
- Names compare OrdinalIgnoreCase.

## 4. Type inference (for SELECT INTO and derived columns, P-11)
| Expression | TypeName |
|---|---|
| `CAST(x AS T)`, `TRY_CAST(x AS T)`, `CONVERT(T, x[, s])`, `TRY_CONVERT(T, …)` | T normalized per "Type-name format" below (`CAST(1 AS BIGINT)` → `bigint`) |
| `CASE WHEN … THEN e1 … [ELSE en] END` | type of the first THEN/ELSE branch that isn't the NULL literal |
| integer literal | `int` (`bigint` if > 2147483647) |
| decimal literal `1.5` | `numeric(p,s)` from the digits |
| `'…'` | `varchar(n)` with n = content length; `N'…'` → `nvarchar(n)` |
| `NULL` | null (unknown) |
| plain column reference `x.c` / `c` | Deferred to that column (resolved via catalog or symbols at completion time) |
| variable `@v` | the variable's TypeName |
| anything else (functions, arithmetic) | null (unknown) |

**Type-name format (every `TypeName` this builder or ScriptSymbols sets: DECLARE, parameters, CREATE/ALTER TABLE #t, TABLE variables, OPENJSON WITH, CAST/CONVERT):** when the base name is a built-in type (in `BuiltinCatalog.DataTypes`, OrdinalIgnoreCase) → base name lower-case, `MAX` → `max`, whitespace inside the parentheses removed: `NVARCHAR( MAX )` → `nvarchar(max)`, `DECIMAL(10, 2)` → `decimal(10,2)`. This is the same format as catalog column types (`builtin-catalog.md` §4, `nvarchar(50)`). Any other type name (alias/user types, `dbo.MyType`) is kept as written.

## 5. Examples (CORE-006 unit tests)
| Statement | Expected scope facts |
|---|---|
| `SELECT o.OrderId FROM dbo.Orders o JOIN dbo.Customers AS c ON c.CustomerId = o.CustomerId` | Root sources: [dbo.Orders alias o], [dbo.Customers alias c] |
| `SELECT * FROM (SELECT a = 1, b FROM t) d` | Derived d columns [a, b] |
| `SELECT * FROM (VALUES (1, 'x')) v(Id, Name)` | Values v columns [Id, Name] |
| `SELECT * FROM t CROSS APPLY (VALUES (t.a)) v(x)` | sources [t], [Values v (x)] |
| `SELECT * FROM t CROSS APPLY OPENJSON(t.j) WITH (Id int, Name nvarchar(50)) j` | OpenJson j columns [Id, Name] |
| `SELECT * FROM t CROSS APPLY STRING_SPLIT(t.s, ',') s` | RowsetFunction s columns [value] |
| `WITH c (x, y) AS (SELECT 1, 2) SELECT * FROM c` | Cte c columns [x, y]; root source Kind Cte |
| `WITH c AS (SELECT OrderId AS Id FROM dbo.Orders) SELECT * FROM c` | Cte c columns [Id] |
| `SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = o.OrderId)` | inner block Parent = root; inner sources [l] |
| `UPDATE o SET o.Status = 1 FROM dbo.Orders o` | Target = source alias o (dbo.Orders) |
| `UPDATE Orders SET Status = 1` | Target CatalogObject [Orders] (schema resolved later) |
| `SELECT p.* FROM t PIVOT (SUM(v) FOR k IN ([A], [B])) p` | Pivot p, Opaque, columns include A, B |
| `SELECT * FROM a JOIN b ON | JOIN c ON …` | OnClauseLimit at caret = 1 (a, b visible; c not) |

ScriptSymbols:
| Script before the caret | Symbols |
|---|---|
| `DECLARE @a int, @b TABLE (x int, y varchar(5));` | @a int; @b table (x int, y varchar(5)) |
| `CREATE TABLE #t (Id int PRIMARY KEY, Name nvarchar(50), CONSTRAINT ck CHECK (Id > 0));` | #t [Id int, Name nvarchar(50)] |
| … then `ALTER TABLE #t ADD Age int; ALTER TABLE #t DROP COLUMN Name;` | #t [Id, Age] |
| `SELECT CAST(1 AS bigint) AS A, CASE WHEN 1=1 THEN N'x' END AS B, o.OrderDate INTO #r FROM dbo.Orders o;` | #r [A bigint, B nvarchar(1), OrderDate → deferred dbo.Orders.OrderDate] |
| `DECLARE @x int;\nGO\nSELECT |` | no variables (new batch); temp tables still visible |
| `CREATE PROC p @a int, @b date = NULL OUTPUT AS SELECT |` | @a int (parameter), @b date (parameter) |
| `DROP TABLE IF EXISTS #t;` | #t removed |
| `SELECT CAST(1 AS BIGINT) AS A INTO #r;` | #r [A bigint] |
| `CREATE TABLE #t (N NVARCHAR( MAX ), D DECIMAL(10, 2));` | #t [N nvarchar(max), D decimal(10,2)] |

## 6. Resolved NEEDS-SPEC (2026-12-20, lead-architect)
- **Type-name case (P-11, TEST-003):** §4 said "upper-case base type" but §5 and the tests use `bigint` / `nvarchar(1)`. Decision: lower-case, catalog format (see "Type-name format" in §4). Existing tests match.
- **SelectItem.LastToken** added so CandidateProvider can take a select item's expression text verbatim (GroupByAll, `matcher-ranker.md` §5) and find `OVER` / subqueries inside it.
