# SPIKE-001 Attach to SQL query views: content type, LS GUID, attach path
Status: 22.3.3=NOT TESTED; latest=PASS (22.9.12105.275, local-22.9; float re-dock NOT TESTED)
Tried-summary: Broad MEF view listeners plus DTE WindowActivated with a simulated registered-view set, logged across 11 window kinds on SSMS 22.9.
Recommendation-summary: MEF IVsTextViewCreationListener only, [ContentType("SQL")] + PrimaryDocument role, runtime check TypeName=="SQL" (Ordinal) AND LS GUID {c4d96929-a9b0-42cc-b3e0-adac0435d7f2}. No DTE fallback.
Gate: G-2=GO (provisional until 22.3.3)

## Question
Which deterministic predicate identifies SSMS T-SQL query editor views, and which attach path (MEF, DTE fallback, both) fires exactly once per query view without double hooks?

## Tried
1. `spikes/Spike.Attach`: `IVsTextViewCreationListener` + `IWpfTextViewCreationListener`, `[ContentType("any")]`, 10 roles (OR-ed). For each view it logs the content type and its base types, roles, `GetLanguageServiceID`, moniker, `ITextDocument.FilePath`, and the hosting frame 750 ms later. -> [latest] fired for every text view. No `error` events.
2. DTE `WindowActivated` -> frame view (`VsShellUtilities.GetTextView`) and `IVsTextManager.GetActiveView` -> registered-view set decision (nothing hooked). -> [latest] 37 `skip(already-registered-by-mef)`, 2 `not-sql`, 0 `would-hook`.
3. Owner UI run on the dev box (server `(local)`, SQL Server 2022 16.0.1190.2), 2026-09-15 06:44-07:04 UTC. Install/uninstall via `Invoke-SmokeInstall.ps1` -> [latest] install pass (marker found, 0 extension errors), uninstall pass (`smoke-uninstall-final`, run by main session).

### Run notes / attribution
- The owner restarted SSMS for every scenario. `Spike.Attach.log` has one `package-init` per process (`seq` resets), so each block maps to the preceding mark. The 06:44:25 process is the smoke-install launch.
- `marks.log`: the stale 2026-09-14 `4` line is ignored. Mark `6` appears twice (06:49:11, 06:50:48). The only Script-As view (06:49:54, caption `(local).Test`) comes before the last `6` mark. Nothing was logged between the last `6` and `7`, so it is attributed to scenario 6.
- There are no marks for 13/14/end. The events after mark 12 are attributed by content (**inferred**). 13 = `Execution plan.xml` view (07:02:39). 14 = everything after the XML view closed (07:02:49 to exit 07:04:30): only `dte-activated` lines, no new views.
- Scenario 9: the tab floated. `Window > Dock as Tabbed Document` was greyed out, so re-dock is NOT TESTED.
- `scenarios/ActivityLog.xml` covers only the last process (scenarios 12-14), because each launch overwrote `/log`. `smoke-install/ActivityLog.xml` covers the 06:44:25 process. For processes 4-11, the evidence of no exceptions is the absence of `error` lines in `Spike.Attach.log` (`Guard.Report` writes to both).

## Findings
- [latest] Every T-SQL editor view (New Query, opened `.sql`, Script As, SQLCMD, split secondary, reopen) has content type `SQL` with base types `code,text,any`. Its roles are `DEBUGGABLE,PRIMARYDOCUMENT,ANALYZABLE,DOCUMENT,EDITABLE,INTERACTIVE,STRUCTURED,ZOOMABLE,UBIDIFF,UBIRIGHTDIFF`. Its LS is `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}`. DocView is `Microsoft.SqlServer.Management.UI.VSIntegration.Editors.SqlScriptEditorControl`. Content type and LS GUID are already final inside `VsTextViewCreated`, so no deferred check is needed.
- [latest] All excluded kinds fail both `TypeName=="SQL"` and the LS GUID check:
  - `.txt`: `plaintext`, LS `{8239bec4-ee87-11d0-8c98-00c04fc2ab22}`, and it **has PRIMARYDOCUMENT**, so the role alone is not a filter.
  - XML plan: `XML` (base `code,text,any`, so `code` is not a filter either), LS `{f6819a78-a205-47b5-be1c-675b3c7f0b8e}`, PRIMARYDOCUMENT.
  - Output: `Output`, roles `OUTPUTWINDOW,INTERACTIVE`.
  - Results-pane text view: `text`, roles without PRIMARYDOCUMENT, `textDoc=Temp.txt`, no frame. It is created on query execution and closed with its query window.
- [latest] MEF `VsTextViewCreated` fired exactly once per view in every scenario (`mefVsCount=1` on every `view-closed`). `IWpfTextViewCreationListener` fires 15 ms to 1.3 s **before** `VsTextViewCreated` for the same view.
- [latest] Split: `Window > Split` creates a **new** view (new `IVsTextView`, same buffer, frame match `codewindow-secondary`) and MEF fires once for it. `Remove Split` closed the **original primary** view (view 4, 06:54:43). The split-created view survived until exit. Clicking between panes raises no `WindowActivated` (`dteSeen=0` for the secondary view).
- [latest] Float: floating a tab creates no new view and closes none (same view ids, no MEF event). DTE activations of the floated window resolve to the already-registered view.
- [latest] SQLCMD mode toggled on an open window creates no new view. After the toggle, DTE activations still show LS `{c4d96929-…}`. The content type after the toggle was not re-logged (it was logged only at creation).
- [latest] Reopen after close: a new view and a new buffer each time, and MEF fires once each time.
- [latest] DTE `WindowActivated` always fires after `VsTextViewCreated` (10-110 ms later), so the registered set never had to hook a view (0 `would-hook`).
- [latest] `IVsTextManager.GetActiveView` is unreliable inside `WindowActivated`. It returns the previously active view (`sameView=0` on 14 of 39 document activations). It keeps returning a SQL view while a tool window (Object Explorer, Output) has focus. Once it returned an `IVsTextView` the broad MEF listener never saw (`<unregistered>`, text LS). The frame-based lookup was always correct.
- [latest] Threading: all view, DTE and frame-probe events ran on managed thread 1. `package-init` ran on pool threads (5-23). The spike's `ui|bg` column says `bg` everywhere because of a logger bug: the UI thread id was never set. The source is fixed to use `ThreadHelper.CheckAccess()` and rebuilt, but not re-run.
- [latest] ActivityLog: no Error entries from Spike.Attach in either log. The only Spike.Attach entry is `[Information] loaded 0.0.1.0`. Other errors are SSMS/shell (Unified Settings, ClientRights, autoupdatescheduler, fonts & colors cache, Scc).
- [both] Static: `RadLangSvc.pkgdef` maps `Language Services\SQL` and `.SQL` to `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}` (checked on the 22.9 install only).

| Window kind | Build | Content type | Base types | Roles | LS GUID | MEF fired count | DTE seen |
|---|---|---|---|---|---|---|---|
| New Query (4) | local-22.9 | SQL | code,text,any | SQLDOC* | {c4d96929-a9b0-42cc-b3e0-adac0435d7f2} | 1 | yes, skip (registered by MEF) |
| Opened .sql file (5) | local-22.9 | SQL | code,text,any | SQLDOC* | {c4d96929-…} | 1 | yes, skip |
| OE Script As -> New Query Editor Window (6) | local-22.9 | SQL | code,text,any | SQLDOC* | {c4d96929-…} | 1 | yes, skip |
| SQLCMD-mode query (7) | local-22.9 | SQL (at creation) | code,text,any | SQLDOC* | {c4d96929-…} (also after toggle) | 1 (toggle: 0 new) | yes, skip |
| Split window, secondary view (8) | local-22.9 | SQL | code,text,any | SQLDOC* | {c4d96929-…} | 1 (new view, same buffer) | no (pane switch raises no WindowActivated) |
| Float tab (9) | local-22.9 | unchanged (no new view) | – | – | {c4d96929-…} | 0 new | yes, skip (same view) |
| Re-dock tab (9) | local-22.9 | NOT TESTED (command greyed out) | | | | | |
| Reopen after close (10) | local-22.9 | SQL | code,text,any | SQLDOC* | {c4d96929-…} | 1 per open (new view + buffer) | yes, skip |
| .txt file (11) | local-22.9 | plaintext | text,any | SQLDOC* (incl. PRIMARYDOCUMENT) | {8239bec4-ee87-11d0-8c98-00c04fc2ab22} | 1 | yes, not-sql |
| Output window (12) | local-22.9 | Output | text,any | OUTPUTWINDOW,INTERACTIVE | {8239bec4-…} | 1 per pane (2 seen) | tool window, no view |
| XML plan, Show Execution Plan XML (13, inferred) | local-22.9 | XML | code,text,any | SQLDOC* | {f6819a78-a205-47b5-be1c-675b3c7f0b8e} | 1 | yes, not-sql |
| Results pane text view (at execution) | local-22.9 | text | any | ANALYZABLE,DOCUMENT,EDITABLE,INTERACTIVE,STRUCTURED,ZOOMABLE | {8239bec4-…} | 1 | no (no frame) |
| Results to text (14, inferred) | local-22.9 | no new text view created | – | – | – | 0 | activations only |
| (all kinds) | vm-a-22.3.3 | NOT TESTED | | | | | |

SQLDOC* = `DEBUGGABLE,PRIMARYDOCUMENT,ANALYZABLE,DOCUMENT,EDITABLE,INTERACTIVE,STRUCTURED,ZOOMABLE,UBIDIFF,UBIRIGHTDIFF`.

## Recommendation
**Predicate** (for SPIKE-002/005/006 and `src`). All comparisons are ordinal, and all three terms are required:
```csharp
static readonly Guid SqlLangSvc = new Guid("c4d96929-a9b0-42cc-b3e0-adac0435d7f2");
bool IsSqlQueryView(IWpfTextView view, IVsTextView adapter) =>
    view.Roles.Contains(PredefinedTextViewRoles.PrimaryDocument)
    && string.Equals(view.TextBuffer.ContentType.TypeName, "SQL", StringComparison.Ordinal)
    && ((IVsTextBuffer)linesOf(adapter)).GetLanguageServiceID(out var g) == VSConstants.S_OK && g == SqlLangSvc;
```
- The LS GUID and the content type name each separated every observed kind. Both are kept, so a future SQL-derived content type (or a non-RadLangSvc SQL buffer) cannot slip in. For the provisional LS-GUID predicate this is a strict superset change: add the role and TypeName terms.
- The PrimaryDocument role excludes the results-pane text view and the Output view. It does not exclude `.txt` or XML, which is why the other two terms are required.

**Attach path:** MEF `IVsTextViewCreationListener` only, exported with `[ContentType("SQL")]` + `[TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]`, and the runtime predicate above as a guard.
- Create one controller per `IVsTextView` (not per document). Split creates a second view on the same buffer, and Remove Split may close the original while the new one survives. Dispose on `IWpfTextView.Closed`.
- Drop the DTE fallback. On 22.9 it never found a view MEF had missed, it cannot see split secondary views, and `GetActiveView` in `WindowActivated` returns stale or foreign views. If a fallback is ever needed for 22.3.3, resolve the view through the frame (`VsShellUtilities.GetTextView` / `IVsCodeWindow` primary+secondary), never `GetActiveView`, and keep a weak registered-view set keyed by the `IVsTextView` reference.

## Evidence
`artifacts/spikes/SPIKE-001/local-22.9/`: `smoke-install/{result.json,VSIXInstaller.log,ActivityLog.xml}`, `scenarios/{Spike.Attach.log,marks.log,load.log,ActivityLog.xml}`, `observed.md`, `smoke-uninstall-final/result.json`. (`smoke-uninstall/` is a pre-install cleanup from 08:43 and is not evidence.)

New Query (scenario 4, fields trimmed):
```
06:45:07.0416 mef-wpf-created view=1 buf=1 ct=SQL roles=DEBUGGABLE,PRIMARYDOCUMENT,...
06:45:07.8100 mef-vs-created  view=1 mefVsCount=1 reg=registered ct=SQL base=code,text,any ls={c4d96929-a9b0-42cc-b3e0-adac0435d7f2} ctNameEqSQL=1 hasPrimaryDocRole=1
06:45:07.8543 dte-activated   caption=SQLQuery1.sql docLang=SQL frameView=1 activeView=1 dteDecision=skip(already-registered-by-mef)
06:45:12.0015 frame-probe     view=1 match=codewindow-primary caption=SQLQuery1.sql - (local).master (...) docViewType=...SqlScriptEditorControl
06:45:22.2360 view-closed     view=1 mefVsCount=1 mefWpfCount=1 dteSeen=1 regBy=mef
```
Split (scenario 8):
```
06:54:13.1849 mef-vs-created view=4 buf=4 ct=SQL ls={c4d96929-...}
06:54:23.4652 mef-vs-created view=5 buf=4 mefVsCount=1 ct=SQL ls={c4d96929-...}
06:54:24.2238 frame-probe    view=5 match=codewindow-secondary caption=SQLQuery4.sql - (local).master (...)
06:54:43.8796 view-closed    view=4 buf=4 mefVsCount=1 dteSeen=1
06:54:59.7959 view-closed    view=5 buf=4 mefVsCount=1 dteSeen=0
```
Exclusions (scenarios 11-13):
```
07:00:35.3214 mef-vs-created view=1 ct=plaintext base=text,any roles=...PRIMARYDOCUMENT... ls={8239bec4-ee87-11d0-8c98-00c04fc2ab22} ctNameEqSQL=0 textDoc=...\sample.txt
07:01:25.5942 mef-vs-created view=1 ct=Output base=text,any roles=OUTPUTWINDOW,INTERACTIVE ls={8239bec4-...} hasPrimaryDocRole=0
07:02:28.5298 mef-vs-created view=6 ct=text base=any roles=ANALYZABLE,DOCUMENT,EDITABLE,INTERACTIVE,STRUCTURED,ZOOMABLE hasPrimaryDocRole=0 textDoc=Temp.txt
07:02:39.1488 mef-vs-created view=8 ct=XML base=code,text,any roles=...PRIMARYDOCUMENT... ls={f6819a78-a205-47b5-be1c-675b3c7f0b8e} textDoc=...\i51hbl5w..xml
07:02:39.1659 dte-activated  caption=Execution plan.xml docLang=XML dteDecision=not-sql
```
Stale or foreign `GetActiveView` (scenarios 5, 7, 13):
```
06:46:35.2686 dte-activated caption=Object Explorer kind=Tool frameView=<none> activeView=1 activeViewLsIsSql=1
06:52:53.6171 dte-activated caption=SQLQuery1.sql kind=Document frameView=1 activeView=2 sameView=0
07:01:42.2025 dte-activated caption=SQLQuery4.sql kind=Document frameView=5 activeView=<unregistered> activeViewLs={8239bec4-...} sameView=0
```

## Open risks
- 22.3.3 is not tested. The predicate and MEF behavior are provisional until then (D-010). The 22.3 editor architecture is expected to be unchanged (§0.1), but that is unproven.
- Re-dock after float is not tested. Float created no new view; re-dock is expected to behave the same but is unverified.
- Scenario 13/14 attribution is inferred. It is not proven whether the `ct=text` results-pane view is the Messages pane or the Results-to-text pane. Either way the PrimaryDocument role and TypeName exclude it.
- The content type after an in-place SQLCMD toggle was not re-read. The LS GUID was confirmed unchanged. If SQLCMD ever swapped the content type, the MEF `[ContentType("SQL")]` export would not re-fire, but no new view is created, so an attached controller stays attached.
- ActivityLog for processes 4-11 was overwritten. The no-exception evidence for those runs rests on `Spike.Attach.log`.
- The spike's `ui|bg` column was wrong in this run (logger bug, fixed in source, not re-run). The thread ids prove that the handlers ran on thread 1.
