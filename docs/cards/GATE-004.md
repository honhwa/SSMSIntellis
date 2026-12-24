# GATE-004  Phase 3 exit (SSMS MVP)

- **Agent / Tier:** lead-architect / T3
- **Context (read only these):** PLAN §7 Phase 3 row; D-022 C4, D-025 C1/C3, D-026; `artifacts/smoke/PH3-M1/local-22.10/results.md`, `artifacts/smoke/PH3-M2/local-22.10/results.md`; the main session's verdicts on BUILD-005, HOST-001, HOST-002, SSMS-001, SSMS-002.
- **Task:** judge the criteria below, write D-0xx (GO / GO-with-conditions / NO-GO, per criterion MET / PARTIAL / NOT TESTED), and list follow-up cards. After the owner's OK, update PLAN §7 Phase 3.
- **Criteria:**
  1. Daily-usable completion for objects, columns, keywords and variables: M2 steps 1–2 and 5.
  2. In-SSMS p95 ≤ 30 ms, n ≥ 100, on `IntelisMeta_100k` (M2 step 8).
  3. No native double popup (M1 steps 2–3) and error squiggles still work (M1 step 4).
  4. Passthrough when off (P-22, M2 step 6). Refresh command works (M2 step 5).
  5. Connection guards F2/F3/F4 (M2 steps 2–4).
  6. Guards: VSIX content check green, Host has no VS refs, 0 SsmsIntelis ActivityLog errors in M1/M2.
  7. Carry-over conditions: D-025 C1 (SQL2025 Aw check) and C3 (run with SQL tests off) closed.
  8. 22.3.3: the owner's re-run of M2 on the 22.3.3 VM (D-022 C4, D-026.7). If it is not done, the result is GO-with-condition due before Phase 5.
- **Acceptance:** a decision entry with one line per criterion, owner OK recorded, PLAN §7 updated only after the OK.
- **Computer-use smoke:** none (it uses M1/M2 evidence).
- **Depends on:** all Phase 3 cards. **Owns:** `docs/decisions.md`, PLAN §7.
- **PLAN rules:** §7 Phase 3 exit, P-22, P-24, P-25, §4 budgets.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
