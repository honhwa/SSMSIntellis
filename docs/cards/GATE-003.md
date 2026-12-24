# GATE-003  Phase 2 exit

- **Agent / Tier:** lead-architect / T3
- **Labels:** docs
- **Context (read only these):** PLAN §7 Phase 2 row; `docs/cards/PHASE2_INDEX.md`; D-013, D-024; the reports of META-001…004 and PERF-003; `artifacts/perf/PERF-003.md`.
- **Task:** Check the exit criteria and record the result as a decision (D-017 gate format):
  1. AdventureWorks stand-in (`IntelisMeta_Aw`, D-024) and the 100k-column DB load `Complete` on `localhost` (16.0) and `localhost\SQL2025` (17.0, Aw only) and meet every PERF-003 budget on net48.
  2. Read-only DB (`IntelisMeta_RO`) loads `Complete` (P-16, D-013).
  3. Azure SQL DB: owner step result, or "NOT TESTED – owner step pending" (D-024). Not testable locally, so it cannot block GO alone; it becomes a condition due before Phase 5.
  4. P-17 behaviour proven by META-004 tests (single flight, debounce, no bad swap, popup hold).
  5. Guards green: no VS/SSMS references in Metadata, SqlClient confined to `Loading/`, no secrets in logs/cache (META-001/003 tests).
  6. `eng/Build-Local.ps1 -Perf` green, with and without `INTELIS_SQL_TESTS=1`.
  List follow-up cards (perf misses, Phase 3 carry-overs: ConnectionBridge F2/F3 guards, Ctrl+Shift+D binding to `MetadataService.Refresh(force)`, SqlClient `AssemblyResolve` fallback, background warm-up from GATE-002 C2) and update PLAN §7 Phase 2 status after the owner's OK.
- **Acceptance:** Decision entry with one line per criterion, owner OK recorded, PLAN §7 updated.
- **Out of scope:** Code, reviews of diffs.
- **Depends on:** META-001…004 and PERF-003 accepted.
- **PLAN rules:** §7 Phase 2 exit, P-16, P-17, D-013, D-017, D-023, D-024.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Result (lead-architect, 2026-12-20)
**GO-with-conditions** (D-025). Owner OK: pending.
1. Aw + 100k Complete within budget on net48: localhost (16.0) MET; localhost\SQL2025 (17.0) NOT RUN, because the DBs were never created there → C1.
2. IntelisMeta_RO loads Complete: MET (live Metadata tests 135/135 with no skips).
3. Azure SQL DB: NOT TESTED, owner step pending (O-3) → C2.
4. P-17 (META-004 tests): MET (green on net10.0 and net48).
5. Guards (no VS/SSMS refs, SqlClient only in Loading/, no secrets): MET (green).
6. `Build-Local.ps1 -Perf`: green WITH the SQL tests. No run WITHOUT them is shown in the evidence, because they now auto-enable → C3.
Follow-ups: C4 and C5, plus the Phase 3 carry-overs listed in D-025.

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **C3 met (main session, 2026-12-20):** `eng\Build-Local.ps1 -NoSql` (new switch that forces the live SQL tests off) passes. Metadata ran 128 tests and skipped 7. All other steps are green.
- **C1 met (main session, 2026-12-20, owner OK):** setup-testdbs.sql was run on localhost\SQL2025. Counts verified: Aw 70 tables, 100k 100,000 columns, RO read-only. Loading tests ran with INTELIS_SQL_SERVERS=localhost;localhost\SQL2025: 40/40 on net10.0 and net48.
