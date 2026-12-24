# SMOKE-002  PH4-M2 computer-use smoke: expanders, snippets, placeholders

- **Agent / Tier:** main session (computer use) / T3
- **Labels:** smoke
- **Context (read only these):** `docs/cards/PHASE3_INDEX.md` "Smoke rules"; `docs/design/phase4.md` §4–§6; `tools/compat/Invoke-SmokeInstall.ps1`.
- **Task:** install → test → uninstall on SSMS 22.10 (owner closed SSMS). SQL Prompt suggestions off for the run and restored. Never change SSMS or owner settings. DDL only in `IntelisMeta_Aw`, removed at the end. A test snippet file may be written to `%LOCALAPPDATA%\SsmsIntelis\Snippets\smoke.json` and is deleted at the end. Results → `artifacts/smoke/PH4-M2/local-22.10/results.md`.
- **Steps (window on `IntelisMeta_Aw`):**
  0. Setup: `CREATE PROCEDURE dbo.SmokeP @a int, @b nvarchar(10) = N'x', @c int OUTPUT AS SET @c = @a;`
  1. Alias: `SELECT * FROM Sales.SalesOrderHeader` committed → `soh` (or the alias per §4 for the actual table name); second copy in a JOIN → `soh1`.
  2. `*`: `SELECT *` + Tab with two joined tables → qualified list; `SELECT *` + Enter → newline only.
  3. INSERT: `INSERT INTO ` + pick a table + Tab → column list + VALUES, first value selected; Tab/Shift+Tab/Enter move; one Ctrl+Z restores the line.
  4. EXEC: `EXEC dbo.SmokeP` committed → `@a = 0, @b = DEFAULT, @c = @c OUTPUT`.
  5. JOIN ON: FK pair → condition on top; GROUP BY with `COUNT(*)` → "All non-aggregated columns" inserts the right list.
  6. Snippets: `ssf` + Tab → `SELECT * FROM ` and the table list opens (owner rule); `bt` + Tab on an indented line → indentation kept; `ct` → stops schema, name; write `smoke.json` with `[{"name":"zz1","description":"smoke","body":"PRINT $x:1$;"}]` → `zz1` offered within 2 s; delete it → gone within 2 s.
  7. Function: `GETD` + Tab → `GETDATE()` with the caret before `)`.
  8. Cross-db quick re-check (SMOKE-001 step 3) and 120+ keys on `IntelisMeta_100k`: Compute n ≥ 100 p95 ≤ 30 ms, Refilter p95 ≤ 30 ms.
  9. Cleanup `DROP PROCEDURE dbo.SmokeP;`, delete `smoke.json`. Close SSMS, intelis.log 0 ERROR, ActivityLog clean, uninstall.
- **Acceptance:** steps 0–9 PASS or each FAIL has a finding handed to the owning card's agent.
- **Depends on:** SSMS-004. **Parallel group:** none (needs SSMS). **Owns:** `artifacts/smoke/PH4-M2/`.
- **PLAN rules:** §1.2, §1.4, §7 Phase 4, P-19, P-22, P-27.
- **Report:** ≤ 150 words: status, results table path, findings
- **After PASS:** owner installs this build and starts the one-week dogfood (Phase 4 exit).

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
