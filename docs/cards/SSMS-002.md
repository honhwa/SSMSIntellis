# SSMS-002  ConnectionBridge (events + guards), refresh/toggle commands, options page, status

- **Agent / Tier:** ssms-integration / T3
- **Labels:** SSMS internals, reflection, P-17, P-20, P-21, P-22, P-25
- **Context (read only these):** PLAN §1.1 (refresh/toggle chords, connection filters), §5.7, P-17, P-20, P-21, P-22, P-25; D-024.5, D-026.5/.6; `docs/spikes/SPIKE-003.md` (Findings, Recommendation), `artifacts/spikes/SPIKE-003/local-22.10/results.md`; spike code `spikes/Spike.Connection/`; HOST-001 `IntelisOptions`, HOST-002 `ConnectionTracker` APIs.
- **Task:** in `src/SsmsIntelis.Vsix/{Connection,Commands,Options}/`:
  - **ConnectionBridge:**
    - `GetGlobalService(typeof(IScriptFactory))` (compile-time). Per-frame DocView `Connection` → `UIConnectionInfo` members by reflection (`ServerName`, `UserName`, `Password`, `AuthenticationType`, `AdvancedOptions`), cached as compiled delegates. A missing member → log once + ScriptLocal (P-21).
    - Events: `ISqlEditorService.ConnectionChanged/ConnectionDisconnected` and the per-editor `ConnectionChanged/ConnectionDisconnected/NewConnectionForScript`, bound by reflection. If they are absent (possibly on 22.3), fall back to a focus poll plus a poll after execute.
    - Every read → `ConnectionFacts` with `Source`/`SourceFrameId` → `ConnectionTracker.OnFacts`. The F2/F3/F4 logic lives in Host only.
    - After an execute completes → `NotifyExecuted(frame, batchText)`.
    - Handlers do no I/O and return in < 0.1 ms.
  - **Commands** (`.vsct` from SSMS-001), visible under **Tools > SSMS Intelis**:
    - "Refresh suggestions" (Ctrl+Shift+D, editor scope) → `ConnectionTracker.Refresh(activeFrame)`. This is the user's "refresh cache" button.
    - "Enable/disable suggestions" (Ctrl+Shift+P, checked state) → `IntelisOptions.Enabled`, live, no restart (P-22).
    - If a chord is already taken (for example by SQL Prompt), the menu item still works; log the conflict once.
  - **Options page** (Tools > Options > SSMS Intelis > General): `DialogPage` bound to `IntelisOptions`, stored in our own settings collection only. Never write SSMS or other extensions' settings.
  - **Status:** a status-bar text per active frame from `StatusFor` ("Intelis: ready (n objects)", "Intelis: loading…", "Intelis: script-only – <reason>", "Intelis: off"). Update it on the UI thread through `JoinableTaskFactory`, throttled to at most 4 per second.
  - All entry points guarded; reflection failures degrade and never crash (P-20, P-21).
- **Acceptance:** `eng/Build-Local.ps1` green. The bridge produces `ConnectionFacts` only; any decision logic found in Vsix → finding. The M2 smoke passes.
- **Budgets:** keystroke → items p95 ≤ 30 ms in SSMS with `IntelisMeta_100k` loaded (n ≥ 100). Tab switch: no UI-thread stall > 50 ms (ActivityLog/ETW not needed; observe with no visible hang).
- **Computer-use smoke M2** (main session; SSMS closed by the owner; GATE-004 evidence in `artifacts/smoke/PH3-M2/local-22.10/results.md`):
  1. Install. Connect localhost, New Query on `IntelisMeta_Aw`. Repeat M1 steps 2–5 quickly.
  2. DB dropdown → `IntelisMeta_100k`: tables of that DB within 2 s. `USE IntelisMeta_Aw` + F5 → back.
  3. Query > Disconnect → status "not connected", no catalog items. Reconnect → items back (F2).
  4. File > New > Database Engine Query, Cancel → no catalog (S9/F2). Connect SQL2025 from Object Explorer while another tab is active → that tab keeps its key (F3).
  5. In `IntelisMeta_Aw`: `CREATE TABLE dbo.SmokeT(x int)` + F5 → `SmokeT` offered within 5 s. `DROP TABLE dbo.SmokeT` + F5. Ctrl+Shift+D and the menu item → status shows loading → ready.
  6. Ctrl+Shift+P off → Ctrl+Space shows the **native** list (P-22); on again → ours.
  7. Open the options page and view it; change nothing. The list follows the current theme (P-25).
  8. 120+ typed keys on `IntelisMeta_100k`, then Write diagnostics → p95 ≤ 30 ms. Close SSMS, ActivityLog has 0 SsmsIntelis errors, uninstall.
- **Out of scope:** Entra/MFA token reuse, Copilot (D-012), schema filter (v1.x).
- **Depends on:** SSMS-001 (accepted after M1). **Owns:** `src/SsmsIntelis.Vsix/{Connection,Commands,Options}/` + its `.vsct` entries.
- **PLAN rules:** §1.1, §5.7, P-17, P-20, P-21, P-22, P-25, D-024.5, D-026.5/.6, reference policy (no SMO compile refs).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **Note (main session, 2026-12-20, from SSMS-001):** (1) Restart-on-`.` is currently decided inside the Vsix. Move that decision into Host `TriggerPolicy` (a Restart outcome) with unit tests, so the Vsix only executes it. (2) No Vsix test project: Vsix code stays a thin adapter, and its logic belongs in Host. Revisit at GATE-004. (3) GlyphMap maps Sum to Aggregate and Misc to QuestionMark; the package checks the mapping at load.

## M1 smoke findings to fix (main session, 2026-12-20)
See `artifacts/smoke/PH3-M1/local-22.10/results.md` F1–F4. In short: (F1) typed letters at statement start never open a list; (F2) space after `SET` opens none; (F3) a digit after `= ` kept a list open and Enter committed `LOG10`; (F4) prefix matches must outrank non-prefix ones in ObjectRef (`Pe` → EdgeTypes, OPENXML above Person tables). Add Host tests for each before the fix. M1 otherwise passed (latency p95 Compute 20.9 ms, Refilter 7.4 ms, 0 errors, single list, squiggles OK).

## M2 smoke (main session, 2026-12-21)
See `artifacts/smoke/PH3-M2/local-22.10/results.md`. F2, F3, F1 (non-empty doc) fixed in SSMS; latency p95 Compute 12.2 / Refilter 3.0 ms on 100k; 0 errors. Open: G1 empty-doc `SEL` (fallback never fired), G2 Ctrl+Shift+D/P lose to SQL Prompt (owner decision pending), G3 `dge` misses EdgeTypes, step 5 not run.
