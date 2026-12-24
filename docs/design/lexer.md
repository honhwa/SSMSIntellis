# Lexer (incremental) design

Card: CORE-002 (implementation), TEST-002 (tests). Rules: PLAN §5.5 "Lexer", P-01, P-02, P-13; engine rules E1–E5 in `core-contracts.md`.

## 1. Model
- Whitespace and newlines are **not** stored. Comments **are** stored (`LineComment`, `BlockComment`), so the analyzer can detect "caret in comment".
- Every token starts in the same state (no carried lexer modes). A token is a complete unit: a whole block comment, string or quoted identifier is one token. That keeps relexing restartable at any token start.
- `PrecededByNewline` is set when at least one `\n` (or `\r`) occurs between the previous token's end (or text start) and this token's start. The first token of the text has the flag set.
- Text access goes through a `TextWindow` (internal class): a pooled `char[]` buffer of 4096 chars filled via `ITextSource.CopyTo`. API: `char Peek(int delta = 0)` (returns `'\0'` past the end), `bool AtEnd`, `int Position`, `void Advance(int n)`. Tokens may be longer than the buffer (the window slides). Keyword lookup copies at most 32 chars into a `stackalloc` span.

## 2. Token rules (in priority order at a token start)
| Input | Kind | Flags / notes |
|---|---|---|
| `--` to end of line (excluding the newline) | LineComment | |
| `/*` … matching `*/`, **nested** (depth counting, P-02) | BlockComment | `Unterminated` if EOF before depth 0 |
| `N'…'` / `n'…'` with `''` escapes | UnicodeString | `NationalPrefix`; `Unterminated` at EOF |
| `'…'` with `''` escapes | String | `Unterminated` at EOF |
| `[…]` with `]]` escapes | QuotedIdentifier | `Unterminated` at EOF (newlines allowed inside) |
| `"…"` with `""` escapes | QuotedIdentifier | `DoubleQuoted` (QUOTED_IDENTIFIER assumed ON); `Unterminated` at EOF |
| `$(` name `)` | SqlCmdVariable | `Unterminated` if `)` is missing before newline/EOF (token ends at the line end) |
| `:` + letters at the **start of a line** (only whitespace before it on that line), e.g. `:setvar x 1`, `:r file`, `:connect s` | SqlCmdCommand | token spans to the end of the line |
| `GO` (case-insensitive) as the first token on its line, followed only by optional whitespace, an optional integer, optional whitespace, an optional `--` comment, then newline/EOF | BatchSeparator | the token covers `GO [n]` (not the trailing comment, which becomes a LineComment token) |
| `@@` + identifier chars | SystemVariable | |
| `@` + identifier chars (may be zero chars: lone `@`) | Variable | |
| `#`/`##` + identifier chars | Word | `TempTable` (`#`) or `GlobalTempTable` (`##`) |
| letter or `_` (incl. non-ASCII letters per `char.IsLetter`), then letters/digits/`_`/`@`/`#`/`$` | Word | keyword lookup sets `Keyword`; `Reserved` if `KeywordTable.IsReserved` |
| `0x` / `0X` + hex digits (may be empty) | Binary | |
| digits, optional `.digits`, optional exponent `e[+-]digits`; also `.5` | Number | `$12.50` money: `$` followed by digit → Number |
| `::` | DoubleColon | |
| `.` | Dot | (not followed by a digit; `.5` is a Number) |
| `,` `;` `(` `)` `*` `=` | Comma, Semicolon, OpenParen, CloseParen, Star, Equals | |
| `<>` `!=` `<=` `>=` `!<` `!>` `+=` `-=` `*=` `/=` `%=` `&=` `|=` `^=` `||` and single `+ - / % & | ^ ~ < > !` | Operator | longest match first |
| anything else (e.g. `\0`, `` ` ``, `?`) | Invalid | length 1 |

Identifier chars: `char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '#' || c == '$'`. A word that starts with `$` is not allowed (only `$(` and money).

## 3. Incremental relex (`Lexer.Relex`)
Inputs: the token buffer for the **old** text, the **new** text, and one `TextChange` (`Start`, `OldLength`, `NewLength`) in old-text coordinates. VS delivers multiple changes per event: the caller applies them one by one in ascending order, adjusting later starts.
1. `k` = index of the last token with `Start < change.Start`, and step back one more token (k−1) so an edit that merges or splits adjacent tokens is caught (`ab|c`, `a| b`). If none, k = 0. The restart position is `tokens[k].Start` (or 0).
2. Lex forward in the new text from the restart position. Old tokens with `Start >= change.Start + change.OldLength` are "tail" tokens; their new start is `Start + Delta`.
3. **Resync:** stop at the first newly produced token `t` with `t.Start >= change.Start + change.NewLength` that is **field-for-field equal** (Start, Length, Kind, Flags, Keyword) to a tail token shifted by Delta. All later tokens are then identical (lexing from a token boundary depends only on the following text plus the newline-before state, which is captured in `Flags`).
4. Splice: replace old tokens [k, resyncOldIndex) with the new tokens, shift `Start` of the remaining tail by Delta, and grow the pooled array if needed (copy to a larger rented array and return the old one). If no resync happens, lex to EOF and drop the remaining old tokens.
5. Return `RelexResult(FirstChangedIndex: k, RemovedCount, InsertedCount)`.

**Invariant (tested by TEST-002 and the TEST-005 fuzz):** after any sequence of `Relex` calls, the token buffer equals `LexAll(newText)` field for field.

Cost target (PERF-001, net48): one-char edit in the middle of a 5,000-line script ≤ 50 µs mean; the tail shift is a linear loop over ints (accepted). Zero allocations per relex once the array has grown.

## 4. Keywords
`Keyword` enum: `None = 0`, then the following words in **alphabetical order** (enum member name = upper-case word). The `Reserved` set is marked (R).

Reserved (R): ADD ALL ALTER AND ANY AS ASC AUTHORIZATION BACKUP BEGIN BETWEEN BREAK BROWSE BULK BY CASCADE CASE CHECK CHECKPOINT CLOSE CLUSTERED COALESCE COLLATE COLUMN COMMIT COMPUTE CONSTRAINT CONTAINS CONTAINSTABLE CONTINUE CONVERT CREATE CROSS CURRENT CURRENT_DATE CURRENT_TIME CURRENT_TIMESTAMP CURRENT_USER CURSOR DATABASE DBCC DEALLOCATE DECLARE DEFAULT DELETE DENY DESC DISK DISTINCT DISTRIBUTED DOUBLE DROP DUMP ELSE END ERRLVL ESCAPE EXCEPT EXEC EXECUTE EXISTS EXIT EXTERNAL FETCH FILE FILLFACTOR FOR FOREIGN FREETEXT FREETEXTTABLE FROM FULL FUNCTION GOTO GRANT GROUP HAVING HOLDLOCK IDENTITY IDENTITY_INSERT IDENTITYCOL IF IN INDEX INNER INSERT INTERSECT INTO IS JOIN KEY KILL LEFT LIKE LINENO LOAD MERGE NATIONAL NOCHECK NONCLUSTERED NOT NULL NULLIF OF OFF OFFSETS ON OPEN OPENDATASOURCE OPENQUERY OPENROWSET OPENXML OPTION OR ORDER OUTER OVER PERCENT PIVOT PLAN PRECISION PRIMARY PRINT PROC PROCEDURE PUBLIC RAISERROR READ READTEXT RECONFIGURE REFERENCES REPLICATION RESTORE RESTRICT RETURN REVERT REVOKE RIGHT ROLLBACK ROWCOUNT ROWGUIDCOL RULE SAVE SCHEMA SECURITYAUDIT SELECT SEMANTICKEYPHRASETABLE SEMANTICSIMILARITYDETAILSTABLE SEMANTICSIMILARITYTABLE SESSION_USER SET SETUSER SHUTDOWN SOME STATISTICS SYSTEM_USER TABLE TABLESAMPLE TEXTSIZE THEN TO TOP TRAN TRANSACTION TRIGGER TRUNCATE TRY_CONVERT TSEQUAL UNION UNIQUE UNPIVOT UPDATE UPDATETEXT USE USER VALUES VARYING VIEW WAITFOR WHEN WHERE WHILE WITH WITHIN WRITETEXT

Non-reserved (contextual, needed by the analyzer or offered as keywords): AFTER APPLY AT CALLER CAST CATCH FIRST FOLLOWING HASH INCLUDE INSTEAD LAST LOGIN LOOP MATCHED MAX NEXT NOWAIT OFFSET ONLY OPENJSON OUT OUTPUT OWNER PARTITION PRECEDING RANGE READONLY RECOMPILE REMOTE RETURNS ROLE ROW ROWS SCHEMABINDING SELF SEQUENCE SOURCE SYNONYM TARGET THROW TIES TRY TRY_CAST TYPE UNBOUNDED USING VALUE WINDOW XMLNAMESPACES

`WITHIN` is marked reserved (the docs list "WITHIN GROUP"). `GO` is not a keyword (see BatchSeparator).

`KeywordTable`: built once in a static constructor from the enum names: an open-addressing table (power-of-two size ≥ 4 × count) keyed by FNV-1a over the upper-case ASCII chars. `TryGet` upper-cases into a `stackalloc char[32]` span. Words longer than 32 chars or with non-ASCII chars → `false`. Zero allocations per lookup. `GetText` returns the cached upper-case string.

## 5. `TokenBuffer`
- Backed by `ArrayPool<Token>.Shared`, initial capacity 1024, doubling. `Dispose` returns the array.
- `FindIndexAtOrBefore(position)`: binary search on `Start`.
- Internal mutators used by `Lexer` only: `Clear()`, `Add(in Token)`, `Splice(int index, int removeCount, ReadOnlySpan<Token> insert, int shiftDelta)`.

## 6. Examples (TEST-002 must cover each)
| Text | Tokens (Kind[flags]) |
|---|---|
| `SELECT [a]]b] FROM t` | Word(SELECT,R) QuotedIdentifier Word(FROM,R) Word |
| `N'it''s'` | UnicodeString[NationalPrefix] |
| `'abc` | String[Unterminated] |
| `/* a /* b */ c */ x` | BlockComment Word |
| `/* a /* b */` | BlockComment[Unterminated] |
| `SELECT 1\nGO 5 -- x\nSELECT 2` | Word Number BatchSeparator[PrecededByNewline] LineComment Word[PrecededByNewline] Number |
| `SELECT go FROM t` | Word Word(no keyword; not first on its line) Word Word |
| `  GO` | BatchSeparator |
| `:setvar Db Test\nUSE $(Db)` | SqlCmdCommand Word(USE) SqlCmdVariable |
| `$(Db` | SqlCmdVariable[Unterminated] |
| `@x @@ROWCOUNT @ #t ##g` | Variable SystemVariable Variable(len 1) Word[TempTable] Word[GlobalTempTable] |
| `0x 0x1F 1.5e-3 .5 $10` | Binary Binary Number Number Number |
| `a::b a.b a<>b` | Word DoubleColon Word Word Dot Word Word Operator Word |
| `Straße größe` | Word Word (non-ASCII letters; not keywords) |
| `select` under `CultureInfo("tr-TR")` | Word(SELECT) (ordinal keyword lookup, P-13) |
