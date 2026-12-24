# SSMS-001  Thin end-to-end slice: package, attach, async completion adapters, R2 suppression

- **Agent / Tier:** ssms-integration / T3
- **Labels:** SSMS internals, D-018c slice, P-22, P-23, P-24, P-26
- **Context (read only these):** PLAN §5.1, §5.2, §5.3; P-22–P-26; D-011, D-012, D-019.5, D-026; spike results: SPIKE-006 `local-22.10/results.md`, SPIKE-002 `local-22.10/results.md`, `docs/spikes/SPIKE-001.md` (recommendation). Spike code to reuse: `spikes/Spike.AsyncCompletion/`, `spikes/Spike.Suppression/` (R2 parts only). HOST-001 public API.
- **Task:** in `src/SsmsIntelis.Vsix/` (thin adapters only; logic stays in Host):
  - `IntelisPackage` (AsyncPackage, background autoload, `[ProvideBindingPath]`):
    - Version guard: < 22.3 → info bar + disabled.
    - System.Memory guard: the loaded assembly version must be ≥ the 4.6.3 assembly version, else info bar + disabled (D-019.5).
    - SqlClient `AssemblyResolve` fallback to the copy SSMS already loaded.
    - `Warmup.Run()` on a background thread.
    - SQL Prompt detection (any loaded assembly named `RedGate.SQLPrompt*`, OrdinalIgnoreCase) → one-time info bar. Never read or write its settings.
  - View attach per SPIKE-001: `[ContentType("SQL")]` + PrimaryDocument + LS GUID check. One `CompletionController` per view, disposed on close.
  - `IAsyncCompletionSource`: participation from `TriggerPolicy`; items from `CompletionController.Compute`, computed off the UI thread from the immutable `ITextSnapshot`.
  - `IAsyncCompletionItemManager`: uses `Refilter`, keeping the Core order (D-026.1).
  - `IAsyncCompletionCommitManager`: uses `CommitPolicy`. The SPIKE-006 7h fix: a non-commit char is inserted.
  - Glyphs: `GlyphId` → `KnownMonikers` `ImageElement`, cached.
  - Suppression R2: the legacy `IIntellisensePresenterProvider` silent presenter for tracked SQL views, only while enabled. Drop the spike's "dismiss all async sessions" (D-026.2).
  - Command filter: Ctrl+Space/Ctrl+J are swallowed and trigger our session through `IAsyncCompletionBroker`. Everything else is forwarded. Do not assume we are the chain head (SPIKE-002 a). Disabled → full passthrough.
  - Latency: Stopwatch tick at TYPECHAR entry, plus the item-manager return → `LatencyRecorder` (no strings or logging per key). A menu command **Tools > SSMS Intelis > Write diagnostics** (`.vsct` created here) writes `LatencyRecorder.Format()` on a background thread to `%LOCALAPPDATA%\SsmsIntelis\diag\latency-<utc>.txt`.
  - Slice connection: on attach and on focus, read `IScriptFactory.CurrentlyActiveWndConnectionInfo` once (null-safe, by reflection for `UIConnectionInfo`) → `ConnectionFacts` → `ConnectionTracker`, so tables show up. Events and guards come in SSMS-002.
  - Every MEF/package entry point is wrapped in try/catch → log once → degrade. No I/O or SQL on the UI thread.
  - Investigate SPIKE-006 note (c), sessions dismissed after about 0.7 s, and fix or document it.
- **Acceptance:** `eng/Build-Local.ps1` green, VSIX content check green. No new logic in Vsix that a Host test could cover (reviewer check). The M1 smoke passes.
- **Budgets:** keystroke → items p95 ≤ 30 ms in SSMS (n ≥ 100, from `LatencyRecorder`). Filter overhead per TYPECHAR ≤ 1 ms p95.
- **Computer-use smoke M1** (main session; SSMS closed by the owner; results in `artifacts/smoke/PH3-M1/local-22.10/results.md`):
  1. `tools/compat/Invoke-SmokeInstall.ps1` install. Start SSMS, connect localhost (Windows auth), New Query on `IntelisMeta_Aw`.
  2. `SEL` → one popup (ours), Tab → `SELECT`. `SELECT * FROM ` → tables. Type `Sal` → filtered. Enter commits.
  3. Ctrl+Space and Ctrl+J on an empty line → our list only.
  4. `SELEC 1` → red squiggle still shown (P-24).
  5. `'abc ` and `-- FR` → no list (P-01).
  6. Type `SEL`, Down, Space → space inserted, nothing committed (7h).
  7. `SET ` → NOCOUNT etc.; `IntelisMeta_Aw.` → schemas (CORE-005 notes).
  8. List still visible 2 s after the last key (note c).
  9. Type 120 chars of identifiers, then run Write diagnostics and record n and p95. Close SSMS, ActivityLog has 0 SsmsIntelis errors, uninstall.
- **Out of scope:** events, F2–F4, commands, options page (SSMS-002); Copilot (D-012).
- **Depends on:** HOST-001, HOST-002. **Owns:** `src/SsmsIntelis.Vsix/` (except `Connection/`, `Options/`, and the refresh/toggle commands), including the `.vsct`.
- **PLAN rules:** §5.1–§5.3, P-22, P-23, P-24, P-25, P-26, D-012, D-019.5, D-026.1–.3/.6, guarded entry points, no UI-thread I/O.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **Note (main session, 2026-12-20, from HOST-001):** ItemPresenter's glyph names were picked by HOST-001 and are unverified. Map each one to a real `KnownMonikers` member and add a compile-time or unit check that every CompletionItemKind has a moniker.
