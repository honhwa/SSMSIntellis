# GATE-002  Phase 1 exit

- **Agent / Tier:** lead-architect / T3
- **Labels:** docs
- **Context (read only these):** PLAN.md §7 Phase 1 row; `docs/cards/PHASE1_INDEX.md`; the reports of CORE-007, TEST-003/004/005, PERF-002; `artifacts/perf/PERF-002.md`.
- **Task:** Check the exit criteria and record the result as a decision (D-017 gate format): (1) ≥ 400 caret tests incl. P-01…P-15, all green on net10.0 + net48 and in incremental mode; (2) corpus fuzz clean (no ErrorSink reports; repo + local system-module corpus); (3) analyze+rank p95 < 5 ms on the 5k-line script (net48); (4) no VS/SSMS references in Core (guard green); (5) the Playground runs the engine end to end. List follow-up cards (perf misses, NEEDS-SPEC items, design-doc changes) and update PLAN §7 Phase 1 status after the owner's OK.
- **Inputs / examples:** —
- **Acceptance:** Decision entry with one line per criterion, owner OK recorded, PLAN §7 updated.
- **Out of scope:** Code, reviews of diffs.
- **Depends on:** all PH1 cards accepted. **Parallel group:** PH1-H.
- **PLAN rules:** §7 Phase 1 exit, D-014, D-017.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Result (lead-architect, 2026-12-20)
- **Verdict: GO-with-conditions.** The decision record is D-022 in `docs/decisions.md`.
- Criteria:
  - (1) Caret tests: MET.
  - (2) Corpus fuzz: PARTIAL. The full unsampled run is pending.
  - (3) Perf: MET, with p95 at 0.67 ms and 1.24 ms.
  - (4) Guards: MET.
  - (5) Playground: NOT VERIFIED.
- Conditions:
  - C1: full unsampled corpus run. Owner: main session. Due before §7 is marked done.
  - C2: Playground end-to-end check. Owner: main session. Due early in Phase 2.
  - C3: first GitHub CI run. Owner: project owner (git), with fixes by build-ci/T2. Due early in Phase 2.
  - C4: spike re-runs on 22.3.3. Owner: project owner. Due before Phase 3.
- Owner OK: pending.
- PLAN §7: not updated yet. It changes after C1 passes and the owner gives the OK.

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

### Conditions status (main session, 2026-12-20)
- **C1 met.** The full unsampled corpus ran on net48: 10,234 system files and 20,330,360 GetCompletions calls with no failures. Max 27.1 ms, p99 1.15 ms, p95 0.68 ms (limit 50 ms). The repo scripts gave max 3.2 ms.
- **C3 met (local, D-023).** `eng/Build-Local.ps1 -Perf` passed:
  - Engine tests on net10.0 and net48, plain and incremental modes.
  - MSBuild of the full solution and the VSIX content check.
  - All net48 benchmark budgets.
- **C2 is open:** the Playground end-to-end check needs computer use when the owner's PC is free.
- **C4 is open:** owner re-runs on 22.3.3, before Phase 3.
- **C2 met (main session, 2026-12-20).** The Playground (Release, net48) with the IntelisTest fixture was driven by computer use. Every case was correct:
  - `WHERE c.` listed the 5 Customers columns with types.
  - `JOIN … ON` ranked the join condition `c.CustomerId = o.CustomerId` (FK_Orders_Customers) first.
  - `GROUP BY` ranked "All non-aggregated columns" first.
  - `FROM ord` listed dbo.Orders, then Sales.Orders, OrderLines, the view and the TVF.
  - `#tmp t.` listed Id int and Name nvarchar(20).
  - A new statement `SELECT c.` with no alias gave 0 items, which is correct.
  - The Log tab was empty.
  - Timings (n=12): GetCompletions p50 0.48 ms, but p95 91.6 ms. The high p95 is the first call (JIT and BuiltinCatalog load), and ApplyChange showed the same pattern.
  - Phase 3 follow-up: warm up the engine and catalog in the background when the package loads, so the first popup in SSMS is not slow.
  - The Playground shows results in a side list and has no commit UI, so commit and insert behaviour is covered by the caret tests and stays a Phase 3 item.
- **All D-022 conditions are now met except C4** (owner re-runs on 22.3.3, before Phase 3).
