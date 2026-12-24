# GATE-005  Phase 4 exit (expanders, snippets, cross-database)

- **Agent / Tier:** lead-architect / T3 (opus)
- **Labels:** gate
- **Context (read only these):** PLAN §7 Phase 4 row, §1 MVP rows; `docs/cards/GATE-004-RESULT.md` conditions; `artifacts/smoke/PH4-M1/…/results.md`, `artifacts/smoke/PH4-M2/…/results.md`; `artifacts/perf/PERF-004.md`; the main session's verdicts on all Phase 4 cards; the owner's dogfood notes.
- **Task:** write `docs/cards/GATE-005-RESULT.md` (GO / GO-with-conditions / NO-GO; per criterion MET / PARTIAL / NOT TESTED) and a Proposed D-0xx at its end.
- **Criteria:**
  1. Every §1 MVP row is done or explicitly deferred by a decision (list each row with its evidence: test folder, smoke step).
  2. Owner case (D-028) and `ENABLE/DISABLE TRIGGER` work in SSMS (PH4-M1).
  3. Expanders and snippets work in SSMS, one undo per expansion (PH4-M2).
  4. PERF-004 budgets PASS; in-SSMS Compute p95 ≤ 30 ms, n ≥ 100 on 100k.
  5. One week of owner dogfood on real work with no crash and no ERROR lines left unexplained.
  6. GATE-004 C3–C5, C9 closed; C1, C2, C6 still due before Phase 5.
- **Acceptance:** the result file; PLAN §7 Phase 4 updated after the owner's OK.
- **Depends on:** all Phase 4 cards, dogfood week. **Owns:** `docs/cards/GATE-005-RESULT.md`, PLAN §7.
- **PLAN rules:** §1, §7 Phase 4, P-14, P-19, P-27.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
