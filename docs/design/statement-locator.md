# StatementLocator and TokenCursor design

Card: CORE-004. Rules: PLAN §5.5 "StatementLocator", P-03; engine rules in `core-contracts.md`.

## 1. Types (namespace `SsmsIntelis.Core.Statements`, internal unless noted)
```csharp
public enum StatementKind : byte { Unknown, Select, Insert, Update, Delete, Merge, With /* CTE + DML */, Declare, Set, If, Else, While,
    Begin, End, BeginTry, EndTry, BeginCatch, EndCatch, BeginTran, Commit, Rollback, Save, Exec, Create, Alter, Drop, Truncate, Use,
    Print, Return, Throw, Raiserror, Break, Continue, Goto, Waitfor, Grant, Deny, Revoke, Open, Close, Fetch, Deallocate, Dbcc,
    Backup, Restore, Bulk, Kill, Checkpoint, Reconfigure, Shutdown, ModuleHeader /* CREATE/ALTER PROC|FUNCTION|TRIGGER … AS */ , Empty }
public readonly struct StatementInfo { public int FirstToken; public int LastToken; /* inclusive; FirstToken > LastToken means empty */
    public StatementKind Kind; public int BatchIndex; }
public sealed class StatementIndex {
    public StatementIndex(TokenBuffer tokens, ITextSource text);
    public StatementInfo Locate(int tokenIndex);            // statement containing the token, or the one that ends right before it
    public StatementInfo LocateForCaret(int caret);          // see §4
    public (int FirstToken, int LastToken) GetBatch(int tokenIndex);   // tokens between BatchSeparators
    public void ForEachStatement(int fromToken, int toToken, StatementVisitor visitor); // ref-struct-free delegate, used by ScriptSymbols
    public void Invalidate(RelexResult change);              // keep boundaries before FirstChangedIndex, drop the rest
}
internal struct TokenCursor { … }  // §5
```
`DocumentState` owns one `StatementIndex` and calls `Invalidate` after each relex. Boundaries are computed **lazily**, from the last valid boundary up to the requested token, plus one statement beyond it.

## 2. Batches
A batch is the token range between `BatchSeparator` tokens (or text start/end). Statements never cross a batch. `SqlCmdCommand` tokens are single-token statements of kind `Unknown`.

## 3. Statement boundary rules
Scan tokens in the batch while tracking `parenDepth` and `caseDepth` (CASE … END nesting at any paren depth) and the current statement's kind and progress flags. Comments are skipped for decisions but belong to the statement they are inside (leading comments belong to the next statement).
1. `;` ends the current statement (inclusive).
2. A **statement-start keyword** at `parenDepth == 0` starts a new statement (the previous one ends at the preceding token), **unless an exception below applies**. Start keywords: SELECT INSERT UPDATE DELETE MERGE WITH DECLARE SET IF ELSE WHILE BEGIN END EXEC EXECUTE CREATE ALTER DROP TRUNCATE USE PRINT RETURN THROW RAISERROR BREAK CONTINUE GOTO WAITFOR GRANT DENY REVOKE OPEN CLOSE FETCH DEALLOCATE DBCC BACKUP RESTORE BULK KILL CHECKPOINT RECONFIGURE SHUTDOWN COMMIT ROLLBACK SAVE.
3. Exceptions (the keyword **continues** the current statement):
   - `SELECT` preceded by `UNION`, `ALL` (after UNION), `EXCEPT`, `INTERSECT`, `(`, or `FOR` (cursor) — or when the current statement is Insert, With or Declare-cursor and no SELECT/VALUES/EXEC/DEFAULT VALUES body has been seen yet.
   - `EXEC`/`EXECUTE` when the current statement is Insert and the body hasn't started (`INSERT INTO t EXEC p`), or when preceded by `WITH` (`WITH EXECUTE AS` in module headers), or when preceded by an identifier / `)` inside an `EXECUTE AS` clause.
   - `SET` when the current statement is Update or Merge, or Alter (`ALTER DATABASE … SET`), or when preceded by `UPDATE` inside MERGE (`THEN UPDATE SET`).
   - `INSERT`/`UPDATE`/`DELETE` when the current statement is Merge (`WHEN … THEN INSERT|UPDATE|DELETE`), or when preceded by `FOR`/`AFTER`/`OF`/`,`/`INSTEAD` (trigger headers), or by `ON` + identifier list (GRANT … ON).
   - `SELECT`/`INSERT`/`UPDATE`/`DELETE`/`MERGE` when the current statement is With (CTE) and its DML body hasn't started: the first one is the body.
   - `END` when `caseDepth > 0` (closes CASE; decrement). `CASE` increments `caseDepth`.
   - `FETCH` preceded by `ROWS`/`ROW` + `ONLY`-pattern context (`OFFSET n ROWS FETCH NEXT`).
   - `WITH` is a statement start only as a **CTE head**: `WITH` Word [ `(` … `)` ] `AS` `(`, or `WITH XMLNAMESPACES (`. Otherwise (`WITH (NOLOCK)`, `WITH RECOMPILE`, `WITH CHECK OPTION`, `WITH SCHEMABINDING`, `WITH EXECUTE AS`) it continues.
   - `GRANT`/`DENY`/`REVOKE`/`ALTER`/`DROP`/`CREATE` preceded by `WITH` (`WITH GRANT OPTION`) continue.
   - `OPEN`/`CLOSE` preceded by `SET`-options context (`SET CURSOR_CLOSE_ON_COMMIT`) continue.
   - `SAVE` only when followed by `TRAN`/`TRANSACTION`.
4. `BEGIN` forms: `BEGIN TRY`, `BEGIN CATCH`, `BEGIN TRAN[SACTION]`, `BEGIN DISTRIBUTED TRAN` are single statements (kinds BeginTry, BeginCatch, BeginTran). A plain `BEGIN` is a one-token statement (kind Begin), and so are `END`, `END TRY`, `END CATCH`. Statements inside the block are separate.
5. `IF`/`WHILE` statements span their condition only. The controlled statement starts at its own start keyword (e.g. `IF @a = 1 SELECT 1` → If [IF @a = 1], Select [SELECT 1]). `ELSE` is a one-token statement.
6. **Module headers:** `CREATE|ALTER [OR ALTER] PROC|PROCEDURE|FUNCTION|TRIGGER … AS` → kind ModuleHeader, ending at the `AS` at parenDepth 0 that follows the parameter list / RETURNS clause / trigger events (not `AS` inside parameter defaults, `RETURNS @t TABLE (…)` or `EXECUTE AS`). The body statements follow as separate statements. `CREATE VIEW v [(cols)] [WITH …] AS` → ModuleHeader as well; the SELECT after it is its own statement. `CREATE FUNCTION … RETURNS TABLE AS RETURN (SELECT …)` → ModuleHeader, then Return.
7. Missing `;` is normal. Unknown tokens at depth 0 that are not start keywords stay in the current statement.
8. Unbalanced `)`: parenDepth never goes below 0 (ignore the extra `)`). Unclosed `(` at batch end: the statement ends at the batch end.

## 4. Caret location (`LocateForCaret`)
- `i = tokens.FindIndexAtOrBefore(caret)`. If the caret is strictly inside or at the end of token i, use token i. If the caret is after whitespace following token i, use i, but when token i is `;` the caret belongs to a **new empty statement** (kind Empty, FirstToken = i+1, LastToken = i).
- At a batch start (after `GO`) or in an empty document → Empty statement.
- If the caret follows a complete statement and the next typed word would start a new statement, the analyzer decides (StatementStart keyword context). The locator still returns the statement containing token i.

## 5. TokenCursor (shared parsing helper, used by CORE-005 and CORE-006)
A `ref`-free struct over `(TokenBuffer, ITextSource, int index, int limit)`, skipping comments automatically:
- `bool Next()`, `ref readonly Token Current`, `Peek(int k)`, `bool Is(Keyword)`, `bool Is(TokenKind)`, `bool IsWord(string)` (OrdinalIgnoreCase via `TokenText.EqualsIgnoreCase`).
- `bool SkipBalancedParens()`: when on `(`, moves past the matching `)` (or to the limit). Used to skip **any unknown construct** (P-03: never depend on a function's grammar).
- `bool TryReadMultiPartName(out MultiPartName name, out int lastTokenIndex)`: reads `part(.part)*` with Word/QuotedIdentifier parts, empty parts for `..`, up to 4 parts; stops before a trailing `.` followed by nothing.
- `bool TryReadAlias(out string alias)`: optional `AS`, then Word (not a reserved keyword and not a clause keyword such as WHERE/JOIN/ON/GROUP/ORDER/INNER/LEFT/RIGHT/FULL/CROSS/OUTER/APPLY/PIVOT/UNPIVOT/WITH/OPTION/UNION/EXCEPT/INTERSECT/FOR/SET/OUTPUT/WHEN/THEN/USING) or QuotedIdentifier or String (legacy `'alias'`).

## 6. Examples (CORE-004 unit tests; `⟂` marks statement starts)
| Script | Statements |
|---|---|
| `⟂SELECT 1 ⟂SELECT 2` | Select, Select |
| `⟂SELECT a FROM t UNION ALL SELECT b FROM u` | Select (one) |
| `⟂WITH c AS (SELECT 1 x) SELECT * FROM c ⟂UPDATE t SET a = 1` | With, Update |
| `⟂INSERT INTO t (a) SELECT a FROM u` | Insert (one) |
| `⟂INSERT INTO t EXEC dbo.p` | Insert (one) |
| `⟂UPDATE t SET a = 1 FROM t JOIN u ON … WHERE …` | Update (one) |
| `⟂MERGE t USING s ON … WHEN MATCHED THEN UPDATE SET a = 1 WHEN NOT MATCHED THEN INSERT (a) VALUES (1);` | Merge (one) |
| `⟂IF @x = 1 ⟂SELECT 1 ⟂ELSE ⟂SELECT 2` | If, Select, Else, Select |
| `⟂BEGIN TRY ⟂SELECT 1 ⟂END TRY ⟂BEGIN CATCH ⟂THROW; ⟂END CATCH` | BeginTry, Select, EndTry, BeginCatch, Throw, EndCatch |
| `⟂SELECT CASE WHEN a = 1 THEN 2 END FROM t ⟂SELECT 2` | Select, Select |
| `⟂CREATE PROC p @a int = 1 AS ⟂SET NOCOUNT ON ⟂SELECT @a` | ModuleHeader, Set, Select |
| `⟂CREATE PROC p WITH EXECUTE AS OWNER AS ⟂SELECT 1` | ModuleHeader, Select |
| `⟂SELECT * FROM t WITH (NOLOCK) ⟂SELECT 2` | Select, Select |
| `⟂SELECT a FROM t ORDER BY a OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY` | Select (one) |
| `⟂DECLARE c CURSOR FOR SELECT a FROM t ⟂OPEN c` | Declare, Open |
| `⟂SELECT 1\nGO\n⟂SELECT 2` | Select (batch 0), Select (batch 1) |
| `⟂SELECT (SELECT 1 FROM t` (unclosed paren to the end) | Select (to batch end) |
| `⟂SELECT 1;` + caret after `;` | Select, then Empty for the caret |
