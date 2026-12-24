# SMOKE-001  PH4-M1 computer-use smoke: cross-database, triggers, chord, latency

- **Agent / Tier:** main session (computer use) / T3
- **Labels:** smoke
- **Context (read only these):** `docs/cards/PHASE3_INDEX.md` "Smoke rules"; `docs/cards/GATE-004-RESULT.md` C3, C5; `docs/design/phase4.md` §2–§3; `tools/compat/Invoke-SmokeInstall.ps1`.
- **Task:** install → test → uninstall on SSMS 22.10 (owner has closed SSMS, O-2). SQL Prompt suggestions off for the run and restored (owner choice b). Never change SSMS or owner settings. DDL only in `IntelisMeta_Aw`, removed at the end. Results → `artifacts/smoke/PH4-M1/local-22.10/results.md` (same table format as PH3).
- **Steps:**
  0. Install. Log: `chord-check ... conflicts=0`; press **Ctrl+K, Ctrl+Q** in the editor twice → status `Intelis: off` then on (C3). Copy the `chord-free` line into the results.
  1. Setup in `IntelisMeta_Aw`: `CREATE SCHEMA Subsidy; CREATE TABLE Subsidy.[Common.PaymentGroup.PaymentCalculation](Id int PRIMARY KEY, Fld54 nvarchar(50)); CREATE TABLE dbo.TrgT(x int); CREATE TRIGGER dbo.trg_T ON dbo.TrgT AFTER INSERT AS RETURN;` (separate batches as needed).
  2. New query on `IntelisMeta_100k`: type `SELECT * FROM IntelisMeta_Aw.` → `Subsidy` listed (it may appear by itself after the first load, ≤ 2 s). `IntelisMeta_Aw.Subsidy.` → `Common.PaymentGroup.PaymentCalculation`, Tab inserts `[Common.PaymentGroup.PaymentCalculation]`.
  3. Owner shape: `SELECT PC. FROM IntelisMeta_Aw.Subsidy.[Common.PaymentGroup.PaymentCalculation] PC` with the caret after `PC.` → `Fld54`, `Id`.
  4. `SELECT * FROM NoSuchDb.` → no list, no error line. Ctrl+Shift+Alt+D → log shows the referenced DB refreshed.
  5. Window on `IntelisMeta_Aw`: `DISABLE TRIGGER ` → `trg_T` (detail `dbo.TrgT`); `ENABLE TRIGGER trg_T ON ` → tables; `ALTER INDEX ALL ON dbo.TrgT ` → REBUILD, REORGANIZE …
  6. Latency (C5): fresh SSMS start, first `SEL` in a new tab → record the first Compute; then ≥ 120 typed keys on `IntelisMeta_100k` → Write diagnostics: Compute n ≥ 100, p95 ≤ 30 ms; first Compute ≤ 100 ms.
  7. Cleanup: `DROP TRIGGER dbo.trg_T; DROP TABLE dbo.TrgT; DROP TABLE Subsidy.[Common.PaymentGroup.PaymentCalculation]; DROP SCHEMA Subsidy;`. Close SSMS, intelis.log 0 ERROR, ActivityLog no SsmsIntelis errors, uninstall.
- **Acceptance:** steps 0–7 PASS, or each FAIL has a finding (F-id) handed to SSMS-003's agent. C3 and C5 closed or re-assigned.
- **Depends on:** SSMS-003. **Parallel group:** none (needs SSMS). **Owns:** `artifacts/smoke/PH4-M1/`.
- **PLAN rules:** §7 Phase 4, P-14, P-20, P-22, GATE-004 C3/C5.
- **Report:** ≤ 150 words: status, results table path, findings
- **After PASS:** owner installs the build for daily use (GATE-004 C7).

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
