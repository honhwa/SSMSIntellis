# SPIKE-006 IAsyncCompletionSource prototype vs custom popup
Status: 22.3.3=NOT TESTED; latest=PENDING owner run (22.9.12105.275)
Tried-summary: Static 5,000-item IAsyncCompletionSource + per-item commit manager, no-op command filter toggle, Ctrl+Space trigger toggle, key-to-ItemsUpdated timestamps; awaiting owner UI run.
Recommendation-summary: DRAFT, pending evidence. Default stays custom WPF popup (D-003 G-3) unless every G-3 condition passes on local-22.9; then provisional until 22.3.3.
Gate: G-3=PENDING (custom popup | async completion presenter; provisional until 22.3.3 once decided)

## Question
Can the VS async completion presenter replace the custom popup (PLAN §5.4) in SSMS query windows? Per D-003 G-3 it must show no double popup, no focus fight, per-item Tab/Enter/both commit, and filter p95 <= 30 ms on 5k items. Sub-questions: activation on the legacy SQL LS buffer; double popup with and without a no-op command filter; Ctrl+Space when the LS handles `COMPLETEWORD`; theming Dark/Light; Copilot ghost text interplay.

## Tried
1. `spikes/Spike.AsyncCompletion`: `IAsyncCompletionSourceProvider` + `IAsyncCompletionCommitManagerProvider`, `[ContentType("any")]`, returning null unless the buffer's legacy LS GUID is `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}` (provisional predicate, see Open risks). 5,000 items built once (pre-warmed on a background thread in `InitializeAsync`), one cached `CompletionContext`, 6 `KnownMonikers` glyphs + 6 filters. Commit keys per item `i % 3`: Tab+Enter / Tab / Enter; typed commit chars per item from three shared arrays. -> [latest] pending.
2. No-op `IOleCommandTarget` via `IVsTextViewCreationListener` (same predicate), menu toggle attach/detach. -> [latest] pending.
3. Menu toggles: source active (native baseline), Ctrl+Space swallow + `IAsyncCompletionBroker.TriggerCompletion`/`OpenOrUpdate`, disallowed Tab/Enter as `CancelCommit` vs `RaiseFurtherReturnKeyAndTabKeyCommandHandlers`. -> [latest] pending.
4. Latency: `key` (Stopwatch at filter entry) -> `items-updated` (`IAsyncCompletionSession.ItemsUpdated`, worker thread) and `ui-idle` (Background-priority dispatcher callback after that update). Offline: `Get-CompletionLatency.ps1`. -> [latest] pending.

## Findings
- [latest] Build: Release VSIX contains only `Spike.AsyncCompletion.dll` + manifest/pkgdef/catalog; `build\Check-VsixContent.ps1` exit 0; pkgdef has `BindingPaths` (D-011) and `Menus`. VS SDK language/intellisense assemblies come only from `Microsoft.VisualStudio.SDK` with `ExcludeAssets=runtime`.
- [both] Static (API docs, 17.14.249): Tab and Enter are not typed commit characters; the editor calls `TryCommit` with `'\t'` / `'\n'` (and `'\0'` for Ctrl+Space unique/double-click), so per-item Tab/Enter rules must live in the commit manager. `CommitBehavior.CancelCommit` "acts as if the typed character was not a commit character".
- [both] Static (API docs): `IAsyncCompletionSession.ItemsUpdated` is raised on a worker thread when filtering and sorting finish, before the presenter renders; `ui-idle` is an upper bound for "list visible".
- [latest] Static: `Common7\IDE\Extensions\Application\RadLangSvc.pkgdef` line 19 registers the SQL LS with `"EnableAsyncCompletion"=dword:00000001`, so native items may arrive through the same async broker; the first `items-updated` per session logs `ours`/`foreign` counts.

| Question | local-22.9 | vm-a-22.3.3 |
|---|---|---|
| Q1 Activates on SQL LS buffer (content type + base chain, source-provider-hit) | | NOT TESTED |
| Q2a Double popup, no-op filter ON (`SELECT Item`, `sys.`) | | NOT TESTED |
| Q2b Double popup, filter OFF | | NOT TESTED |
| Q2c Native items merged into the same session (`ours`/`foreign`) / native uses async broker (source OFF) | | NOT TESTED |
| Q2d Focus fight (Down arrow, caret) | | NOT TESTED |
| Q3a Ctrl+Space forwarded to LS opens our list | | NOT TESTED |
| Q3b Ctrl+Space via `TriggerCompletion` opens our list | | NOT TESTED |
| Q4a Per-item Tab-only / Enter-only / both (CancelCommit) | | NOT TESTED |
| Q4b Disallowed key passes through (RaiseFurther...) | | NOT TESTED |
| Q4c Per-item typed commit chars (space) | | NOT TESTED |
| Q5 Filter latency key->ItemsUpdated median / p95 (n) | | NOT TESTED |
| Q5b key->ui-idle median / p95 | | NOT TESTED |
| Q6 Theming Dark / Light | | NOT TESTED |
| Q7 Copilot ghost text + Tab | | NOT TESTED |
| Error squiggles still work with the spike | | NOT TESTED |
| G-3 conditions all met? | | NOT TESTED |

## Recommendation
Pending owner evidence (`spikes/Spike.AsyncCompletion/OWNER_STEPS.md`). Decision rule: G-3 = async completion presenter only if Q2a/Q2b show one list without native mixing or a clean way to exclude native, Q2d no focus fight, Q4a works per item, Q5 filter p95 <= 30 ms (n >= 100); otherwise G-3 = custom popup.

## Evidence
Expected under `artifacts/spikes/SPIKE-006/local-22.9/`: `smoke-install/`, `scenarios/` (Spike.AsyncCompletion.log, marks.log, load.log, ActivityLog.xml), `screenshots/`, `observed.md`, `latency.txt` (agent, from the log), `smoke-uninstall/`.

## Open risks
- Provisional predicate dependency on SPIKE-001: providers are registered for `"any"` and filter by LS GUID in `SqlBufferPredicate.IsSqlBuffer` (single method). If SPIKE-001 finds a different predicate, swap it there. The first SQL buffer logs its content type and base chain (`first-sql-buffer`).
- Registering an async source for `"any"` may make `IAsyncCompletionBroker.IsCompletionSupported` true for non-SQL editors (text, XML plan) and change their completion path even though our provider returns null there. Watch for behavior changes in other editors; the log records `asyncSupported` per SQL view only.
- Off the UI thread the predicate only trusts a cached positive result (no COM call); a first `GetOrCreate` on a worker thread would return null for that trigger (logged as `not-sql-first ... why=not-ui-thread`).
- Latency end point is `ItemsUpdated` (compute end), not pixels; `ui-idle` is a coarse upper bound. Keys superseded by fast typing have no update and are counted separately.
- 22.3–22.5 vs 22.6+: no settings are touched, so Unified Settings should not matter; the async editor version bundled with 22.3 is unverified.
