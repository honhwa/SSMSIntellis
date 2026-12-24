# Phase 4 design: contracts, expanders, snippets, cross-database, triggers

Owner: lead-architect (2026-12-22). Cards: `docs/cards/PHASE4_INDEX.md`. Decisions: Proposed D-029 (end of `docs/cards/GATE-004-RESULT.md`).
All string comparisons are Ordinal / OrdinalIgnoreCase (P-13). Core and Host stay host-free; Core does no I/O (P-19).

## 1. Contracts (CORE-008)
```csharp
// Core/Catalog/ObjectKinds.cs
Trigger = 512                       // DML triggers (Schema = parent's schema) and database DDL triggers (Schema = "")
// Core/Catalog/CatalogObject.cs: new ctor overload (old ctor keeps ParentName = null)
public string? ParentName { get; }  // Trigger: "schema.table" of the parent, or "DATABASE" for DDL triggers; else null
// Core/Completion/Enums.cs (append, never renumber)
CandidateKinds: Triggers = 1 << 24, Snippets = 1 << 25, StarExpansion = 1 << 26
CompletionItemKind: ..., Trigger, Snippet, StarExpansion
// Core/Catalog/ICrossDatabaseCatalog.cs
public interface ICrossDatabaseCatalog {
    // Non-blocking, no I/O, thread-safe. True only when a snapshot for that database is ready.
    // May enqueue a background load as a side effect. Never throws.
    bool TryGetDatabase(string databaseName, out ISchemaCatalog catalog);
}
// Core/Completion/InsertPlan.cs
public readonly struct PlaceholderSpan { public int Start; public int Length; public string Name; } // ctor + read-only
public sealed class InsertPlan {
    public InsertPlan(string text, IReadOnlyList<PlaceholderSpan> placeholders, int caretOffset); // validates, throws ArgumentException
    public string Text { get; }                                  // replaces the item's ReplaceSpan; '\n' line breaks only
    public IReadOnlyList<PlaceholderSpan> Placeholders { get; }  // tab stops in order; offsets relative to Text; ascending, non-overlapping
    public int CaretOffset { get; }                              // final caret, 0..Text.Length
    public InsertPlan NormalizeNewlines(string newline);         // "\n" -> newline, offsets shifted; returns this when newline == "\n"
}
// Core/Completion/CompletionItem.cs: new ctor overload
public InsertPlan? Plan { get; }        // null = plain InsertText. When set, InsertText == Plan.Text
public bool CommitTabOnly { get; }      // only Tab commits; Enter/Space dismiss and pass through
// Core/Snippets/Snippet.cs, SnippetCatalog.cs (skeleton in CORE-008, logic in CORE-013)
public sealed class Snippet { public string Name; public string Description; public string Body; }   // ctor + read-only
public sealed class SnippetCatalog {
    public static SnippetCatalog Empty { get; }
    public IReadOnlyList<Snippet> Items { get; }                 // sorted by Name OrdinalIgnoreCase, unique names
    public bool TryGet(string name, out Snippet snippet);        // OrdinalIgnoreCase
    // CORE-013 adds: static SnippetCatalog Default { get; }, static SnippetCatalog Parse(string json, Action<string> errorSink),
    //               static SnippetCatalog Merge(params SnippetCatalog[] layersLowToHigh)
}
// Core/Completion/CompletionOptions.cs additions (defaults shown)
public AliasOptions Alias { get; set; } = new AliasOptions();      // Enabled = true, IncludeAs = false,
                                                                   // IgnorePrefixes = ["tbl", "vw"], Custom = empty map (key "schema.name" or "name")
public ColumnQualification QualifyColumns { get; set; } = ColumnQualification.WhenAmbiguous; // enum { Never, WhenAmbiguous, Always }
public bool AddFunctionParentheses { get; set; } = true;
public bool ExpandStar { get; set; } = true;
public bool ExpandInsert { get; set; } = true;
public bool InsertIncludeIdentity { get; set; } = false;
public bool ExpandExec { get; set; } = true;
public JoinRules JoinConditions { get; set; } = JoinRules.All;    // [Flags] { None = 0, ForeignKeys = 1, SameNamePk = 2, NamePattern = 4, All = 7 }
public bool CrossDatabase { get; set; } = true;
public SnippetCatalog Snippets { get; set; } = SnippetCatalog.Empty;
public Func<string, string>? SnippetVariable { get; set; }        // "DATE","TIME","USER","MACHINE","DBNAME" -> value; null -> ""
```
CORE-008 also adds the **Triggers candidate source** (objects of kind Trigger, Display = name, Detail = ParentName ?? "", InsertText per matcher-ranker §7, schema-qualified when Schema is not "" and not the default schema) and an empty hook `CandidateProvider.Snippets.cs` that CORE-013 fills. No context produces Triggers/Snippets/StarExpansion yet.

## 2. Cross-database names (CORE-009, HOST-003; D-028, P-14)
**Resolution helper** `CatalogResolver.TryResolve(MultiPartName name, ISchemaCatalog current, out ISchemaCatalog owner, out CatalogObject obj)`:
1 part → current (default schema, then dbo); 2 parts → current `schema.obj`; 3 parts → db part equals `current.DatabaseName` → current, else `TryGetDatabase(db)`; `db..obj` → that db's default schema; 4 parts → false (linked servers v1.x). Every `GetColumns/GetParameters/GetForeignKeys` call uses **owner**, never current (object ids collide across databases). Used by sources (ScopeBuilder), Member rules, InsertColumns/ExecArgs targets, `*`, JOIN ON, GROUP BY.
**Member rules** (replace matcher-ranker §2 rules 4–5; rules 1–3 still win, so a source alias or schema named like a database keeps priority):
- 1 part = a name in `current.Databases`, not current → `TryGetDatabase` → its Schemas (Detail = database name). Not ready → no candidates.
- 2 parts `db.schema` (or `db.` + empty = `db..`) → that db's objects in the schema, filtered by Allowed, InsertText = name only.
- 3 parts `db.schema.obj` in a column position → its columns.
- `CompletionOptions.CrossDatabase == false` or the catalog does not implement `ICrossDatabaseCatalog` → Phase 1 behaviour (nothing).
Unqualified ObjectRef never lists other databases' objects. FK join conditions need L and R in the same owner; same-name/name-pattern rules work across owners.
**Owner case (must pass as a Core test):** current DB has `Approved.Item(Id, SubsidyPaymentItemId, OTS_33, ID, Active)`; database `AgricultureSubsidy` has `Subsidy.[Common.PaymentGroup.PaymentCalculation](Id, Fld54)`.
`SELECT PC.| FROM AgricultureSubsidy.Subsidy.[Common.PaymentGroup.PaymentCalculation] PC INNER JOIN Approved.Item AI ON AI.SubsidyPaymentItemId = PC.Id` → `Fld54`, `Id`; `AI.|` → the Item columns; `FROM AgricultureSubsidy.|` → `Subsidy`; `FROM AgricultureSubsidy.Subsidy.|` → `Common.PaymentGroup.PaymentCalculation` with InsertText `[Common.PaymentGroup.PaymentCalculation]`.
**Host (HOST-003):** `CrossDatabaseCatalog : ISchemaCatalog, ICrossDatabaseCatalog` wraps the frame's current catalog. `TryGetDatabase(name)`: name must be in `Databases` (OrdinalIgnoreCase), not current, allowed by the connection filter, not in the failed set → key `(server, name, principal)`; ready snapshot → true; else request one background load (`Activate` with the frame's factory + `ChangeDatabase(name)` inside the factory, off the caller thread), mark pending, return false. At most `MaxReferencedDatabases` (default 8) referenced keys per (server, principal); the 9th evicts the least recently used one (never a frame's current DB). Load failed / no access → failed set until the next Refresh, one log line `cross-db unavailable db=<name> status=<status>`. Ready → event `ReferencedDatabaseReady(frameId, db)`; `CompletionController.ShouldRestartAfterLoad(text, caret, db)` re-analyzes and returns true when the caret context's qualifier or a source in the statement names that db; the Vsix then starts a session. Refresh (Ctrl+Shift+Alt+D) also force-refreshes that frame's referenced keys and clears the failed set. Disk cache is reused per (server|db).

## 3. Triggers and statement coverage (META-005, CORE-010)
Loader optional result set `triggers` (P-16: failure ignored):
`SELECT t.object_id, ISNULL(SCHEMA_NAME(o.schema_id), N''), t.name, CASE WHEN t.parent_class = 0 THEN N'DATABASE' ELSE SCHEMA_NAME(o.schema_id) + N'.' + o.name END FROM sys.triggers t LEFT JOIN sys.objects o ON o.object_id = t.parent_id WHERE t.is_ms_shipped = 0 AND t.parent_class IN (0, 1)`
→ CatalogObject kind Trigger. The change stamp includes `TR` objects. Disk-cache format version + 1.
Analyzer: `ENABLE|DISABLE TRIGGER |` → Triggers + keyword ALL; after `name, |` → Triggers; `... ON |` → Tables, Views + keywords DATABASE, ALL (for `ALL SERVER`); `ALTER|DROP TRIGGER |` → Triggers; `schema.|` in those positions → that schema's triggers. `CREATE TRIGGER |` stays None (R0c).
`ALTER INDEX |` → keyword ALL (index names v1.x); `ALTER INDEX x ON |` / `ALL ON |` → Tables, Views; after the table → REBUILD REORGANIZE DISABLE SET RESUME PAUSE ABORT; `REBUILD |`/`REORGANIZE |` → PARTITION WITH; `REBUILD [PARTITION = n] WITH (|` and after `,` → ONLINE MAXDOP SORT_IN_TEMPDB FILLFACTOR PAD_INDEX DATA_COMPRESSION RESUMABLE MAX_DURATION STATISTICS_NORECOMPUTE WAIT_AT_LOW_PRIORITY; `REORGANIZE WITH (|` → LOB_COMPACTION COMPRESS_ALL_ROW_GROUPS.
Stretch (same card, separate tests, may be cut): `BACKUP |` → DATABASE LOG; `RESTORE |` → DATABASE LOG FILELISTONLY HEADERONLY VERIFYONLY LABELONLY; `BACKUP|RESTORE DATABASE|LOG |` → Databases; `TO |` / `FROM |` → DISK URL; `WITH |` (and after `,`) → BACKUP: COMPRESSION COPY_ONLY INIT NOINIT FORMAT NOFORMAT STATS CHECKSUM DIFFERENTIAL NAME DESCRIPTION; RESTORE: MOVE REPLACE RECOVERY NORECOVERY STANDBY STATS FILE CHECKSUM; `DBCC |` → CHECKDB CHECKTABLE CHECKALLOC CHECKCATALOG CHECKCONSTRAINTS CHECKIDENT SHRINKDATABASE SHRINKFILE FREEPROCCACHE DROPCLEANBUFFERS SQLPERF INPUTBUFFER OPENTRAN SHOW_STATISTICS TRACEON TRACEOFF TRACESTATUS UPDATEUSAGE USEROPTIONS FREESYSTEMCACHE.
New words added to the keyword table are **non-reserved**: they never cause bracketing of identifiers (matcher-ranker §7) and stay valid aliases/names.

## 4. Expanders (CORE-011, CORE-012)
Common: expansions are produced only for top-K items at materialization (never for every candidate). **Next-token test** = the first significant token after the caret (skipping whitespace/comments) is absent, `;`, `GO`, or a statement-start keyword (statement-locator rule 2 list). Multi-line text: every line after the first gets the leading whitespace of the caret's line prepended; one indent level = `\t`. Placeholder default by type (TypeName before `(`, OrdinalIgnoreCase): bit tinyint smallint int bigint decimal numeric money smallmoney float real → `0`; nchar nvarchar ntext sysname xml → `N''`; char varchar text date time datetime datetime2 smalldatetime datetimeoffset → `''`; uniqueidentifier → `NEWID()`; binary varbinary image → `0x`; anything else → `NULL`.
- **E1 Alias** (Alias.Enabled): item kinds Table, View, Synonym, Cte, TempTable, TableVariable; Clause From, Join, Using, MergeTarget; next-token test passes or the next token is a clause keyword (WHERE JOIN INNER LEFT RIGHT FULL CROSS OUTER ON GROUP ORDER HAVING UNION EXCEPT INTERSECT OPTION) or `,` or `)`. InsertText += `" " + alias` (or `" AS " + alias`). Algorithm: Custom map (`schema.name`, then `name`) wins; else strip `#`/`@`, strip the first matching IgnorePrefix (OrdinalIgnoreCase) when something remains, then trim leading `_`/`-`; split words on `_ - . space` and case breaks (lower→Upper; Upper→Upper+lower as in `XMLData` → XML, Data); alias = first char of each word, `char.ToLowerInvariant`; no letter at all → `t`. If the alias equals (OrdinalIgnoreCase) a reserved keyword or any ExposedName in the statement, append 1, 2, … until unique. Examples: `TBL_Contact` (no prefixes) → `tc`; with prefix `tbl` → `c`; `MixedCase` → `mc`; `SalesOrderHeader` → `soh`; `Orders` when `o` exists → `o1`; `[Common.PaymentGroup.PaymentCalculation]` → `cpgpc`; `#Orders` → `o`; `Is` → `i`; `[On]`→ `o`; `Order` → `o`; an object whose alias would be `as` → `as1`.
- **E2 Column qualification** (QualifyColumns): unqualified column items in Select, Where, On, GroupBy, Having, OrderBy (not ORDER BY select-alias items, not InsertColumns, not the SET left side). WhenAmbiguous: only collapsed items (name in > 1 visible source) → `<first ExposedName in Detail order>.col`. Always: every column item from a source with an ExposedName. Never: unchanged.
- **E3 Function parentheses** (AddFunctionParentheses): kinds ScalarFunction, AggregateFunction, WindowFunction, RowsetFunction, TableFunction; skip when `BuiltinFunction.NoParentheses` or the next char after ReplaceSpan is `(`. Plan Text = `name()`, CaretOffset = Text.Length − 1, no placeholders.
- **E4 `*`** (ExpandStar): context when the caret is right after a `*` token that is a select item (previous significant token SELECT, DISTINCT, ALL, a select-list `,`, the `)` of `TOP (n)` [PERCENT] [WITH TIES], or `x.` before the `*`). Kind ColumnRef, Allowed = StarExpansion only, ReplaceSpan = the `*` or `x.*`. One item, only when every involved source resolves to ≥ 1 column: Display `* (N columns)`, Detail = ExposedNames joined `", "`, Kind StarExpansion, **CommitTabOnly = true**. Text: sources in textual order, columns by Ordinal, excluding Hidden/GraphInternal; `*` with one visible source → bare names; with several → `Exposed.col`; `x.*` → `x.col`; joined `", "`; bracketing per matcher-ranker §7. Derived/CTE/temp sources use their columns (P-07). `COUNT(*)` never qualifies (P-08).
- **E5 INSERT** (ExpandInsert): Clause InsertTarget; item resolves to columns (table, view, synonym, temp table, table variable, cross-db). Columns by Ordinal minus Computed, RowVersion, GeneratedAlways, Hidden, GraphInternal, and Identity unless InsertIncludeIdentity. Next token absent/`;`/GO/statement start (not SELECT/WITH/EXEC/EXECUTE) → `t (c1, c2) VALUES (v1, v2)`; next token SELECT/WITH/EXEC/EXECUTE → `t (c1, c2)`; next token `(`, VALUES, DEFAULT → plain. ≤ 4 columns: one line; > 4: `t\n(\n\tc1,\n\tc2\n)\nVALUES\n(\n\tv1,\n\tv2\n)`. Placeholders = the values (name = column), CaretOffset = Text.Length.
- **E6 EXEC** (ExpandExec): Clause Exec (also `EXEC @rc = |`, never `EXECUTE AS`, P-12); item Procedure (catalog, cross-db owner, or `sys.*` via GetSystemParameters); next-token test passes. Params by Ordinal: HasDefault → value `DEFAULT`; IsOutput → value `@name` followed by ` OUTPUT` (outside the placeholder); else type default. `name @p1 = v1, @p2 = v2`; > 4 params: `name\n\t@p1 = v1,\n\t@p2 = v2`. No params → plain. Placeholders = values.
- **E7 JOIN rules** (JoinConditions flags): ForeignKeys = matcher-ranker §4 FK items; SameNamePk = §4 same-name rule; NamePattern (new, only when no FK item exists for L/R): L column named `<R.Name>Id` or `<R.Name>_Id` equal to R's single-column PK → `L.col = R.pk`, and symmetrically R column `<L.Name>Id` → `L.pk = R.col`; Weight 920, Detail `name pattern`.
- GROUP BY all non-aggregated (matcher-ranker §5) is done; Phase 4 only adds tests (TEST-006).

## 5. Snippets (CAT-004, CORE-013, HOST-004)
File: UTF-8 JSON **array** of `{ "name", "description", "body" }` (unknown fields ignored; standard JSON escapes). Parsed by a small hand-written reader in Core (no serializer dependency, §0.1). Name: 1–32 chars `[A-Za-z0-9_]`; invalid entries are skipped with one sink message each. Layers, low → high: embedded `Core/Snippets/DefaultSnippets.json` → team folder → user folder (`%LOCALAPPDATA%\SsmsIntelis\Snippets`); a higher layer replaces a name.
Body placeholders: `$CURSOR$` final caret (first occurrence; default end of text); `$SELECTEDTEXT$` → "" in v1.0 (surround-with is v1.x); `$DATE$` `$TIME$` `$USER$` `$MACHINE$` `$DBNAME$` → `SnippetVariable(name)` (Host: `yyyy-MM-dd`, `HH:mm:ss` invariant, `Environment.UserName`, `Environment.MachineName`, the frame's current DB); custom `$name$` or `$name:default$` (name `[A-Za-z_][A-Za-z0-9_]*`) → a tab stop with the default text; a later same-name custom placeholder gets the default text but is not a stop (no mirroring in v1.0); `$$` → `$`; any other `$` is literal. SSMS `<param,type,value>` text is literal (P-27). Body `\n`/`\r\n` → `\n`; indentation per §4.
Candidates: only when Allowed has Keywords and Filter is non-empty, never in None contexts (P-01). Kind Snippet, Display = name, Detail = description. Weight = the context's Keywords weight − 1 (keywords above snippets). An exact name match (OrdinalIgnoreCase, Filter == name) gets +1500 so it goes to the top (§1.4). Plan built at materialization; ReplaceSpan = the typed name.
**Owner rule:** default snippet `ssf` = `SELECT * FROM $CURSOR$`; `ssf` + Tab → `SELECT * FROM ` with the caret at the end, then the table list opens (HOST-004 `DecideAfterCommit`).

## 6. Host and Vsix behaviour (HOST-004, SSMS-003, SSMS-004)
- TriggerPolicy: typed `*` → Start when Analyze's Allowed has StarExpansion (else Dismiss as today). `DecideAfterCommit(context)` → Start for ObjectRef, ColumnRef, Member, ExecTarget, DataType, Database (never Keyword-only); called after a commit of an item with a Plan when no placeholder session started.
- CommitPolicy: `CommitTabOnly` → only Tab commits; Enter/Space → DismissAndPassThrough.
- PlaceholderSession (host-free state machine over stop indexes): Start → select stop 0 (no stops → caret at CaretOffset, no session). Tab → next (wraps), Shift+Tab → previous (wraps), Enter → next, on the last stop → caret to the final position and end. Esc → end (caret stays). Caret leaves every stop and the final point → end. Our list open → keys go to the list first.
- Vsix: apply `Plan.NormalizeNewlines(<buffer line break>)` with one `ITextEdit` inside one undo transaction (one Ctrl+Z removes the whole expansion); tracking spans per stop (EdgeInclusive) and a tracking point for the final caret; Tab/Shift+Tab/Enter/Esc are taken **only** while a placeholder session is active and our list is closed (extends D-012). Glyphs for Trigger, Snippet, StarExpansion checked by the existing package-load GlyphMap check.
