# Matcher, CandidateProvider and Ranker design

Cards: CORE-003 (Matcher + TopK, standalone), CORE-007 (CandidateProvider, Ranker, engine wiring). Rules: PLAN §5.5 "CandidateProvider + Matcher/Ranker", §1.1 (matching, ordering), P-09, P-13, P-19; engine rules E3/E4/E7.

## 1. Matcher (CORE-003, namespace `SsmsIntelis.Core.Matching`, public static)
```csharp
public enum MatchKind : byte { None = 0, Substring = 1, WordStart = 2, CamelHump = 3, PrefixIgnoreCase = 4, Prefix = 5, ExactIgnoreCase = 6, Exact = 7 }
public static class Matcher {
    public static MatchKind Match(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter);
    public static int Score(ReadOnlySpan<char> candidate, ReadOnlySpan<char> filter, out MatchKind kind);  // 0 when None
}
```
- Empty filter: every candidate matches with `PrefixIgnoreCase`.
- Comparison: ordinal; "ignore case" uses `CharFold.EqualsIgnoreCase` (ASCII fold, else `char.ToUpperInvariant`, never culture). `ß` only equals `ß`. Under the `tr-TR` culture, `i` still matches `I`.
- **Word starts** of a candidate: index 0; an uppercase letter preceded by a lowercase letter or digit; an uppercase letter followed by a lowercase letter and preceded by an uppercase letter (`XMLParser` → X, P); the first letter/digit after `_`, `-`, `.`, space or `$`; a digit preceded by a letter.
- Kinds, checked from best to worst:
  - Exact: equal ordinal. ExactIgnoreCase: equal ignore case.
  - Prefix: the candidate starts with the filter (ordinal). PrefixIgnoreCase: starts with it ignoring case.
  - CamelHump: the filter can be split into consecutive non-empty segments, each matching (ignore case) a prefix of a word, with the words strictly increasing and the first segment starting at word 0. Examples: `bea` → BusinessEntityAddress; `BusEnt` → BusinessEntity; `tc` → TBL_Contact; `soh` → SalesOrderHeader; `sohe` → SalesOrderHeader ("s","o","he"). Backtracking is bounded: candidate ≤ 128 chars and filter ≤ 64 chars (longer → skip CamelHump); at most 128 word starts are considered; the backtracking search stops after 4,000 steps and then reports "no CamelHump" (the candidate falls through to WordStart/Substring). These limits are accepted as implemented in CORE-003 (`Matcher.MaxHumpCandidate/MaxHumpFilter/MaxWords/StepBudget`).
  - WordStart: the filter (ignore case) is a prefix of the text starting at some word start other than 0 (`en` → BusinessEntity, `Id` → CustomerId).
  - Substring: the candidate contains the filter, ignore case (`stome` → Customers).
- **Score** = `(int)kind * 1000 - min(candidate.Length - filter.Length, 200) - (kind == WordStart ? wordStartIndex * 2 : 0)`. Kind dominates. Shorter candidates win within a kind.
- Zero allocations. Word starts go in a `stackalloc` buffer (CORE-003 uses 128 entries).

```csharp
public struct TopK<T> where T : struct { // partial min-heap over (int score, T payload), fixed capacity K, pooled backing array
    public TopK(int capacity, IComparer<T> tieBreak = null);  // tieBreak decides which equal-score entry survives eviction
    public void Offer(int score, in T payload); public int Count { get; }
    public void DrainSorted(Span<(int Score, T Payload)> destination, IComparer<T> tieBreak); // descending score, then tieBreak
    public void Dispose();
}
```
`Offer` is O(log K) and doesn't allocate after construction. The optional constructor tie-break (added in CORE-003) is accepted. **CORE-007 must pass the same comparer to the constructor and to `DrainSorted`** (the §6 order after the score: Display OrdinalIgnoreCase → Display Ordinal → Kind), so the kept set and its order don't depend on offer order when more than K candidates tie at the cut-off.

## 2. Candidate sources (CORE-007, `CandidateProvider`, internal)
Candidates are produced **only** for the kinds in `CompletionContext.Allowed`. A candidate is a struct `{ string Name; CompletionItemKind Kind; int Weight; int Bonus; int Ref; }` where `Ref` points into a per-request side table (detail text, insert text inputs). No `CompletionItem` is allocated before top-K selection.

| CandidateKinds | Source |
|---|---|
| Keywords | `context.AllowedKeywords` (text = `KeywordTable.GetText`) |
| Databases, Schemas | `catalog.Databases`, `catalog.Schemas` (script-local: none) |
| Tables, Views, TableFunctions, ScalarFunctions, Procedures, Synonyms, TableTypes | `catalog.Objects` filtered by kind. Unqualified ObjectRef: objects in **every** schema, with `Detail = schema`. Default-schema objects get Bonus +3 (tie-break only, D-021). Display = name only; InsertText = `schema.name` when the schema isn't the default schema, else `name` |
| AggregateFunctions, WindowFunctions, ScalarFunctions (built-in), RowsetFunctions | `BuiltinCatalog.Default.Functions` by Category (Scalar → ScalarFunctions, etc.). No filtering by `SinceMajor` in v1: functions with SINCE `?` (`SinceMajor == 0`) are shown like the others |
| SystemVariables | `BuiltinCatalog.Default.SystemVariables` |
| DataTypes | `BuiltinCatalog.Default.DataTypes` (+ TableTypes from the catalog) |
| Variables, TableVariables | `ScriptSymbols.Variables` |
| TempTables | `ScriptSymbols.TempTables` |
| Ctes | `StatementScope.Ctes` |
| Aliases | Real aliases only (`SourceRef.Alias != null`) of the visible sources (Detail = source name); an unaliased `dbo.Orders` adds no item (D-021) |
| Columns | see §3 |
| Parameters | `catalog.GetParameters(target)` minus `UsedNames` (OrdinalIgnoreCase); Detail = the parameter's TypeName exactly as the catalog gives it, plus `" OUTPUT"` (one space, upper-case) when it is an output parameter: `int`, `date`, `int OUTPUT`. For `sys.*` procedures: `BuiltinCatalog.GetSystemParameters` |
| JoinConditions | FK-based `a.Col = b.Col` items (§4) |
| GroupByAll | one item "All non-aggregated columns" (§5) |

### Member resolution (qualifier, P-14), in order
1. Qualifier has 1 part and equals a visible source's ExposedName (innermost block outward) → that source's columns. `inserted`/`deleted` in OUTPUT → Target columns.
2. 1 part equal to a CTE, `#temp` or `@tablevar` name → its columns.
3. 1 part equal to a schema (OrdinalIgnoreCase) → objects in that schema, filtered by Allowed. `sys` / `INFORMATION_SCHEMA` (OrdinalIgnoreCase) → `BuiltinCatalog.SystemObjects` whose Schema equals the qualifier, filtered by Allowed through their kind (TYPE V → Views; IF, TF, FT → TableFunctions; FN, FS → ScalarFunctions; P, X, PC → Procedures). Display = the name as stored (`objects`, `COLUMNS`), Detail = the schema as stored (`sys`, `INFORMATION_SCHEMA`), InsertText per §7. This rule wins over a same-named live-catalog schema. System objects are **not** offered unqualified in v1 (only after `sys.` / `INFORMATION_SCHEMA.`).
   - Columns of a source or qualifier that names `sys.x` / `INFORMATION_SCHEMA.x` (`FROM sys.objects o` then `o.|`, or `sys.objects.|`) come from `BuiltinCatalog.GetSystemColumns(id)`, Detail = its TYPE text (`char(2)`). Unknown system name → no columns, no error.
4. 1 part equal to a database name → that database's schemas: for the current database, `catalog.Schemas`; other databases → nothing (v1.x). **Phase 4:** rules 4–5 for other databases are replaced by `phase4.md` §2.
5. 2 parts `db.schema` where db is the current database (OrdinalIgnoreCase) or `""` (`db..`, meaning the default schema) → as rule 3. Other db → nothing.
6. 2 parts `schema.object` in a column position (`dbo.Orders.|`) → that object's columns.
7. Otherwise → no candidates (never an error).

## 3. Columns (P-04, P-09)
- Visible sources = the innermost block's sources (limited by `OnClauseLimit` inside ON), then each Parent block's sources.
- Columns per source: explicit `SourceRef.Columns`, else Cte/TempTable/TableVariable symbol columns, else for schema `sys`/`INFORMATION_SCHEMA` `BuiltinCatalog.GetSystemColumns` (§2 rule 3), else `catalog.GetColumns(resolved object)`. Hidden and GraphInternal columns are excluded.
- Bonus: innermost block +100, the first parent +40, further parents +0. **Deviation (CORE-007):** the bonus applies only when the innermost block has a parent; otherwise it is 0, so FK join conditions (950) are not outranked by plain columns (900+100).
- **Deviation (CORE-007):** user-defined scalar and aggregate functions from the catalog are offered in expression contexts and are always schema-qualified on insert (`dbo.fnFullName`).
- **Detail** of a column item = its TypeName (e.g. `nvarchar(50)`), or `""` when unknown.
- **Dedupe (P-09):** the same (source, column) once. The same column name (OrdinalIgnoreCase) from several sources → **one** item: Display = the name as in the first source, Detail = the ExposedNames joined with `", "` (comma + one space) **in visible-source order**: innermost block's sources in textual order, then each Parent block's sources in textual order (e.g. `o, c`; `l, p`; inner `l` before outer `o`). Sources without an ExposedName are left out of the list. Bonus = the max.
- **ORDER BY select-list aliases:** in ClauseKind OrderBy of a query block (not inside `OVER (…)`) and when Allowed has Columns, add each SelectItem of the innermost block at the caret whose `Name` is non-null and not `IsStar`, as Kind Column, Detail = `InferredType ?? ""`, Bonus +100. A name equal (OrdinalIgnoreCase) to a visible column already offered is not added again (`SELECT Status … ORDER BY |` → one `Status`). Not offered in WHERE/GROUP BY/HAVING/ON (T-SQL doesn't allow it there). For a UNION chain the innermost block at the caret is the last one (v1 simplification).
- In InsertColumns: the Target's columns minus UsedNames, excluding Computed, RowVersion and GeneratedAlways columns (Identity is still offered).
- In Set (left of `=`): the Target's columns first (+100).

## 4. JoinConditions (JoinOn context)
For the right-hand source R (`TargetObject`) and each earlier visible source L, with both resolved to catalog objects and neither Opaque (P-07):
- each FK between L and R (either direction) → item `L.x1 = R.y1 [AND L.x2 = R.y2]` (multi-column FKs joined with ` AND `, column pairs in FK order) using ExposedNames, Weight 950. **The earlier source L is always on the left**, whatever the FK direction: if L holds the FK, `x` = FK columns and `y` = referenced columns; if R holds it, `x` = referenced and `y` = FK columns. (`FROM Customers c JOIN Orders o ON |` → `c.CustomerId = o.CustomerId`; `FROM Orders o JOIN Customers c ON |` → `o.CustomerId = c.CustomerId`.)
- **Self-referencing FK** (L and R resolve to the same object, FK from that object to itself, e.g. `FK_Employees_Manager` hr.Employees(ManagerId) → hr.Employees(EmployeeId)): two items, both Detail = the FK name: `L.fk = R.ref` (`e.ManagerId = m.EmployeeId`) Weight 950, and `L.ref = R.fk` (`e.EmployeeId = m.ManagerId`) Weight 949.
- if no FK exists between L and R: same-name columns (OrdinalIgnoreCase) that are a PK on one side (`L.CustomerId = R.CustomerId`), Weight 930.
- Several earlier sources L each produce their items; ties fall back to the §6 order.
Display = InsertText = the condition text, single spaces around `=` and `AND`. Detail = the FK name or `same name`.

## 5. GroupByAll (P-10)
Shown only when `Allowed` has GroupByAll, Filter is empty, **and at least one select item qualifies** (otherwise the item is not produced, e.g. `SELECT * … GROUP BY |` or `SELECT COUNT(*) … GROUP BY |`). InsertText = the qualifying select-list expressions of the innermost block, in select-list order, joined with `", "` (comma + one space). Each expression is the verbatim text from `SelectItem.FirstToken` to `LastToken` (without `AS alias` / `alias =`), trimmed.
A select item is **skipped** (not grouped) when any of these holds, checking only tokens at its own paren depth and inside call parentheses, not inside a nested `(SELECT …)`:
- it contains a call to an aggregate (BuiltinCatalog `IsAggregate`, or a catalog AggregateFunction) that is not followed by `OVER (`;
- it contains `OVER (` at all — a windowed function (`COUNT(*) OVER ()`, `ROW_NUMBER() OVER (…)`) can't appear in GROUP BY (Msg 4108);
- it contains a subquery `(SELECT …)` (Msg 144);
- it is `*` / `x.*`, a literal (number, string, `NULL`), or a single variable `@v`.
Example: `SELECT CustomerId, COUNT(*) OVER (), SUM(TotalDue) FROM dbo.Orders GROUP BY |` → `CustomerId`.

## 6. Ranking
```
final = matchScore + contextWeight(kind, context) + bonus      // contextWeight < 1000, so match kind dominates (E7)
order: final descending → Display OrdinalIgnoreCase → Display Ordinal → Kind
non-ranked mode (options.Ranked == false): every non-None match, ordered Display OrdinalIgnoreCase → Ordinal → Kind (strictly alphabetical, §5.5)
```
Context weights:
| Context | Weights |
|---|---|
| ObjectRef | Ctes 900, TempTables 880, TableVariables 870, Tables 800, Views 700, TableFunctions 600, RowsetFunctions 550, Synonyms 500, Schemas 400, Databases 300 |
| ColumnRef / Member (columns) / InsertColumns | Columns 900, Aliases 880, Variables 700, ScalarFunctions 600, AggregateFunctions 600, WindowFunctions 550, Keywords 500, SystemVariables 400 |
| Member (objects) | as ObjectRef |
| JoinOn | JoinConditions 950/930 (§4), Columns 900, Aliases 880, others as ColumnRef |
| GroupBy | GroupByAll 999, Columns 900, Aliases 880, others as ColumnRef |
| ExecTarget | Procedures 900, Synonyms 700, Schemas 600, Databases 500, Variables 300 |
| ExecArgs | Parameters 900, Variables 700, Keywords 500 |
| DataType | DataTypes 900, TableTypes 800, Keywords 700 |
| Database | Databases 900 |
| Variable | Variables 900, SystemVariables 800 |
| Keyword | Keywords 900 |
(Snippets come in Phase 4: keywords above snippets, an exact snippet-name match on top.)

## 7. Result items
- Top-K with K = `options.MaxItems` (default 500) via `TopK<Candidate>`. Then materialize `CompletionItem`s.
- **InsertText:** names that aren't regular identifiers (regular: starts with a letter, `_`, `@` or `#`, then letters/digits/`_@#$`), or that are reserved keywords, get brackets: `[name]` with `]` doubled. When `FilterIsBracketed`, always bracket (ReplaceSpan includes the typed `[`). Keywords are inserted upper-case. Functions: name only (parentheses are a Phase 3/4 option). Variables keep `@`.
- `Score` = final score (exposed for the Playground and tests).

## 8. Performance targets (PERF-002, net48, 5k-line script, fixture catalog + 10k synthetic objects)
- `GetCompletions` p95 ≤ 5 ms (Phase 1 exit). Match + top-K over 10k object names ≤ 1 ms mean, 0 B allocated in the match loop.
- Phase 2 may add a sorted prefix index behind `ISchemaCatalog` if the linear scan misses budget with real snapshots.

## 9. Resolved NEEDS-SPEC (2026-12-20, lead-architect)
- **JoinConditions orientation (P-07):** earlier source on the left, Detail = FK name (§4). Self-referencing FKs give both orientations (950 / 949).
- **P-09 Detail order:** visible-source order, `", "` separator (§3).
- **GroupByAll (P-10):** windowed calls (`… OVER (…)`) and subqueries are now **skipped**, not grouped, because T-SQL rejects them in GROUP BY. This replaces the earlier "`COUNT(*) OVER ()` is not an aggregate, so it is included". Separator `", "`. No item when nothing qualifies (§5). See D-020.
- **`sys.` / `INFORMATION_SCHEMA.` members** come from BuiltinCatalog system objects/columns/parameters (§2 rule 3).
- **ORDER BY select-list aliases** are offered (§3).
- **Exec parameter Detail:** `int`, `date`, `int OUTPUT` (§2).
- **SinceMajor 0 (`?`) functions** are shown; no version filter in v1 (§2).
- **CORE-003 limits accepted:** CamelHump step budget 4,000, ≤ 128 word starts, skip for candidate > 128 / filter > 64 chars, optional TopK constructor tie-break (§1).
