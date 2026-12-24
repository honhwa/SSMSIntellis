# SSMS Intelis — Implementation Plan (v2, research-backed)

A fast, context-aware T-SQL IntelliSense/autocomplete VSIX for **SSMS 22.3 and later only**.

> **Minimum supported version: SSMS 22.3 (VS shell 18.3). This is a fixed project requirement.**
> No code, manifest range, reference assembly, test or workaround targets anything older. The whole product uses 22.3 as its floor: builds reference 22.3.x assemblies, the manifest uses `[22.3,)`, and the package refuses to run below 22.3. Mentions of 22.0–22.2 below are historical context only.
No AI, fully local and deterministic, with speed as the first priority.

> v2 replaces the first draft. It adds four sources:
> (1) a full sweep of the public Redgate SQL Prompt documentation,
> (2) SQL Prompt release notes 9.0 → 11.5, mined for bugs we should avoid,
> (3) source code of open-source SSMS VSIX extensions,
> (4) facts verified on a local **SSMS 22.9.0 (build 22.9.12105.275)** install.

---

## 0. Research summary: what changed from v1

| Finding | Source | Impact on plan |
|---|---|---|
| SSMS 22.9 runs on the **VS 18.9 shell** (VS 2026). `Microsoft.VisualStudio.Language.Intellisense.dll` = 18.9, `SSMS.isolation.ini`: `ProductArch=x64`, `SKU=SSMS` | Local install | Build against the VS 18 shell. Manifest `CoreEditor` prerequisite `[18.0,)` |
| Community SSMS 22 extensions use `InstallationTarget Id="Microsoft.VisualStudio.Ssms"` (their ranges start at `[22.0,)`) + `ProductArchitecture amd64` | AxialSqlTools, Sql4Cds.SSMS.22, ssms-object-explorer-menu, SqlLizard (`Id="ssms"`) | Id settled. **Our range is `[22.3,)`** |
| SSMS 22.x is x64, **but on Windows Arm64 devices the hosting CLR is Arm64**, so x64-only assemblies fail to load there (Microsoft Q&A answer) | MS Q&A, Sql4Cds manifest (amd64 + arm64 targets) | Build **AnyCPU**, declare both `amd64` and `arm64` targets (§5.1) |
| SSMS ships `VSIXInstaller.exe` in `Common7\IDE`. `VSIXInstaller.exe /quiet <file>` and `/quiet /u:<id>` work. Per-user extensions go under `%LOCALAPPDATA%\Microsoft\SSMS\22.0_<instanceId>\Extensions` (the folder is literally named `22.0_…` for every 22.x build) | ssms-extension-manager source, local install | Install/uninstall settled |
| SQL Prompt 11 on SSMS 22 is a **pkgdef-only** registration in `Extensions\SQLPrompt` (package auto-loads in the background on `ShellInitialized`, CodeBase points to Program Files) | Local install | Confirms the in-process AsyncPackage + pkgdef route for commercial-grade tools |
| The SQL editor is a **legacy language service** (`Languages\Language Services\SQL` = `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}` in `RadLangSvc.pkgdef`). Native IntelliSense runs inside it | Local pkgdef | Built-in completion is **not** MEF async completion. We must intercept commands ahead of it (see §5.3) |
| SSMS 22.9 loads **ScriptDom** asm 18.0.0.0 (redirect only from `16.1.0.0`), **Microsoft.Data.SqlClient** asm 6.0.0.0 (redirect `3.0.0.0-6.0.0.0`), **MessagePack** asm 2.5.0.0, **SMO ConnectionInfo/RegSvrEnum asm 18.100.0.0** (no redirect from 17.100) | Local install (`SSMS.Admin.pkgdef`, `SSMS.exe.config`) | Assembly identities **changed during 22.x** (see §0.1). Minimize compile-time references to versioned SQL assemblies |
| Connection info: `ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo.UIConnectionInfo` (SqlWorkbench.Interfaces) still works in SSMS 22 | AxialSqlTools `ScriptFactoryAccess.cs`, Sql4Cds, SSMSPlus | Connection bridge is mostly settled. Entra/MFA auth still needs a spike |
| **No open-source SSMS 22 VSIX has a real context-aware completion popup.** Closest: AxialSqlTools (snippets + `SELECT *` expansion via `IOleCommandTarget` filter + ScriptDom + per-call metadata queries). Sql4Cds has a word-based autocomplete engine, but for XrmToolBox/ADS, not SSMS | Source review (§3) | We are building the first of its kind. Reuse proven hooks, not engines |
| SQL Prompt 11.3.18: *"unable to disable the built-in SSMS IntelliSense in SSMS 22.6 and later"*. 11.4.2: *"SQL Error highlighting was disabled when IntelliSense was turned off"* (22.6+) | Release notes | **Never tell users to turn native IntelliSense off.** Suppress only its completion popup and keep error squiggles |
| SSMS 22 ships GitHub Copilot inline completions (ghost text, Tab to accept) | SSMS 22 release coverage | Tab ownership conflict. Needs explicit coexistence rules |

### 0.1 Validity check: minimum version SSMS 22.3

Sources: [SSMS 22 release notes](https://learn.microsoft.com/en-us/ssms/release-notes-22), [known issues](https://learn.microsoft.com/en-us/ssms/known-issues), SQL Prompt 11.3/11.4 notes, community reports, and a local 22.9.0 install. **Only 22.9 was inspected hands-on.** Anything marked "verify" must be checked on a real 22.3.x install in Phase 0.

**SSMS 22 version timeline (only what affects us)**

| SSMS | VS shell | Changes that matter for this extension |
|---|---|---|
| *22.0.0 – 22.2.1: not supported, history only* | | |
| 22.0.0 (Nov 2025) | 18.0 | GA. Arm64 initial support. New themes (Blue removed). SMO 17.100.73 |
| 22.2.1 (Jan 2026) | 18.2 | **Copilot code completions + Next Edit Suggestions** in the query editor (preview). SMO 17.100.91 |
| **22.3.0 (Feb 10 2026)** | **18.3** | **Our baseline.** SqlClient 6.1.3. **Broke existing extensions**: SQL Prompt crashed SSMS until 11.3.6 ("incompatibility … with SSMS 22.3"). Community cause: SSMS "internally upgraded the assemblies … newer sqlclient version". Also fixed a false "1 Error" editor notification |
| 22.3.2 / 22.3.3 | 18.3.2 / 18.3.3 | Servicing |
| 22.4.1 (Mar 2026) | 18.4.1 | Copilot GA. Group-by-schema in OE. DB dropdown fix. **SQL Prompt failed to load on startup** until 11.3.8 |
| 22.5.0 (Apr 2026) | 18.5 | **Customizable shortcut for accepting inline suggestions.** SqlParser stack-overflow fix. SQL Prompt compat fix 11.3.10 |
| 22.5.2 (Apr 28 2026) | 18.5.2 | **Copilot code completions disabled by default** (existing user choices kept) |
| **22.6.0 (May 2026)** | 18.6 | **T-SQL IntelliSense settings moved to Unified Settings.** SQL Prompt could no longer disable native IntelliSense (11.3.18), and turning IntelliSense off removed error highlighting (11.4.2) |
| 22.7.0 / 22.7.1 (Jun 2026) | 18.7 | Built-in **SQL Formatter (preview)**. SqlClient 6.1.5. **22.7.1: fixed excessive memory/hangs on large scripts** in the query editor |
| 22.9.0 (Aug 2026) | 18.9 | Fixed a stack-overflow crash on hover over nested queries. SMO/ConnectionInfo at **18.100** (local) |
| 22.10.0 (Sep 8 2026) | 18.10 | Latest at time of writing |

**Plan items re-checked against 22.3**

| Plan item | Valid from 22.3? | Correction |
|---|---|---|
| VS 18 shell, `CoreEditor [18.0,)` prerequisite | ✅ 22.3 = VS 18.3 | None |
| `InstallationTarget Id="Microsoft.VisualStudio.Ssms"` | ✅ used by extensions targeting `[22.0,)` | Set `Version="[22.3,)"` to enforce the baseline. **Verify** that the range compares against `InstallationVersion` (22.3.x). Also add a runtime version check in the package |
| `ProductArchitecture amd64` only | ⚠️ Partly | Arm64 devices run an Arm64 CLR (MS Q&A). Build **AnyCPU** and add an `arm64` target |
| `VSIXInstaller.exe /quiet`, per-user `%LOCALAPPDATA%\Microsoft\SSMS\22.0_<id>\Extensions` | ✅ VS 18 shell feature, used by the extension manager for "SSMS 22+" | **Verify** on 22.3 |
| Legacy SQL language service `{c4d96929-…}`, `IOleCommandTarget` filter, `IVsTextView` | ✅ Unchanged editor architecture across 22.x (AxialSqlTools runs on `[22.0,)`) | None |
| `ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo.UIConnectionInfo` | ✅ API exists across 22.x | ⚠️ `UIConnectionInfo` lives in **RegSvrEnum**, whose identity changed **17.100 → 18.100** with no binding redirect. Sql4Cds' SSMS 22 build still references 17.100 (built on 22.1). **Compile only against `SqlWorkbench.Interfaces` (asm 22.200.0.0, stable 22.1 → 22.9)** and read `UIConnectionInfo` members **by reflection** |
| "Reference SSMS's Microsoft.Data.SqlClient" | ⚠️ | 22.3 moved SqlClient to 6.1.x (asm 6.0.0.0). A future 7.x changes the identity again. Keep SqlClient usage in `SsmsIntelis.Metadata` only. Add an `AssemblyResolve` fallback that binds to whatever SqlClient SSMS has loaded. A load failure degrades to script-local suggestions |
| "Reference SSMS's ScriptDom" | ❌ Fragile | Redirect exists only for `16.1.0.0`, and the 22.3 version is unknown. **v1 does not reference ScriptDom at all** (the hot path never needed it). If needed later, bundle a private copy loaded via `ProvideCodeBase` |
| Disk cache with SSMS's MessagePack 2.5 | ⚠️ Unnecessary dependency | **Replace with a small custom binary format** (`BinaryWriter` + version header). Faster to load, zero binding risk |
| `Microsoft.SqlServer.Management.SqlParser` | n/a | Not used (reference only) |
| Suppress native completion via IntelliSense/auto-list **settings** | ❌ Behavior differs | 22.3–22.5: classic Tools › Options storage. 22.6+: Unified Settings (and disabling IntelliSense kills error highlighting). **Use command-level interception only, never settings.** If a settings fallback is needed, implement both paths behind a version switch |
| Copilot / Tab coexistence | ⚠️ Stronger on 22.3–22.5.1 | Completions **and NES** exist from 22.2.1 and were on by default until 22.5.2. A custom accept shortcut exists only from 22.5.0. On 22.3–22.4 the Tab conflict can't be solved by rebinding Copilot, so our commit-key option (Tab / Enter / both) must work there |
| Theming via VS resource keys | ✅ 22.0 new themes | Test Light / Dark / "Cool Breeze" / high contrast. The Blue theme no longer exists |
| Built-in SQL Formatter | n/a (22.7+) | Confirms formatting stays out of scope. Check it doesn't grab our chords (Ctrl+Shift+Alt+D/P, D-027) |
| Performance budgets | ⚠️ Baseline differs | 22.3–22.7.0 has a native large-script memory problem (fixed 22.7.1). Measure our overhead **relative to a no-extension baseline on the same SSMS build**, on 22.3.3 and on latest |
| SQL Prompt pitfalls P-01…P-27 | ✅ Engine-independent | P-23/P-24 are now tied to concrete versions: 22.3, 22.4, 22.5, 22.6 |

**Consequence:** each of 22.3, 22.4, 22.5 and 22.6 broke a commercial extension. Continuous compatibility testing on every minor from 22.3 (the minimum) up to the latest is a core requirement.

---

## 1. Feature inventory from SQL Prompt (public docs), and what we build

Legend: **MVP** = v1.0, **v1.x** = after release, **✗** = out of scope (not completion, or AI).

### 1.1 Suggestion box
| SQL Prompt behavior (docs) | Ours |
|---|---|
| As-you-type suggestions. Option "Automatically show suggestions after N ms"/off; Ctrl+Space shows manually | **MVP** (configurable delay, default 0–50 ms) |
| **Context-dependent ordering**: after `USE` databases first; after `SELECT * FROM` tables → views → schemas → databases; in a `CREATE TABLE` column definition data types first | **MVP** |
| Categories: tables/views, columns (type, table, key icon), functions (built-in + UDF), procedures, snippets, "other" (keywords, data types, users, roles, triggers, schemas, certificates…) | **MVP** for tables/views/columns/functions/procs/snippets/keywords/types/schemas/databases. **v1.x** for security principals and other catalog items |
| Category filter: Ctrl+Up/Down switches the "All suggestions" filter | **v1.x** |
| Matching: prefix (`ad`→Address), CamelCase (`bea`→BusinessEntityAddress), mid-string (`en`→BusinessEntity) | **MVP** |
| **Ranked suggestions** (default since 10.0): relevance + type matching + usage history. Recently used items promoted (9.5) | **MVP** relevance, **v1.x** usage history |
| Insert with Tab / Enter / user-defined insertion keys (Space optional) | **MVP** |
| Refresh suggestions **Ctrl+Shift+Alt+D**, toggle on/off **Ctrl+Shift+Alt+E** (also under Tools > SSMS Intelis) | **MVP** (D-027: own chords; SQL Prompt keeps Ctrl+Shift+D/P, VS owns Ctrl+Alt+D/P, Ctrl+Shift+Alt+P and Ctrl+Shift+Alt+O; runtime `chord-free` lists alternatives) |
| Hold Ctrl → popup turns semi-transparent | **v1.x** (cheap and loved) |
| Suggestions > Connections: limit which servers/databases/schemas load | **MVP** (server/db include/exclude). **v1.x** schema filter |
| Auto-refresh suggestions when a schema change is detected (11.3.5 promoted from experimental) | **MVP**, but see pitfall P-17 |

### 1.2 Inserted code
| SQL Prompt behavior | Ours |
|---|---|
| `*` + Tab → all columns (formatted, qualified when >1 table) | **MVP** |
| **Column picker** (Ctrl+Left): multi-select with Space, Ctrl+A, PK/FK icons, table order vs alphabetical, inserts in selection order. Valid only where multiple columns are legal (SELECT, ORDER BY, INSERT column list since 10.3), **not** WHERE | **v1.x** (after the core list is solid) |
| **Aliases**: auto-assign on insert. Algorithm: first letters with `_`, `-` and CamelCase as word breaks (`TBL_Contact`→`tc`, `MixedCase`→`mc`). Uniqueness for self-joins. "Include AS". **Custom aliases** per object. **Prefixes to ignore** (case-insensitive, e.g. `TBL`) | **MVP** (all of it, it's small) |
| **JOIN condition suggestions** after `ON`: FK-based, with configurable criteria (Suggestions > Join conditions). Both sides qualified | **MVP** FK + same-name-column rules |
| Full syntax for `EXEC` (param names, types, **default values** since 10.14), `INSERT` (column list + typed placeholders, **excludes GENERATED ALWAYS** since 10.3, numeric placeholders 10.6), `ALTER` | **MVP** EXEC + INSERT. **✗** ALTER scripting |
| **GROUP BY → "All non-aggregated columns"** | **MVP** (high value, users hit bugs there: P-10) |
| Qualification options: object → schema (prefer **default schema** when several match, 10.6; prefer synonyms, 10.0.7), column → alias/table. Always qualify for cross-db/linked server | **MVP** |
| Square-bracket identifiers option. Add parentheses after functions/data types. Auto-close quotes/brackets/comments | **MVP** brackets-when-needed + function parentheses. **v1.x** auto-close |
| CamelCase caret navigation (Ctrl+Left/Right within words) | **✗** |

### 1.3 Information
| SQL Prompt behavior | Ours |
|---|---|
| Object definition box beside the list: Summary tab (columns/types/nullability, params, return type) + Script tab. Temp tables/CTEs/table variables show Summary only | **v1.x** Summary only (lazy). **✗** Script tab |
| Hover tooltips: fully qualified name, `MS_Description`, function params. Built-in functions show parameter help | **v1.x** |
| Column dependencies tooltip | **✗** |

### 1.4 Snippets
| SQL Prompt behavior | Ours |
|---|---|
| Invoke by typing the snippet name (initials of description, e.g. `ssf`, `citf`) + Tab/insertion key, or from the list | **MVP** |
| Placeholders: `$CURSOR$`, `$SELECTEDTEXT$`, `$DATE$`, `$TIME$`, `$USER$`, `$MACHINE$`, `$DBNAME$`, custom `$name$` with defaults. Tab/Shift+Tab cycles placeholders, Enter advances (9.0.5) | **MVP** |
| Surround-with snippets (only snippets containing `$SELECTEDTEXT$`) | **v1.x** |
| Keywords rank above snippets. An **exact** snippet-name match goes to the top (10.0.3/10.0.8) | **MVP** ranking rule |
| Snippet folders (10.6). Sharing via Redgate Platform (10.10) | **v1.x** folders = plain JSON files in a user-chosen folder, so team sharing works via git or a share |

### 1.5 Explicitly out of scope
AI completion, Prompt AI, formatting engine, code analysis, tab history/coloring, smart rename, command palette, SQL history, MCP.

---

## 2. Lessons from SQL Prompt release notes → design rules and test cases

Every row becomes an automated caret-marker test (`|` = caret) or a design constraint.

### 2.1 Parsing and context
| # | Pitfall (release) | Rule / test |
|---|---|---|
| P-01 | No suggestions when typing inside string literals (10.0.5). Filtering broke on string literals and **sqlcmd variables** (10.0.7) | Lexer marks strings, comments, `$(var)`, and returns `CompletionContext.None`. Tests for `N'..|'`, `'it''s |'`, `-- |`, `/* /* | */ */`, `$(Db|)` |
| P-02 | **Nested comments** blocked parameter suggestions (10.16.9) | Nested `/* */` depth counting in the lexer |
| P-03 | Suggestions stopped after `CHAR()` (10.4.1), after `THROW` (10.1.3), with `IS DISTINCT FROM` (10.16.11), `TRIM` (10.16.7, 11.3.14), `STRING_SPLIT` (10.16.4), string concatenation | The context analyzer must **never** depend on recognizing a function's grammar. Unknown constructs are skipped by balanced parentheses. Corpus test: truncate every script at every token, must return ≠ error |
| P-04 | Columns from **both inner and outer** table instances in subqueries (10.0.5). Alias suggestions in nested scopes (9.5) | Scope chain: current subquery → enclosing queries (correlated refs) |
| P-05 | Column aliases in `UPDATE`/`DELETE … FROM` (10.10.0). `UPDATE` without schema name missed columns (11.1.7) | `UPDATE a SET a.| FROM dbo.T a` resolves `a`. `UPDATE T SET |` resolves `dbo.T` via default schema |
| P-06 | Suggestions broke with **CROSS APPLY VALUES** column names (10.13), XML functions in CROSS APPLY (10.16.7) | Derived tables `(VALUES …) v(c1,c2)` and `APPLY` produce scope columns |
| P-07 | Wrong JOIN suggestions with **PIVOT** (9.5). Wildcard expansion from nested SELECT with CASE (9.5) | PIVOT/UNPIVOT output treated as opaque (no FK join suggestions). `*` expansion over derived tables uses the derived select list |
| P-08 | Windowing functions suggested in **GROUP BY** (10.13). Column names suggested in **INSERT VALUES** lists (10.3.5) | Clause-level filters: no window functions in GROUP BY, no columns inside `VALUES (…)` |
| P-09 | Duplicate column suggestions (11.1.7) | De-duplicate by (source, column) and collapse identical names from ambiguous sources to one item with a qualifier hint |
| P-10 | "All non-aggregated columns" missed columns (support thread). JSON_OBJECTAGG/JSON_ARRAYAGG misclassified (11.4.2) | Aggregate detection by a **built-in function catalog** (aggregate flag), not name heuristics. Expressions with `OVER()` are not aggregates. Tests per aggregate |
| P-11 | Temp table columns captured at `CREATE TABLE`/`SELECT INTO` but not re-evaluated after `ALTER TABLE` (docs). Data type missing for temp table from `SELECT … CASE` (10.13) and `CAST` (10.13) | Script symbol table is rebuilt per snapshot (cheap because incremental), including `ALTER TABLE #t ADD`. Type inference: CAST/CONVERT → target type, CASE → first non-NULL branch, otherwise `sql_variant`/unknown |
| P-12 | Suggestions broke for procedures with **`WITH EXECUTE AS`** (11.0.6), **string parameters** (10.16.12), EXEC not inserting selection (10.15.0), errors on EXEC params (10.16.8) | EXEC context tests: `EXEC dbo.p @a = 'x', |`, `EXEC @rc = dbo.p |`, `EXECUTE AS …` must not be treated as a proc call |
| P-13 | Crashes: German **ß** in suggestions (10.6.17), reserved words + table variables (10.6.16), object definition for aliases/temp tables (10.7), Turkish locale (10.5) | **Ordinal/invariant comparisons only** (`StringComparison.OrdinalIgnoreCase`, never culture `ToUpper`). Turkish-I and ß tests. Every UI entry point wrapped in try/catch → log |
| P-14 | Improved behaviour "when objects are already qualified" (10.1.6). Linked server suggestions (9.4.16, 10.13). Cross-db `INSERT INTO` (10.11) | Multi-part name resolver: `server.db.schema.obj`, `db..obj`, bracketed parts with `]]` escapes |
| P-15 | New syntax keeps arriving (SQL 2022/2025 functions, JSON_*, GENERATE_SERIES, DATE_BUCKET, IS DISTINCT, WINDOW clause, IDENTITYPROPERTY…) | Built-in function/keyword catalog is **data** (embedded JSON generated from docs/`sys.all_objects`), not code. Unknown function names still complete from the server's `sys.all_objects` |

### 2.2 Metadata, connections, performance
| # | Pitfall (release) | Rule |
|---|---|---|
| P-16 | Suggestions failed on **AG read-only secondaries** (11.1.7, 11.3.1, 11.3.13). Azure Synapse serverless (10.16.4). AWS RDS crash (11.3.2). Azure SQL IDENTITY (10.10) | Metadata query must be read-only, avoid `sys.sysservers`/instance-level DMVs that need permissions, tolerate missing columns per edition (feature-detect `sys.columns.is_hidden`, `generated_always_type`, graph columns). Test matrix: on-prem 2016–2025, Azure SQL DB, MI, read-only database |
| P-17 | "Refresh Suggestions" firing constantly (auto-refresh experimental). Race condition in schema loading (11.5.4). Background loading failures → incomplete suggestions (9.5) | Change detection is **cheap and debounced** (max once per N sec per db, no refresh while typing). A single in-flight load per db with cancellation. A partial failure never replaces a good snapshot |
| P-18 | Linked-server loading touched `sysservers` even when disabled (10.3.3) | Every optional loader is truly off when disabled |
| P-19 | **Typing laggy with large snippets** (10.12.3). Parameter loading degraded performance (11.0.5). Unnecessary **disk activity on selection** (10.6.4) | Snippets indexed once at load. Parameters loaded in the bulk query, never per keystroke. **Zero I/O on the typing path** |
| P-20 | SSMS freeze/hang when **switching tabs or opening files** (11.3.12). Crash when **switching connection** in a window (11.1.7). Null refs on focus changes (11.1.4) | Tab switch / connection change only enqueues work. Never synchronous SQL on the UI thread. Defensive null handling around `CurrentlyActiveWndConnectionInfo` |
| P-21 | "Unsupported SSMS authentication method" crash (11.1.7). MFA/Entra refresh failures (10.4.3, 10.16.13). SQL auth outside domain (10.4.1) | Connection bridge: try to **reuse SSMS's live connection** or its token provider. If the auth type is unsupported, degrade to script-local suggestions with a status message, never crash |
| P-22 | Unlicensed/disabled mode **broke native "auto list members"** (10.6.2) | When our extension is toggled off, the command filter passes everything through untouched |

### 2.3 SSMS host integration
| # | Pitfall (release) | Rule |
|---|---|---|
| P-23 | Not loading on SSMS 21/22 startup (10.16.8, 11.3.8), menu not shown after install/upgrade (11.3.7), loading failure after upgrade on SSMS 22 (11.2.1 note), SSMS 22.5 compatibility (11.3.10) | CI smoke test of install + load against **each SSMS minor from 22.3 up**. Package loads via background AsyncPackage. MEF parts do not depend on the package being loaded |
| P-24 | Couldn't disable native IntelliSense on 22.6+ (11.3.18). Disabling it killed error highlighting (11.4.2) | See §5.3: coexist and intercept, don't disable |
| P-25 | Dark mode/theme issues on SSMS 21/22 (11.3.x) | Popup uses VS theme resource keys (`EnvironmentColors`, `CommonControlsColors`), and is tested in Light/Dark/Blue/High-contrast |
| P-26 | Processing **non-SQL documents** (11.1.6) | Attach only to SQL query editor views (check language service GUID / content type) |
| P-27 | Template parameters window popped after snippet completion (10.3.9, 10.4.1). `$` handling broke autofixes (10.12.1) | Snippet engine must not use SSMS `<param,type,value>` template syntax, and `$` escapes (`$$`) are supported |

---

## 3. Open-source SSMS extensions reviewed (source-level)

| Project (license) | SSMS 22? | What's reusable as a pattern | Limits |
|---|---|---|---|
| **AxialSqlTools** (Apache-2.0) | Yes (`[22.0,)`, CoreEditor `[18.0,)`, built with VS 2026) | `KeypressCommandFilter : IOleCommandTarget` added via `IVsTextView.AddCommandFilter`, handles `TAB/RETURN/COMPLETEWORD/SHOWMEMBERLIST`. Snippet replacement via `IVsTextLines.ReplaceLines`. `AsteriskExpansionService` uses `TSql170Parser` + `sys.columns`/`tempdb.sys.columns` with an FMTONLY fallback. `ScriptFactoryAccess.GetCurrentConnectionInfo()` builds a `SqlConnectionStringBuilder` from `UIConnectionInfo` advanced options (DATABASE, ENCRYPT, TRUST_SERVER_CERTIFICATE, auth mode). References SSMS DLLs by HintPath into the SSMS install | Hooks views lazily on DTE `WindowActivated` via reflection (`DocData.TextManager`). Per-expansion SQL round trips (slow on big DBs). No popup |
| **Sql4Cds** (MIT) | Yes (`MarkMpn.Sql4Cds.SSMS.22`, amd64 + arm64 targets) | Separate per-SSMS-version VSIX projects sharing code via `.projitems`. `Microsoft.VisualStudio.SDK 17.14` with `ExcludeAssets="runtime"`. `ScriptFactoryWrapper.GetCurrentlyActiveFrameDocView(ServiceCache.VSMonitorSelection…)` to reach `SqlScriptEditorControl`. `Autocomplete.cs` (XTB/LanguageServer) is a good **catalog of edge cases**: TVF alias parsing, `INSERT INTO t (` not a TVF, look-ahead for FROM when the caret is in the SELECT list, `DECLARE @x` regex for variables, bracketed multi-part name regex, unique alias generation | Word-list based (`ReverseWords`) with string allocations and regexes per keystroke, so not our perf model. Dataverse metadata, not SQL Server |
| **ssms-extension-manager** (OSS) | Yes (SSMS 22+) | Discovers SSMS instances. Installs with `Common7\IDE\VSIXInstaller.exe /quiet <vsix>`, uninstalls with `/quiet /u:<Identity.Id>`. Reads `dd_VSIXInstaller_*.log` for errors. Per-machine `Common7\IDE\Extensions` vs per-user `%LOCALAPPDATA%` roots. Handles same-version reinstall (uninstall first) | Tool, not an editor extension |
| **ssms-object-explorer-menu** (OSS) | Yes (`[22.0,]`, CoreEditor `[17.0,19.0)`) | `ServiceCache.ScriptFactory` usage on SSMS 22 | Object Explorer only |
| **SSMS-Schema-Folders**, **ssms-executor** (OSS) | Yes (`[21.0,23.0)` amd64 + legacy x86 target) | Multi-target manifest pattern (not needed: 22.3+ only) | No editor completion |
| **SSMSPlus** (OSS) | No (18–20) | `CurrentlyActiveWndConnectionInfo?.UIConnectionInfo` null-safe access. Demo harness pattern (UI testable outside SSMS). README explicitly calls IntelliSense a non-goal ("reflection heavy") | Old shell |
| **microsoft/sqltoolsservice** (MIT) | n/a (ADS/VS Code backend) | Reference for how Microsoft's own completion uses `Microsoft.SqlServer.Management.SqlParser` binder + metadata provider, keyword lists and timeouts | Binder is heavy. We use it only as a behavioural reference |

**Conclusion:** the plumbing is proven in open source: manifest, install, connection, command filter, text replacement, ScriptDom. The completion engine, metadata cache, popup and ranking are ours to build.

---

## 4. Goals, budgets, non-goals

- **Latency:** keystroke → list visible **≤ 30 ms p95**, list re-filter **≤ 8 ms p95**, with a 100k-column database loaded. Measured in-product (ETW) and in CI benchmarks.
- **Cold start:** suggestions from the disk cache within **150 ms** of opening a query window on a known DB. Fresh load of 50k objects / 500k columns **< 5 s** in the background.
- **Memory:** ≤ 80 MB managed per 100k columns. Unused DB snapshots evicted (LRU, 30 min).
- **Never** block the UI thread on SQL, disk or locks. **Never** crash SSMS: every entry point is guarded.
- Out of scope: see §1.5. No support for SSMS < 22.3.

---

## 5. Architecture

```
┌──────────── SSMS 22.3+ process (x64, or Arm64 CLR on Arm devices; VS 18.3+ shell; .NET Framework 4.8) ────────────┐
│                                                                                                                  │
│  SsmsIntelis.Vsix  (net48)                                                                                       │
│   ├─ IntelisPackage : AsyncPackage   background autoload (ShellInitialized), options pages, commands (Ctrl+Shift+Alt+D/P) │
│   ├─ ViewAttach      IVsTextViewCreationListener (MEF, filtered to SQL editor) → per-view controller              │
│   ├─ CommandFilter   IOleCommandTarget ahead of the SQL language service: TYPECHAR, BACKSPACE, TAB, RETURN,       │
│   │                  COMPLETEWORD, SHOWMEMBERLIST, ESC, UP/DOWN/PAGEUP/PAGEDN                                     │
│   ├─ SuggestionPopup WPF, virtualized list, themed; hosted as a Popup anchored to the caret                        │
│   ├─ ConnectionBridge ServiceCache.ScriptFactory → ConnectionKey(server, db, auth), DB-change + window events       │
│   └─ Diagnostics     EventSource spans, rolling file log (off by default), hidden latency tool window             │
│            │ in-proc calls                                                                                        │
│  SsmsIntelis.Core  (netstandard2.0, no VS/SSMS deps)                                                              │
│   Lexer (incremental) → StatementLocator → ContextAnalyzer → ScopeBuilder (+ScriptSymbols)                        │
│   → CandidateProvider → Matcher/Ranker → Expanders (alias, *, INSERT, EXEC, JOIN ON, GROUP BY) → Snippets         │
│            │ reads immutable snapshots                                                                            │
│  SsmsIntelis.Metadata  (netstandard2.0)                                                                           │
│   Loader (1 round trip/db) → Snapshot (struct arrays + string pool + indexes) → DiskCache → ChangeDetector        │
│   BuiltinCatalog (embedded BuiltinCatalog.txt: keywords, functions+aggregate flags+params, types, sys views)                     │
└──────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

### 5.1 VSIX packaging (settled)
```xml
<Installation>
  <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.3,)">
    <ProductArchitecture>amd64</ProductArchitecture>
  </InstallationTarget>
  <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.3,)">
    <ProductArchitecture>arm64</ProductArchitecture>
  </InstallationTarget>
</Installation>
<Prerequisites>
  <Prerequisite Id="Microsoft.VisualStudio.Component.CoreEditor" Version="[18.0,)" DisplayName="Visual Studio core editor" />
</Prerequisites>
<Assets>
  <Asset Type="Microsoft.VisualStudio.VsPackage" Path="|%CurrentProject%;PkgdefProjectOutputGroup|" />
  <Asset Type="Microsoft.VisualStudio.MefComponent" Path="|%CurrentProject%|" />
</Assets>
```
- Project: classic VSIX csproj targeting **.NET Framework 4.8** (4.7.2 works too, as used by Axial/Sql4Cds), **`PlatformTarget=AnyCPU`, `Prefer32Bit=false`**. `Microsoft.VisualStudio.SDK` (17.14+, `ExcludeAssets="runtime"`) + `Microsoft.VSSDK.BuildTools`. Build with VS 2026.
- **Reference policy (driven by §0.1):**
  - Compile-time reference to **`SqlWorkbench.Interfaces` only** (asm 22.200.0.0, stable from 22.3 through 22.9). Take it from a **22.3.x** install (the minimum supported version), `Private=false`, never shipped in the VSIX.
  - `ServiceCache` (in SqlPackageBase) is **never used**. The script factory comes from `GetGlobalService(typeof(IScriptFactory))` (D-026.5).
  - **No compile-time reference** to `Microsoft.SqlServer.ConnectionInfo`, `RegSvrEnum`, `Smo`, `SQLEditors` (versioned SMO identities changed 17.100 → 18.100). Access them through reflection in `ConnectionBridge`, with cached delegates for speed.
  - `Microsoft.Data.SqlClient`: referenced by `SsmsIntelis.Metadata` only (asm 6.0.0.0), `Private=false`, plus a runtime `AssemblyResolve` fallback to the SqlClient already loaded in SSMS.
  - **No ScriptDom, no MessagePack.** CI fails if the VSIX contains any `Microsoft.SqlServer.*`, `Microsoft.Data.SqlClient*`, `Microsoft.VisualStudio.*` or `MessagePack*` binaries.
- Debug: F5 launches `SSMS.exe /rootsuffix Exp`, which must be verified in Phase 0 (fallback: deploy into `%LOCALAPPDATA%\Microsoft\SSMS\22.0_*\Extensions\SsmsIntelis`).
- Runtime guard: on package init read `SSMS.isolation.ini` `InstallationVersion`. If < 22.3, show an info bar and stay disabled (belt and braces in case the manifest range isn't enforced).
- Install: double-click VSIX or `VSIXInstaller.exe /quiet SsmsIntelis.vsix`. Uninstall `/quiet /u:SsmsIntelis.<guid>`. Publish to the Open SSMS VSIX Gallery + GitHub Releases.

### 5.2 Attaching to query windows
- Primary: MEF `IVsTextViewCreationListener` with `[ContentType]` + `[TextViewRole(PrimaryDocument)]`. **Phase 0** logs the actual content type name of SQL query buffers (expected to derive from the legacy "SQL" language service) and filters to it. Also check the buffer's language service GUID `{c4d96929-…}` (P-26).
- Fallback (proven in AxialSqlTools): DTE `WindowActivated` → `DocData.TextManager.GetActiveView` → `AddCommandFilter`, with a registered-view set to avoid double hooks.
- Per view: `ViewController` owns the command filter, popup, and a `DocumentState` (token cache + script symbols), and is disposed on view close.

### 5.3 Coexistence with native IntelliSense and Copilot (critical)
- **Don't disable native IntelliSense** (P-24: it kills error squiggles on 22.6+, and the toggle API changed).
- Our filter sits **ahead** of the language service in the command chain. When Intelis is enabled, for SQL views we:
  1. Handle `COMPLETEWORD`/`SHOWMEMBERLIST` (Ctrl+Space / Ctrl+J) ourselves and return `S_OK` without forwarding, so no native popup.
  2. On `TYPECHAR`, forward the char first (so text is inserted), then run our trigger logic. **Phase 0 spike:** find a way to stop native auto-list **without touching settings** (candidates: dismissing its `IVsCompletionSet` via `UpdateCompletionStatus(null)` right after forwarding, or intercepting the presenter via MEF). Settings-based approaches (`fAutoListMembers` via `IVsTextManager.SetUserPreferences`, the IntelliSense toggle) are **last resort only**: their storage moved to Unified Settings in 22.6, so they behave differently on 22.3–22.5 and 22.6+ (see §0.1). Must be validated on **both 22.3.x and ≥ 22.6** with error highlighting still working.
  3. Passthrough mode when toggled off: forward everything untouched (P-22).
- **Copilot ghost text / Next Edit Suggestions** (present from 22.2.1, on by default until 22.5.2, accept shortcut customizable only from 22.5.0): if a Copilot suggestion is visible and **our popup is closed**, Tab goes to Copilot. If our popup is open, Tab commits our item and dismisses the ghost text. Detect ghost text via the VS 18 inline-suggestion MEF services (Phase 0 spike on 22.3 and latest). Always provide the option "Commit key: Tab | Enter | both".

### 5.4 Why our own popup (not VS async completion)
> **Superseded for v1.0 by D-026.1:** SPIKE-006 showed that the VS async presenter gives one themed popup within budget. v1.0 uses it. The points below apply only if v1.x needs a custom popup.
- The host is a legacy language service. Mixing MEF async completion with it risks double popups and focus fights, and we'd still need a command filter.
- Needed UX that the VS completion presenter can't do well: category filter, column-picker tab (v1.x), definition side panel (v1.x), Ctrl-to-transparent, custom commit semantics per context.
- Performance control: virtualized `ListBox` with recycled containers, pre-rendered glyphs (`KnownMonikers` → frozen `BitmapSource` cache), and filtering on our own arrays.
- Phase 0 still builds a 1-day `IAsyncCompletionSource` prototype to compare. If it works cleanly with no native conflict, we can reuse its presenter for the list and keep extras in side panels.

### 5.5 Core engine (hot path design)
**Lexer**
- Operates on `ITextSnapshot` chunks through a `ReadOnlySpan<char>` adapter. Tokens are `struct Token { Kind; Start; Length; Flags }` in pooled arrays.
- Handles: `[ident]` with `]]`, `"ident"` (QUOTED_IDENTIFIER), `N'..'` with `''`, nested `/* */` (P-02), `--`, `GO [count]` on its own line, `$(sqlcmd)` and `:setvar` lines (P-01), `@`, `@@`, `#`, `##`, numbers, `0x…`, operators, `::`.
- **Incremental**: on `TextBuffer.Changed`, re-lex from the start of the token before the edit until the token stream re-synchronizes (same kind + same end offset shifted). Typical cost per keystroke: 1–3 tokens.
- Keyword recognition: static perfect-hash over upper-case ASCII, ordinal (P-13).

**StatementLocator**
- Batch = between `GO` lines. Inside a batch, finds statement boundaries using `;`, statement-start keywords at paren depth 0 (`SELECT` not preceded by `UNION|EXCEPT|INTERSECT|(`, `INSERT`, `UPDATE`, `DELETE`, `MERGE`, `WITH` before CTE, `DECLARE`, `SET`, `IF`, `BEGIN`, `END`, `EXEC`, `CREATE`, `ALTER`…). Tolerant of missing `;`.

**ContextAnalyzer** (backward from caret, max ~64 tokens)
Produces `CompletionContext { Kind, Filter, Qualifier, ReplaceSpan, ClauseInfo }`:
- `ObjectRef(kinds)` after FROM/JOIN/APPLY/UPDATE/INTO/MERGE [INTO]/USING/TRUNCATE TABLE/`DROP|ALTER TABLE|VIEW|PROC…`
- `ColumnRef(scope)` in SELECT list, WHERE, ON, GROUP BY (no window funcs, P-08), HAVING, ORDER BY, SET, OUTPUT, MERGE WHEN
- `Member(qualifier)` after `x.`: resolves as alias → table/CTE/#temp/@tvar → schema → database → linked server (P-14)
- `JoinOn(left, right)` directly after ON (also after `AND` inside ON)
- `GroupByAll` after `GROUP BY ` (offer "All non-aggregated columns" first)
- `ExecTarget` after EXEC/EXECUTE (not `EXECUTE AS`, P-12). `ExecArgs(proc, usedParams)` inside the arg list
- `InsertColumns(table)` inside `INSERT INTO t (`. `None` inside `VALUES (…)` (P-08)
- `Variable` after `@`. `DataType` after `DECLARE @x `, `AS` in CAST/CONVERT, column definitions, `RETURNS`
- `Database` after `USE`. `Keyword(allowedSet)` by clause state machine. `None` in strings/comments/numbers (P-01)

**ScopeBuilder**
- Scans the **whole statement** (also after the caret) for sources: tables/views/synonyms (resolve to base), TVFs `f(...) AS a`, derived tables `(SELECT…) d`, `(VALUES…) v(c1,c2)` (P-06), CTEs (with explicit column lists or inferred select list), `#temp`, `@tvar`, `OPENJSON … WITH (...)`, PIVOT/UNPIVOT (opaque output with explicit columns when determinable, P-07).
- Scope chain for nested subqueries and correlated references (P-04). UPDATE/DELETE with FROM aliases (P-05).
- **ScriptSymbols** per batch/script, rebuilt incrementally: `DECLARE @v type`, `DECLARE @t TABLE(...)`, `CREATE TABLE #t(...)`, `SELECT … INTO #t` (column names + inferred types, P-11), `ALTER TABLE #t ADD/DROP` (P-11), procedure parameters when editing `CREATE/ALTER PROC`.

**CandidateProvider + Matcher/Ranker**
- Candidates come only from the context's category. Large sets use sorted prefix indexes (binary search), then CamelHump/initials/substring on a capped scan. Top-K by partial heap (K=200).
- Match score: exact > case-insensitive prefix > CamelHump/initials (`_`, `-`, case breaks) > word-start > substring.
- Rank = match + context weight (e.g. after `USE`: databases. After `FROM`: tables > views > TVFs > synonyms > schemas > databases. In a column def: types) + FK proximity to in-scope tables + default-schema bonus + (v1.x) usage frequency with time decay.
- Rules: keywords above snippets, except an exact snippet-name match goes to the top. Non-ranked mode is strictly alphabetical (10.10.3 bug).
- Dedupe (P-09). Allocation-free filtering. Strings compared ordinal-ignore-case (P-13).

**Expanders** (single undo transaction each, via `ITextUndoHistory`/`ITextEdit`)
- Alias insertion (docs algorithm + ignored prefixes + custom map + uniqueness + optional `AS`)
- `*` + Tab → column list (skip hidden/graph internal, respect qualification rules)
- `INSERT INTO t` → `(cols) VALUES (typed placeholders)`, excluding identity (option), computed, rowversion and `GENERATED ALWAYS`
- `EXEC p` → `@p1 = <default|placeholder>, …` with OUTPUT markers
- `ON` → FK-based conditions first (multi-column FKs → `AND`), then same-name/`<table>Id` heuristics
- `GROUP BY` → all non-aggregated select expressions (aggregate flag from BuiltinCatalog, `OVER()` excluded, P-10)

**Snippets**
- JSON files: `{ "name":"ssf", "description":"SELECT * FROM", "body":"SELECT * FROM $CURSOR$" }` (owner 2026-12-20: `ssf` + Tab gives `SELECT * FROM ` with the caret after it, so the table list opens there; must be a default snippet).
- Defaults folder + user folder (+ optional team folder). Indexed once at load and via file watcher (P-19).
- Placeholder session: tracking spans, Tab/Shift+Tab/Enter navigation, `$$` escape, no SSMS template syntax (P-27).

### 5.6 Metadata
**One round trip per database** (background, `SET NOCOUNT ON; SET LOCK_TIMEOUT 2000;` + `READ UNCOMMITTED`, CommandTimeout 30 s, cancellable), multiple result sets:
1. `sys.schemas` + `SCHEMA_NAME(default_schema)` for the current user
2. `sys.objects` (U, V, P, PC, FN, IF, TF, FS, FT, SN, SO, TT via `sys.table_types`) + `sys.synonyms.base_object_name`
3. `sys.columns` joined to `sys.types` (ordinal, type, max_length/precision/scale, nullable, identity, computed, `is_hidden`, `generated_always_type`, graph flags **feature-detected** per server version, P-16)
4. `sys.parameters` (+ `has_default_value`, output. Actual default text is parsed lazily from the module definition on first EXEC expansion, since `default_value` is NULL for T-SQL procs)
5. `sys.foreign_keys` + `sys.foreign_key_columns`. PK/unique from `sys.indexes`/`sys.index_columns`
6. `sys.extended_properties` `MS_Description` (lazy, v1.x tooltips)
- Server level once per connection: `sys.databases` (name, state, `HAS_DBACCESS`), linked servers only if enabled (P-18).
- Readable secondaries / Azure / RDS: no instance DMVs, no `sysservers`, and a failed optional result set is ignored (P-16).

**Snapshot store**
- Immutable per `(server, database, principal)`. Struct arrays + one string pool. Indexes: sorted name keys per kind, CamelHump initials, `objectId → columns range`, FK adjacency.
- Swapped atomically (`Interlocked.Exchange`). A failed/partial load never replaces a good snapshot (P-17).

**Disk cache**: custom binary format (`BinaryWriter`: magic + format version + string pool + struct arrays), **no serializer dependency** (see §0.1), to `%LOCALAPPDATA%\SsmsIntelis\cache\<hash(server|db)>.bin`. Written after load, off-thread. An unknown format version means the file is discarded. Contains **no credentials**.

**Change detection** (P-17): on window focus / DB change, at most every 60 s per db: `SELECT MAX(modify_date), COUNT(*) FROM sys.objects` (+ `sys.columns` count). Reload only when it differs. Also reload after executing a batch containing DDL in that window. Never while the popup is open.

**Cross-database** (**MVP, Phase 4**, owner D-028 2026-12-21; was v1.x): three-part names `OtherDb.Schema.Object` and `OtherDb.` member lists (schemas, then objects, then alias columns, e.g. `FROM OtherDb.S.[A.B] PC ... PC.`). `OtherDb.` triggers a lazy load of that DB's snapshot (P-14, 10.11 refresh updates referenced DBs too).

### 5.7 Connection bridge
- `IScriptFactory.CurrentlyActiveWndConnectionInfo?.UIConnectionInfo` → server, database (`AdvancedOptions["DATABASE"]`), auth type, encrypt/trust flags (Axial pattern). Null-safe at every step (P-20).
- Access path (D-026.5): `IScriptFactory` via `GetGlobalService` (compile-time, Interfaces). DocView `Connection` and `ISqlEditorService` events via reflection, with a focus-poll fallback and the SPIKE-003 guards F2–F4. **`UIConnectionInfo` is read via reflection** (`ServerName`, `UserName`, `Password`, `AuthenticationType`, `AdvancedOptions`), because its assembly (RegSvrEnum) changed identity 17.100 → 18.100 inside 22.x. Member lookups are cached as compiled delegates on first use. A missing member → log once + script-local mode.
- Track **per window**: map `IVsWindowFrame`/view → connection key. Update on DB dropdown change / `USE` execution / Change Connection (P-20). Phase 0: find the SSMS event for connection change (fallback: poll on focus + after execute).
- Auth: Windows + SQL auth via `SqlConnectionStringBuilder`. **Entra/MFA** (Phase 0 spike): reuse SSMS's token provider / `SqlConnectionInfo.AccessToken` if exposed. Otherwise use `Authentication=ActiveDirectoryInteractive` with the SqlClient token cache (single sign-in), and if all fails fall back to script-local suggestions with a visible status (P-21).

---

## 6. Solution layout
```
SsmsIntelis.sln
├─ src/
│  ├─ SsmsIntelis.Core/            netstandard2.0   lexer, locator, analyzer, scopes, symbols, matcher, expanders, snippets
│  ├─ SsmsIntelis.Metadata/        netstandard2.0   loader, snapshot, disk cache, change detector
│  └─ SsmsIntelis.Vsix/            net48 AnyCPU        package, MEF listener, command filter, popup, bridge, options
├─ tests/
│  ├─ SsmsIntelis.Core.Tests/      xUnit, caret-marker specs: "SELECT o.| FROM dbo.Orders o" → expect [...]
│  │                               one test file per pitfall group P-01..P-15
│  ├─ SsmsIntelis.Metadata.Tests/  Testcontainers SQL Server 2019/2022/2025 + AdventureWorks + synthetic 100k-column DB
│  ├─ SsmsIntelis.Corpus/          real-world scripts; truncate-at-every-token fuzz (no exception, < 10 ms)
│  └─ SsmsIntelis.Benchmarks/      BenchmarkDotNet: lex, incremental relex, analyze, rank, snapshot load
├─ tools/
│  ├─ Playground/                  WPF app: AvalonEdit + Core + popup, iterate without restarting SSMS
│  └─ CatalogGen/                  generates Core/Catalog/BuiltinCatalog.txt (embedded in Core) from sys.all_objects/all_parameters per SQL version
└─ .github/workflows/              build, tests, benchmark regression gate (>15 %), VSIX content check, artifact
```

---

## 7. Roadmap

| Phase | Scope | Exit criteria |
|---|---|---|
| **0. Spikes (1.5 wk)** | Run everything on **two VMs: SSMS 22.3.3 and latest (22.10)**. (a) VSIX with manifest §5.1 installs and loads on both, is refused on < 22.3, and loads on an Arm64 device if available. (b) Log the SQL buffer content type. (c) Command filter ahead of the language service. **Suppress native auto-list while keeping squiggles**. (d) Read connection incl. DB change events. Entra MFA path. (e) Copilot ghost-text detection. (f) 1-day `IAsyncCompletionSource` comparison. (g) `/rootsuffix Exp` debugging | Written findings in `docs/spikes.md`. Go/no-go on popup approach and native suppression method |
| **1. Core engine (3 wk)** — **DONE 2026-12-20** (GATE-002 GO-with-conditions, D-022; C1/C3 met, C2 Playground check open); cards `docs/cards/PHASE1_INDEX.md` | Lexer + incremental, locator, analyzer, scopes, script symbols, matcher, BuiltinCatalog, Playground | ≥ 400 caret tests incl. P-01..P-15. Corpus fuzz clean. Analyze+rank < 5 ms p95 on 5k-line script |
| **2. Metadata (2 wk)** — **DONE 2026-12-20** (GATE-003 GO-with-conditions, D-025; open: C1 SQL2025 Aw check, C2 Azure O-3 before Phase 5, C3 run without SQL tests; owner OK pending); cards `docs/cards/PHASE2_INDEX.md` | Loader, snapshot, disk cache, change detector, connection filters | AdventureWorks + 100k-column DB: memory/time budgets met. Works on Azure SQL DB and on read-only databases (P-16) |
| **3. SSMS MVP (2 wk)** — **DONE 2026-12-22** (GATE-004 GO-with-conditions, `docs/cards/GATE-004-RESULT.md`, Proposed D-029; open C1 22.3.3, C2 Azure, C3 Ctrl+K, Ctrl+Q chord check, C4 SQL2025 Aw, C5 100k latency n≥100, C6 theme, C7 dogfood; owner OK pending); cards `docs/cards/PHASE3_INDEX.md` | Popup, triggers, commit keys, Ctrl+Space/Ctrl+Shift+Alt+D/Ctrl+K, Ctrl+Q, connection bridge, options page, theming (P-25), passthrough mode (P-22) | Daily-usable completion for objects/columns/keywords/variables. p95 ≤ 30 ms measured in SSMS. No native double popup. Error squiggles still work |
| **4. Expanders + snippets (2 wk)** — **CARDS WRITTEN 2026-12-22** (design `docs/design/phase4.md`); cards `docs/cards/PHASE4_INDEX.md` | Aliases, `*`, INSERT, EXEC, JOIN ON, GROUP BY all non-aggregated, snippets + placeholders, **cross-database names (D-028)**, trigger names, ALTER INDEX / BACKUP / RESTORE / DBCC keywords | All MVP rows in §1 done. 1-week dogfood on real work |
| **5. Hardening + release (1 wk)** | Exception guards, logging, **SSMS minor matrix smoke test: 22.3.3, 22.4.1, 22.5.2, 22.6.0, 22.7.2, 22.9.x, latest** (install, load, completion, squiggles, Copilot Tab), installer docs, gallery publish | v1.0 on GitHub Releases + Open SSMS VSIX Gallery |
| **6. v1.x** | Column picker, category filter, definition panel/tooltips, usage ranking, linked servers (cross-db moved to Phase 4, D-028), surround-with snippets, Ctrl-transparency, schema filter | Incremental releases |

---

## 8. Risks

| Risk | Likelihood | Mitigation |
|---|---|---|
| SSMS minor update breaks internals (seen repeatedly in SQL Prompt notes: 22.3, 22.4, 22.5, 22.6) | High | All SSMS-internal calls isolated in `ConnectionBridge`/`NativeSuppression`, reflection with feature checks, CI smoke tests on new SSMS builds, fast patch releases |
| Can't cleanly suppress native completion without losing squiggles | Medium | Phase 0 go/no-go. Fallbacks: per-language auto-list preference, or dismiss native completion set on open. Worst case: document "Tools › Options › T-SQL › IntelliSense → Auto list members off" (not full IntelliSense off) |
| Entra/MFA connections can't be reused | Medium | SqlClient interactive auth with token cache. Script-local mode otherwise |
| SSMS changes assembly identities again (happened in 22.x: SqlClient 5→6 around 22.3, SMO 17.100→18.100) | High | Compile-time reference only to `SqlWorkbench.Interfaces`. Reflection for SMO types. SqlClient isolated in Metadata with an `AssemblyResolve` fallback. No ScriptDom/MessagePack. Matrix tests per minor |
| Assembly conflicts with other extensions (e.g. SqlLizard ships ScriptDom 17) | Low (after policy above) | We load none of those assemblies |
| Heuristic analyzer misses edge cases | Certain | Pitfall-driven test suite, corpus fuzzing, "report wrong suggestion" command that saves the anonymized statement + caret for a test case |
| Very large catalogs (1M+ columns) | Low–Med | Lazy per-table column loading after the object index. Connection filters |

---

## 9. Agent team

The project is built by a team of Claude Code subagents, **the main Claude Code session acting as code and logic reviewer**, and one human owner. **Model tier follows task difficulty:** cheap models do well-specified, repetitive work, and expensive models are reserved for ambiguity, architecture and SSMS internals.

### 9.1 Model tiers

| Tier | Model | Use for | Don't use for |
|---|---|---|---|
| **T1 – low** | `haiku` (Haiku 4.5) | Fully specified tasks with clear acceptance criteria: data files, docs, formatting, log triage | Design decisions, threading, SSMS internals, anything "figure out how", build/CI scaffolding and tests (moved to T2, D-016) |
| **T2 – mid** | `sonnet` (Sonnet 5) | Implementing a designed component, build/CI scaffolding, compat scripts, test writing from design docs, code review, benchmarks, debugging with a known repro | Open-ended spikes into undocumented SSMS behavior |
| **T3 – high** | `opus` (Opus 5) | Architecture, task breakdown, Phase 0 spikes, native IntelliSense suppression, reflection bridge, perf/threading reviews of the hot path, escalations | Anything a T1/T2 brief can fully describe |

### 9.2 Roster

| Agent (`.claude/agents/<name>.md`) | Tier | Owns | Typical output |
|---|---|---|---|
| **Main session: code & logic reviewer** (not a subagent, Opus 5) | T3 | **Reviews every agent result before it's accepted**: correctness of the T-SQL context logic, PLAN rules P-01…P-27, reference policy §5.1, SSMS 22.3 minimum, threading (no UI-thread I/O), hot-path allocations, test adequacy vs. acceptance criteria. Returns a card to its agent with findings, or re-tiers it (§9.5 rule 4) | Verdict per card: accept / changes requested (numbered findings) / escalate |
| **lead-architect** | T3 | PLAN.md, `docs/decisions.md`, task breakdown into cards (§9.4), phase gates, design decisions. Does **not** review code (the main session does) | Task cards, decision records, go/no-go |
| **ssms-integration** | T3 | Phase 0 spikes, `IntelisPackage`, view attach, `CommandFilter`, native completion suppression, Copilot/Tab coexistence, `ConnectionBridge` (reflection), version guard | Spike reports in `docs/spikes.md`, integration code |
| **core-engine** | T2 | Lexer, StatementLocator, ContextAnalyzer, ScopeBuilder, ScriptSymbols, Matcher/Ranker, Expanders, snippet engine | Code + unit tests for its component |
| **metadata** | T2 | Loader SQL, Snapshot store, binary disk cache, ChangeDetector, connection filters | Code + integration tests (Testcontainers) |
| **ui-popup** | T2 | WPF suggestion popup, virtualization, glyph cache, theming, options pages | Code + Playground demo |
| **perf** | T2 | BenchmarkDotNet suites, allocation checks, ETW spans, CI regression gate, latency tool window | Benchmarks, perf reports, fixes |
| **test-writer** | T2 (D-016) | Caret-marker tests generated from §2 pitfall tables and card examples. Corpus truncation cases | Test files only |
| **catalog-gen** | T1 | BuiltinCatalog data (curated function list with aggregate flags, sysvars), plus running CatalogGen against the local SQL 2022/2025 instances and validating its output (D-018e, D-019). Default snippet JSON files | Data files + schema validation |
| **build-ci** | T2 (D-016) | csproj/sln scaffolding from templates, `source.extension.vsixmanifest` per §5.1, GitHub Actions, VSIX content check script (forbidden assemblies), version bumps | Build files, workflows, scripts |
| **docs** | T1 | README, CHANGELOG, user guide (shortcuts, options), formatting spike notes the T3 agents write | Markdown |
| **compat-runner** | T2 (D-016) | Runs scripted install/load smoke checks on the SSMS matrix VMs (22.3.3 → latest), collects `ActivityLog.xml` / VSIXInstaller logs, summarizes failures | Pass/fail table + log excerpts |

**The human owner** does whatever agents can't do reliably: clicking through SSMS UI on the matrix VMs, Entra/MFA sign-ins, publishing releases, and approving phase gates.

### 9.3 Who works on what, per phase

The main session reviews the output of **every** row below.

| Phase | T3 | T2 | T1 |
|---|---|---|---|
| 0. Spikes | ssms-integration (all spikes), lead-architect (go/no-go) | — | build-ci (hello-world VSIX scaffold, manifest `[22.3,)`), compat-runner (install on 22.3.3 + latest), docs (format spike notes) |
| 1. Core engine (parallel with Phase 0 end, D-014) | lead-architect (cards, design docs) | core-engine, perf (benchmarks), test-writer (P-01…P-15 + context tests, corpus), build-ci (projects, CI), metadata (CatalogGen tool), ui-popup (Playground) | catalog-gen (curated function list, run CatalogGen) |
| 2. Metadata | lead-architect (snapshot design) | metadata, perf, test-writer (loader edge cases per P-16…P-19), build-ci (Testcontainers workflow) | — |
| 3. SSMS MVP (thin end-to-end slice first, D-018c) | ssms-integration (filter, suppression, bridge) | ui-popup, perf (in-SSMS latency), compat-runner (matrix smoke) | docs (shortcuts/options) |
| 4. Expanders + snippets | lead-architect (cards) | core-engine, ui-popup (placeholders), test-writer (expander tests) | catalog-gen (default snippets) |
| 5. Hardening + release | lead-architect (release gate), ssms-integration (fixes for matrix failures, in-process regression driver, D-015) | perf, compat-runner (full matrix), build-ci (release workflow) | docs (README, CHANGELOG) |

### 9.4 Task card (every delegated task uses this format)
```
ID / Title:        CORE-012  Lexer: nested block comments
Agent / Tier:      core-engine / T2
Context (read only these): PLAN.md §5.5 "Lexer", §2 P-02; src/SsmsIntelis.Core/Lexing/Lexer.cs
Task:              Support nested /* */ with depth counting; token flag InComment.
Acceptance:        tests/Core.Tests/Lexing/NestedCommentTests.cs green; benchmark Lex_5kLines ≤ +3%
Out of scope:      Analyzer changes
Report:            ≤ 150 words: what changed, files, test/bench numbers, open questions
```
- T1 cards must be **fully deterministic**: exact files, inputs, expected outputs, examples. If a T1 agent would have to make a design choice, the card goes back to lead-architect to be split or re-tiered.
- T2 cards may be specified at **design level** (key types, invariants, rules, examples, usually in `docs/design/<component>.md`). The agent implements without re-deciding the design (D-016).

### 9.5 Token-saving rules
1. **Point, don't paste.** Cards reference PLAN sections and file paths. Agents never read the whole PLAN.md or the repo "for context".
2. **Search with `Explore`**, not with a T2/T3 agent reading files.
3. **Small reports.** Agents return ≤ 150 words + a file list. No code dumps in reports, since the diff is in the repo.
4. **Escalation ladder instead of starting high:** T1 fails acceptance twice → T2 gets the same card + failure notes. T2 fails twice → T3. lead-architect records re-tiering so similar cards start at the right tier next time.
5. **Continue, don't respawn.** Follow-ups go to the same agent via `SendMessage` so it keeps its context. A fresh spawn re-reads everything.
6. **Parallel only when independent.** Use `isolation: worktree` for parallel code tasks (e.g. test-writer + core-engine on different folders). Never two agents on the same files.
7. **Shared memory in files, not in prompts:** `docs/decisions.md` (ADR-style, one paragraph each), `docs/spikes.md`, `docs/tiering.md` (which card types needed escalation).
8. **Reviews are scoped:** the main-session reviewer reads the card, the diff and the PLAN rule IDs named on the card, plus the test/benchmark results, not the whole repo. Depth scales with risk: T1 data/docs/scaffolding cards get a quick check against acceptance criteria. Cards labeled `hot-path`, `threading` or `ssms-internal` get a full logic review (edge cases, races, allocations, 22.3 compatibility).
9. **No speculative work:** agents do not refactor, reformat or "improve" outside their card.

### 9.6 Setup
- Created: `.claude/agents/` (11 agents), `docs/cards/_TEMPLATE.md`, `docs/decisions.md`, `docs/spikes.md`, `docs/tiering.md`.
- Agent definitions live in `.claude/agents/<name>.md` with frontmatter `model: haiku|sonnet|opus`, a tool allowlist (T1 agents: Read/Edit/Write/Grep/Glob plus a limited Bash for their own scripts, no web), and a system prompt that includes the fixed rules: **SSMS 22.3 minimum**, the reference policy (§5.1), no UI-thread I/O, ordinal string comparisons, and the report format (§9.4).
- **Flow per card:** lead-architect writes the card → the assigned agent implements (background, worktree if parallel) → **main session reviews** → accept (merge) or send numbered findings back to the **same** agent via `SendMessage` → after 2 failed rounds, re-tier (§9.5 rule 4).
- The owner starts phases and approves phase gates. lead-architect updates the PLAN.md phase status after the main session accepts the phase's cards.

---

## 10. Sources
- Microsoft: [SSMS 22 release notes](https://learn.microsoft.com/en-us/ssms/release-notes-22) · [SSMS known issues](https://learn.microsoft.com/en-us/ssms/known-issues) · [Q&A: x64 extension on SSMS 22 Arm64](https://learn.microsoft.com/en-us/answers/questions/5665791/will-an-ssms-22-extension-built-for-x64-run-on-ssm) · [SSMS 22.3 announcement](https://techcommunity.microsoft.com/blog/sqlserver/announcing-database-instructions-and-a-lot-of-fixes-in-sql-server-management-stu/4494468)
- Community: [SSMS 22 latest update crashing (22.3.0 extension breakage)](https://www.sqlservercentral.com/forums/topic/ssms-22-latest-update-crashing)
- Redgate SQL Prompt docs: [Code completion & IntelliSense](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense) · [Quick ref](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense/using-and-configuring-code-completion-suggestions-quick-ref) · [Inserting suggestions](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense/inserting-suggestions-into-your-code) · [Column picker](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense/inserting-columns-with-the-column-picker) · [Aliases](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense/working-with-aliases) · [Definition box & tooltips](https://documentation.red-gate.com/sp/sql-code-completion-and-intellisense/using-the-object-definition-box-and-object-tooltips) · [Customizing inserted code](https://documentation.red-gate.com/sp/managing-sql-prompt-behavior/customizing-inserted-code) · [Snippets quick ref](https://documentation.red-gate.com/sp/sql-code-snippets/creating-and-using-sql-code-snippets-quick-ref) · [Worked examples](https://documentation.red-gate.com/sp/worked-examples) · [GROUP BY hidden gem](https://www.red-gate.com/hub/product-learning/sql-prompt/sql-prompt-hidden-gem-auto-fill-group-clause) · [FAQ](https://www.red-gate.com/products/sql-prompt/faq/)
- Release notes: [index](https://documentation.red-gate.com/sp/release-notes-and-other-versions) · 11.0–11.5 under `/sp/release-notes-and-other-versions/` · 10.0–10.16 under `/sp10/…` · 9.x under `/sp9/…`
- Support threads: [Refresh Suggestions constantly](https://productsupport.red-gate.com/hc/en-us/community/posts/24972110930717-SQL-Prompt-is-triggering-Refresh-Suggestions-constantly) · [GROUP BY non-aggregated missing columns](https://productsupport.red-gate.com/hc/en-us/community/posts/24973368479517-Group-By-All-Non-Aggregated-Columns-not-listing-all-non-aggregated-columns)
- Open source: [AxialSqlTools](https://github.com/Axial-SQL/AxialSqlTools) · [Sql4Cds](https://github.com/MarkMpn/Sql4Cds) · [ssms-extension-manager](https://github.com/Blake-goofy/ssms-extension-manager) · [ssms-object-explorer-menu](https://github.com/brink-daniel/ssms-object-explorer-menu) · [SSMS-Schema-Folders](https://github.com/nicholas-ross/SSMS-Schema-Folders) · [ssms-executor](https://github.com/tkwj/ssms-executor) · [SSMSPlus](https://github.com/akarzazi/SSMSPlus) · [sqltoolsservice](https://github.com/microsoft/sqltoolsservice) · [SSMS Extensions list](https://erikej.github.io/SsmsExtensions/) · [Open SSMS VSIX Gallery](https://ssmsgallery.azurewebsites.net/)
