# SSMS-004  SSMS: apply InsertPlan, placeholder navigation, `*` trigger, snippets folders, options

- **Agent / Tier:** ssms-integration / T3 (opus)
- **Labels:** ssms-internal, threading, P-19, P-22, P-25, P-27
- **Context (read only these):** `docs/design/phase4.md` §6; D-012, D-026.3; Proposed D-029.2–.3; HOST-004 public API; files `src/SsmsIntelis.Vsix/{Completion,Editor,Options}/`, `Infrastructure/IntelisRuntime.cs`, `IntelisPackage.cs`.
- **Task:**
  1. `CommitManager`: for an item with a Plan, replace the ReplaceSpan with `Plan.NormalizeNewlines(<snapshot line break, default "\r\n">)` in **one** `ITextEdit` inside **one** undo transaction; place the caret / start the placeholder session; else `DecideAfterCommit` → start a new session when Host says Start (owner rule: `ssf` + Tab opens the table list).
  2. Placeholder adapter: tracking spans (EdgeInclusive) per stop + tracking point for the final caret; `CommandFilter` takes Tab/Shift+Tab/Enter/Esc **only** while a session is active and our list is closed; caret moves feed `OnCaretMoved`; session ends on buffer close/view close. Copilot ghost text: if a Copilot suggestion is visible, Tab is not taken (log `placeholder-tab-yield`).
  3. Typed `*` → Host TriggerPolicy (no Vsix decision). `CommitTabOnly` honoured via CommitPolicy.
  4. `FileSystemWatcher` adapter for `IFolderWatcher` (created off the UI thread, disposed with the package, missing folder → no watcher, no error).
  5. Options page: the HOST-004 options (grid, own settings collection only).
- **Inputs / examples:** `INSERT INTO dbo.T` + Tab → column list + VALUES with the first value selected; Tab cycles; one Ctrl+Z restores `INSERT INTO dbo.T`; `ssf` + Tab → `SELECT * FROM ` and the table list opens; `SELECT *` + Enter → newline, no expansion; `SELECT *` + Tab → column list.
- **Acceptance:** `eng/Build-Local.ps1` green (main session); VSIX content check green; no decision logic in Vsix (GATE-004 C9); PH4-M2 smoke (SMOKE-002) passes.
- **Out of scope:** Core/Host logic changes (send findings back to their cards), placeholder highlight adornment (v1.x), surround-with (v1.x).
- **Depends on:** CORE-012, HOST-004, SMOKE-001 accepted. **Parallel group:** G4 (with TEST-006, PERF-004). **Owns:** `src/SsmsIntelis.Vsix/` (parts named above).
- **PLAN rules:** §1.2, §1.4, §5.5 Expanders/Snippets, P-19, P-20, P-22, P-25, P-27, D-012, D-026, §5.1 reference policy.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
