# ContextAnalyzer design

Card: CORE-005. Rules: PLAN §5.5 "ContextAnalyzer", P-01, P-03, P-05, P-08, P-12, P-14; D-019.4 (forward scan). Types: `core-contracts.md` (CompletionContext, ContextKind, CandidateKinds, ClauseKind). Helpers: `TokenCursor` (`statement-locator.md` §5).

## 1. Algorithm
```
Analyze(document, caret):
  1. caretTok = classify caret (§2)  → None if inside string/comment/number/etc.
  2. word, Filter, ReplaceSpan, FilterIsBracketed (§3)
  3. Qualifier (§4)
  4. stmt = StatementIndex.LocateForCaret(caret)
  5. forward-scan stmt tokens from stmt.FirstToken up to (not including) the word / caret, maintaining a frame stack (§5)
  6. apply rules R0…R13 (§6) in order, first match wins
  7. fill Allowed (§7) and AllowedKeywords (§8)
```
The scan is linear in the statement length. No allocations except the frame stack (pooled or a small array grown on demand) and the result object.

## 2. Caret classification (R0 None)
Let `t` be the token with `t.Start < caret <= t.End` (caret inside or at the end), if any.
- `t` is String/UnicodeString/QuotedIdentifier? For strings: caret strictly inside (`caret < t.End`), or `t` is `Unterminated` → **None** (P-01). Caret exactly at `t.End` of a terminated String/UnicodeString (`SELECT 'a'|`, `N'x'|`) → also **None**, same as a Number (nothing useful can be glued to a literal). With whitespace after it (`SELECT 'a' |`) normal rules apply (R13, "after a complete SELECT-list item"). A terminated QuotedIdentifier with the caret at its end (`[Orders]|`) is a word (§3), not None.
- `t` is LineComment and `caret <= t.End` → None. BlockComment: caret inside, or `Unterminated` → None (P-02).
- `t` is SqlCmdVariable (caret inside or at the end of an unterminated one) → None (P-01). SqlCmdCommand line → None.
- `t` is Number/Binary and caret at or inside it → None (`SELECT 1|`).
- `t` is QuotedIdentifier `Unterminated` (e.g. `[Ord|`) → **not** None: it's a bracketed word (§3).

## 3. Current word
- If `t` is Word/QuotedIdentifier/Variable/SystemVariable and the caret is inside or at its end: word = t. `Filter` = text from the word start to the caret. For QuotedIdentifier the leading `[` or `"` is excluded from Filter and `FilterIsBracketed = true`; `]]` inside is unescaped. For a Variable the Filter keeps the `@`.
- `ReplaceSpan` = the whole word token (start to end; for an unterminated bracket, to the caret).
- No word (caret after whitespace, `.`, `(`, `,`, an operator…): Filter = "", ReplaceSpan = empty span at the caret.
- A keyword-looking word being typed is still the current word (`SELECT * FR|` → Filter "FR"): rules use the tokens **before** the word.

## 4. Qualifier
If the significant token immediately before the word (or before the caret when there's no word) is `Dot`, read the multi-part name backwards: `a.b.|` → [a, b]; `db..|` → [db, ""]; `[My]]Db].dbo.|` → ["My]Db", "dbo"]; at most 3 qualifier parts. `Qualifier = null` otherwise. `x.y|` (word "y" after a dot) → Qualifier [x], Filter "y".

## 5. Frames and clauses (forward scan)
Frame = `{ FrameKind kind; ClauseKind clause; int openTokenIndex; byte state }`. The root frame (Statement) starts with `clause = StatementStart`.

Clause transitions inside a query frame (Statement or Subquery):
| Token(s) | New clause |
|---|---|
| SELECT | Select (also starts a new query block after UNION/EXCEPT/INTERSECT) |
| INTO (in Select) | Into |
| FROM | From |
| [INNER/LEFT/RIGHT/FULL [OUTER]/CROSS] JOIN | Join (expects a source) |
| CROSS APPLY / OUTER APPLY | Join (APPLY variant) |
| ON (after a Join source) | On |
| WHERE | Where |
| GROUP BY | GroupBy |
| HAVING | Having |
| ORDER BY | OrderBy |
| WINDOW | Window |
| OPTION | Option |
| FOR (XML/JSON/BROWSE, in Select) | For |
| UNION / EXCEPT / INTERSECT [ALL] | StatementStart-like (next SELECT) |
| UPDATE | UpdateTarget |
| SET (in Update/Merge action) | Set |
| OUTPUT | Output |
| INSERT [INTO] | InsertTarget |
| VALUES | Values |
| DELETE [FROM] | DeleteTarget |
| MERGE [INTO] | MergeTarget |
| USING | Using |
| WHEN | MergeWhen |
| THEN (in Merge) | MergeAction |
| DECLARE | Declare |
| EXEC / EXECUTE | Exec |
| USE | Use |
| SET (statement) | SetStatement |
| IF / WHILE | Condition |
| RETURN | Return |
| PRINT / THROW / RAISERROR | Print |
| CREATE / ALTER / DROP / TRUNCATE | Ddl (with a sub-state for the object kind word that follows) |

On `(` push a frame chosen by what precedes it:
| Before `(` | Frame | Clause inside |
|---|---|---|
| a Word that isn't a keyword, or a function-like keyword (CAST CONVERT TRY_CAST TRY_CONVERT COALESCE NULLIF IIF LEFT RIGHT …) | FunctionArgs | inherits the parent clause; CAST/TRY_CAST: after `AS` → DataType position; CONVERT/TRY_CONVERT: first argument → DataType position |
| `(` immediately followed by SELECT or WITH | Subquery | StatementStart → Select… (new query block) |
| a FROM/JOIN/APPLY source position | DerivedTable: Subquery if SELECT follows, ValuesTable if VALUES follows | |
| INSERT [INTO] target name | InsertColumnList | InsertColumns |
| VALUES or `,` within VALUES | ValuesList | Values |
| OVER | Over | Over (PARTITION BY / ORDER BY → column positions) |
| CREATE TABLE name, `TABLE` after `DECLARE @t`, `RETURNS @t TABLE` | TableDefinition | column definitions |
| a CTE name, or `AS` in a CTE head | CteColumns / Subquery | |
| a procedure name after EXEC (rare) or `EXEC` itself (`EXEC (@sql)`) | Expression | Expression |
| IN, EXISTS, or any other | Expression (Subquery if SELECT follows) | inherits |
`)` pops the frame (never pops the root).

Track inside the current frame: the **last significant token**, the one before it (prev2), whether the current FROM/JOIN source has been read (`sourceRead`), and for EXEC: whether the target name has been read and which parameter names were used.

## 6. Rules (first match wins; `prev` = last significant token before the word)
| # | Situation | Kind | Notes |
|---|---|---|---|
| R0 | §2 says inside a string/comment/number/sqlcmd var | None | P-01 |
| R0b | ValuesList frame and the word isn't a Variable | None | P-08 |
| R0c | Name-definition positions: after `AS` that defines an alias (`FROM t AS |`, `SELECT a AS |`, CTE name position `WITH |`, `WITH c AS` is not), `DECLARE |` (before a variable name), `DECLARE @x` when caret is on `@x` itself, `CREATE TABLE|VIEW|PROC|FUNCTION|TRIGGER|SYNONYM|TYPE|SEQUENCE |`, `SELECT … INTO |` new table name, table-definition column-name position | None | the user is naming something |
| R1 | word is a Variable/SystemVariable, or prev is a lone `@` | Variable | in an ExecArgs parameter-name position → ExecArgs instead (R7). `@@x` → SystemVariables only |
| R2 | Qualifier != null | Member | Allowed from the clause (§7). Resolution happens in CandidateProvider |
| R3 | prev = EXEC/EXECUTE (not followed by AS; `EXECUTE AS` → Keyword with {USER, LOGIN, CALLER, OWNER, SELF}); `EXEC @rc = |`; `INSERT … EXEC |` | ExecTarget | P-12 |
| R4 | Exec clause, target read, caret at an argument start (after the target + whitespace, or after `,`) | ExecArgs | TargetObject = proc name; UsedNames = `@name =` already present. After `@p =` (value position) → ExecArgs with Allowed = Variables + Keywords {DEFAULT, NULL}; after a value + whitespace → Keywords {OUTPUT, OUT} |
| R5 | InsertColumnList frame | InsertColumns | TargetObject = insert target; UsedNames = columns already listed |
| R6 | DataType positions: `DECLARE @x |`, `,` + `@y |` in DECLARE, CAST/TRY_CAST after AS, CONVERT/TRY_CONVERT first argument, TableDefinition after a column name, `RETURNS |`, procedure/function parameter `@p |` in a ModuleHeader, `AS |` in `CREATE TYPE x FROM |` | DataType | DECLARE also allows Keywords {TABLE, CURSOR} and TableTypes (`DECLARE @t dbo.OrderIdList` is valid); RETURNS also {TABLE}; parameters also TableTypes |
| R7 | prev = USE; `ALTER|DROP DATABASE |`; `CREATE DATABASE` → R0c | Database | |
| R8 | ObjectRef positions: prev = FROM / JOIN-kind / `,` in a From clause at the frame level / APPLY / UPDATE / INSERT [INTO] / DELETE [FROM] / MERGE [INTO] / USING / TRUNCATE TABLE / `OUTPUT … INTO` / DROP TABLE\|VIEW\|PROC[EDURE]\|FUNCTION\|SYNONYM\|SEQUENCE\|TYPE [IF EXISTS] / ALTER TABLE\|VIEW\|PROC\|FUNCTION / `REFERENCES` in a table definition | ObjectRef | Allowed per position (§7) |
| R9 | On clause and (prev = ON, or prev = AND inside the On clause at the On frame level) | JoinOn | TargetObject = the source joined by this ON |
| R10 | GroupBy clause and (prev = BY, or prev = `,` at the GroupBy frame level) | GroupBy | GroupByAll only when prev = BY |
| R11 | expression positions in clauses Select, Where, Having, OrderBy, On (not R9), Set (both sides), Output, MergeWhen (after WHEN [NOT] MATCHED [BY …] AND), Window, Over, and FunctionArgs/Expression frames inside them; also `TOP (` | ColumnRef | an expression position means prev is one of: clause keyword, `,` `(` operator `=` AND OR NOT CASE WHEN THEN ELSE BETWEEN IN LIKE IS DISTINCT FROM(in IS DISTINCT FROM) `+` etc. After a complete operand (identifier/`)`/literal + whitespace) → R13 Keyword instead |
| R12 | Condition / Return / Print / SetStatement (`SET @x = |`) expression positions | ColumnRef | Allowed without Columns (no FROM scope); `SET |` → Keywords (session options) + Variables; `SET NOCOUNT |` → Keywords {ON, OFF} |
| R13 | anything else | Keyword | AllowedKeywords per clause state (§8) |

## 7. Allowed candidate kinds
| Kind / position | Allowed |
|---|---|
| ObjectRef in FROM / JOIN / USING / MERGE target / UPDATE / DELETE / INSERT target | Tables, Views, Synonyms, TempTables, TableVariables, Ctes, Schemas, Databases; FROM/JOIN/USING add TableFunctions, RowsetFunctions; UPDATE/DELETE/INSERT targets exclude functions |
| ObjectRef after APPLY | TableFunctions, RowsetFunctions, Schemas |
| ObjectRef after DROP/ALTER x | only the matching kind (TABLE → Tables, TempTables; VIEW → Views; PROC → Procedures; FUNCTION → ScalarFunctions, TableFunctions; SYNONYM → Synonyms; SEQUENCE/TYPE → none in v1, Schemas only) + Schemas |
| ObjectRef after TRUNCATE TABLE | Tables, TempTables, Schemas |
| ColumnRef in Select / OrderBy | Columns, Aliases, Variables, SystemVariables, ScalarFunctions, AggregateFunctions, WindowFunctions, Keywords (OrderBy: CandidateProvider also adds select-list aliases under Columns, `matcher-ranker.md` §3) |
| ColumnRef inside `TOP (` (Clause stays Select) | Variables, SystemVariables, ScalarFunctions, Keywords; no Columns/Aliases/Aggregate/Window (T-SQL forbids column references there) |
| ColumnRef in Where / On | Columns, Aliases, Variables, SystemVariables, ScalarFunctions, Keywords (no aggregates, no windows) |
| ColumnRef in Having | as Where + AggregateFunctions |
| ColumnRef in Set / Output / MergeWhen | as Where |
| ColumnRef in Over (PARTITION BY / ORDER BY) | Columns, Aliases, Variables, ScalarFunctions, Keywords |
| R12 expressions | Variables, SystemVariables, ScalarFunctions, Keywords |
| GroupBy | GroupByAll (only right after BY), Columns, Aliases, Variables, ScalarFunctions, Keywords; never Aggregate/Window (P-08) |
| JoinOn | JoinConditions, Columns, Aliases, Variables, ScalarFunctions, Keywords |
| Member | from the clause: in an ObjectRef position → the ObjectRef set without Schemas/Databases; in a column position → Columns + ScalarFunctions + TableFunctions (for `schema.`); in ExecTarget → Procedures; CandidateProvider decides what the qualifier names (alias → columns, schema → objects, db → schemas) |
| ExecTarget | Procedures, Synonyms, Schemas, Databases, Variables |
| ExecArgs (name position) | Parameters, Variables, Keywords {DEFAULT, NULL} |
| InsertColumns | Columns |
| Variable | Variables (+ SystemVariables when the word starts with `@@` or is a lone `@`) |
| DataType | DataTypes (+ TableTypes for parameters and DECLARE; + Keywords as in R6) |
| Database | Databases |
| Keyword | Keywords |

## 8. Keyword sets (minimum; tests check these with Contains)
| State | AllowedKeywords |
|---|---|
| StatementStart (empty statement, or after a complete statement) | SELECT INSERT UPDATE DELETE MERGE WITH DECLARE SET IF WHILE BEGIN EXEC EXECUTE CREATE ALTER DROP TRUNCATE USE PRINT RETURN THROW RAISERROR COMMIT ROLLBACK SAVE GRANT DENY REVOKE OPEN CLOSE FETCH DEALLOCATE WAITFOR GOTO BREAK CONTINUE |
| after `SELECT ` with no item yet | DISTINCT TOP ALL CASE NULL CAST CONVERT (+ the ColumnRef set) |
| after a complete SELECT-list item (`SELECT a |`, `SELECT 'x' |`) | FROM AS INTO WHERE GROUP ORDER UNION EXCEPT INTERSECT |
| after a source in FROM/JOIN (`FROM t |`, `FROM t a |`) | WHERE JOIN INNER LEFT RIGHT FULL CROSS OUTER APPLY ON (only in Join) GROUP ORDER HAVING UNION EXCEPT INTERSECT AS WITH PIVOT UNPIVOT OPTION FOR |
| after a complete WHERE operand | AND OR NOT IS IN LIKE BETWEEN EXISTS GROUP ORDER HAVING UNION |
| after a complete ON operand | the WHERE-operand set + WHERE JOIN INNER LEFT RIGHT FULL CROSS OUTER APPLY |
| after a complete HAVING operand | AND OR NOT IS IN LIKE BETWEEN EXISTS ORDER UNION; **never** GROUP or HAVING (they can't follow HAVING) |
| after `GROUP` / `ORDER` / `PARTITION` | BY |
| after `INNER`/`LEFT`/`RIGHT`/`FULL` | JOIN OUTER |
| after `CROSS`/`OUTER` (in FROM) | APPLY JOIN |
| after an ORDER BY item | ASC DESC OFFSET |
| after `UPDATE t ` | SET |
| after `INSERT ` | INTO |
| after `DELETE ` | FROM TOP |
| after `MERGE t ` / `USING s ` | USING ON AS |
| after `WHEN ` in MERGE | MATCHED NOT |
| after `BEGIN ` | TRY CATCH TRAN TRANSACTION DISTRIBUTED |
| after `CREATE ` / `ALTER ` / `DROP ` | TABLE VIEW PROCEDURE PROC FUNCTION TRIGGER INDEX SCHEMA SYNONYM TYPE SEQUENCE DATABASE (CREATE/ALTER also OR for `OR ALTER`) |
| after `SET ` (statement) | NOCOUNT XACT_ABORT ANSI_NULLS QUOTED_IDENTIFIER TRANSACTION ROWCOUNT STATISTICS LANGUAGE DATEFIRST DATEFORMAT LOCK_TIMEOUT IDENTITY_INSERT (+ Variables) |

## 9. Examples (TEST-004 expands each row into several tests; fixture in `test-kit.md`)
| Text (`|` = caret) | Kind | Allowed must include | Must not include |
|---|---|---|---|
| `|` | Keyword | Keywords (SELECT) | Columns |
| `SELECT * FROM |` | ObjectRef | Tables, Views, Schemas | Columns, Keywords |
| `SELECT * FROM dbo.|` | Member | Tables, Views | Schemas |
| `SELECT * FROM Ord|` | ObjectRef | Filter "Ord", ReplaceSpan "Ord" | |
| `SELECT * FROM [Ord|` | ObjectRef | Filter "Ord", FilterIsBracketed | |
| `SELECT * FROM dbo.Orders o JOIN |` | ObjectRef | Tables | |
| `SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON |` | JoinOn | JoinConditions, Columns | AggregateFunctions |
| `SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON o.CustomerId = c.CustomerId AND |` | JoinOn | Columns | |
| `SELECT o.| FROM dbo.Orders o` | Member | Columns | |
| `SELECT | FROM dbo.Orders` | ColumnRef | Columns, AggregateFunctions, WindowFunctions | Tables |
| `SELECT * FROM dbo.Orders WHERE |` | ColumnRef | Columns | AggregateFunctions, WindowFunctions |
| `SELECT * FROM dbo.Orders GROUP BY |` | GroupBy | GroupByAll, Columns | AggregateFunctions, WindowFunctions |
| `SELECT * FROM dbo.Orders GROUP BY Status, |` | GroupBy | Columns | GroupByAll |
| `SELECT Status FROM dbo.Orders GROUP BY Status HAVING |` | ColumnRef | AggregateFunctions | WindowFunctions |
| `SELECT * FROM dbo.Orders ORDER BY |` | ColumnRef | Columns | |
| `SELECT * FROM dbo.Orders |` | Keyword | WHERE, JOIN, ORDER | |
| `SELECT * FROM dbo.Orders o |` | Keyword | WHERE, JOIN | |
| `SELECT * FROM dbo.Orders AS |` | None | | |
| `UPDATE |` | ObjectRef | Tables | TableFunctions |
| `UPDATE o SET o.| FROM dbo.Orders o` | Member | Columns | |
| `UPDATE dbo.Orders SET |` | ColumnRef | Columns | |
| `DELETE FROM |` | ObjectRef | Tables | |
| `INSERT INTO |` | ObjectRef | Tables | |
| `INSERT INTO dbo.Orders (|` | InsertColumns | Columns (TargetObject dbo.Orders) | |
| `INSERT INTO dbo.Orders (CustomerId, |` | InsertColumns | UsedNames [CustomerId] | |
| `INSERT INTO dbo.Orders (CustomerId) VALUES (|` | None | | |
| `INSERT INTO dbo.Orders (CustomerId) VALUES (@|` | Variable | Variables | |
| `EXEC |` | ExecTarget | Procedures | Tables |
| `EXECUTE AS |` | Keyword | USER, LOGIN, CALLER | Procedures |
| `EXEC @rc = |` | ExecTarget | Procedures | |
| `EXEC dbo.uspGetOrders |` | ExecArgs | Parameters (TargetObject dbo.uspGetOrders) | |
| `EXEC dbo.uspGetOrders @CustomerId = 'x', |` | ExecArgs | UsedNames [@CustomerId] | |
| `EXEC dbo.uspGetOrders @CustomerId = |` | ExecArgs | Variables | Parameters |
| `DECLARE @x |` | DataType | DataTypes, Keywords (TABLE) | |
| `SELECT CAST(1 AS |` | DataType | DataTypes | |
| `SELECT CONVERT(|` | DataType | DataTypes | |
| `CREATE TABLE #t (Id |` | DataType | DataTypes | |
| `CREATE TABLE #t (|` | None | | |
| `USE |` | Database | Databases | |
| `SELECT @|` | Variable | Variables, SystemVariables | |
| `SELECT @@R|` | Variable | SystemVariables | Variables |
| `SELECT 'abc|'` | None | | |
| `SELECT 1|` | None | | |
| `-- SELECT |` | None | | |
| `/* /* | */ */` | None | | |
| `USE $(Db|)` | None | | |
| `SELECT * FROM (SELECT | FROM dbo.Orders) d` | ColumnRef | Columns | |
| `SELECT * FROM dbo.Orders o WHERE EXISTS (SELECT 1 FROM dbo.OrderLines l WHERE l.OrderId = |)` | ColumnRef | Columns | |
| `SELECT ROW_NUMBER() OVER (PARTITION BY |` | ColumnRef (Clause Over) | Columns | WindowFunctions |
| `SELECT dbo.|` | Member | ScalarFunctions | |
| `IF |` | ColumnRef (Clause Condition) | Variables, Keywords (EXISTS) | Columns |
| `SET NOCOUNT |` | Keyword | ON, OFF | |
| `WITH c AS (SELECT 1 AS x) SELECT | FROM c` | ColumnRef | Columns | |
| `SELECT * FROM dbo.Orders CROSS APPLY |` | ObjectRef | TableFunctions, RowsetFunctions | Tables |
| `MERGE dbo.Orders AS t USING |` | ObjectRef | Tables | |
| `DROP PROCEDURE |` | ObjectRef | Procedures | Tables |
| `TRUNCATE TABLE |` | ObjectRef | Tables | Views |
| `SELECT * FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.| ` | Member | Columns | |
| `SELECT a FROM t WHERE a = 1 |` | Keyword | AND, OR, ORDER | |
| `SELECT * FROM Sales.|` | Member | Tables | |
| `SELECT * FROM IntelisTest.dbo.|` | Member | Tables | |
| `SELECT * FROM IntelisTest..|` | Member | Tables (Qualifier [IntelisTest, ""]) | |
| `SELECT * FROM [dbo].[Ord|` | Member | Filter "Ord", FilterIsBracketed, Qualifier [dbo] | |
| `SELECT 'a'|` | None | | |
| `SELECT TOP (|) * FROM dbo.Orders` | ColumnRef | Variables, ScalarFunctions | Columns, AggregateFunctions |
| `DECLARE @x |` | DataType | DataTypes, TableTypes, Keywords | |
| `SELECT Status FROM dbo.Orders GROUP BY Status HAVING COUNT(*) > 1 |` | Keyword | AND, ORDER | (keywords GROUP, HAVING) |

## 10. Resolved NEEDS-SPEC (2026-12-20, lead-architect)
- **`SELECT 'a'|`** (caret glued to a terminated string): None, like `SELECT 1|` (§2).
- **`DECLARE @x |`** offers user table types (TableTypes) besides DataTypes and {TABLE, CURSOR} (R6, §7).
- **Operand keyword sets** are per clause: WHERE / ON / HAVING rows in §8. ON adds the join/WHERE continuations; HAVING excludes GROUP and HAVING.
- **`ON` keyword** is offered only after a source that follows a JOIN keyword (`FROM a JOIN b |`), never after a plain `FROM t |` or `FROM t a |` (confirms §8 "ON (only in Join)").
- **`TOP (`**: ColumnRef with the reduced Allowed set in §7 (no columns). Scalar functions are allowed, so GETDATE is offered; tests may but need not assert it.
- **ORDER BY select-list aliases**: offered (T-SQL allows `ORDER BY alias`). Allowed stays Columns/Aliases (no contract change); the provider rule is in `matcher-ranker.md` §3.
