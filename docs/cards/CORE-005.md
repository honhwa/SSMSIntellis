# CORE-005  ContextAnalyzer (forward clause scan)

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/context-analyzer.md` (all); `docs/design/core-contracts.md` §1 and the Completion types; `docs/design/statement-locator.md` §4–§5 (LocateForCaret, TokenCursor); `docs/decisions.md` D-019.4; folder `src/SsmsIntelis.Core/Analysis/`.
- **Task:** Implement `ContextAnalyzer.Analyze(DocumentState, caret)` per context-analyzer.md §1–§8 (caret classification, current word, qualifier, frame stack, clause transitions, rules R0–R13, Allowed sets, keyword sets) and wire `CompletionEngine.Analyze` to it. Unknown constructs are skipped with balanced parens (P-03), never by recognizing a function's grammar. Allocations are bounded by the statement (frame stack pooled or a small array); no per-token allocation.
- **Inputs / examples:** context-analyzer.md §9 and the TEST-004 files `Analysis/ContextTableTests.cs` and `Analysis/KeywordSetTests.cs` (they are the acceptance oracle; if a test contradicts the design doc, report it, don't change the test).
- **Acceptance:**
  - All tests under `tests/SsmsIntelis.Core.Tests/Analysis/` green (net10.0 + net48), and the context assertions (ContextIs/Allows) in TEST-003 green.
  - Analyze on the PERF-001 `script5k.sql` at 200 seeded caret positions: no ErrorSink report; max analyze time < 1 ms on net10.0 (simple Stopwatch test, `[Trait("Category","Perf")]`, skipped unless `INTELIS_PERF_ASSERT=1`).
- **Out of scope:** Candidate generation and ranking (CORE-007), scope building (CORE-006).
- **Depends on:** CORE-004 (and TEST-004 written; may start before it lands). **Parallel group:** PH1-F (folder `src/SsmsIntelis.Core/Analysis/`).
- **PLAN rules:** §5.5 ContextAnalyzer, P-01, P-02, P-03, P-05, P-08, P-12, P-14, E4, E5.
- **Report:** ≤ 150 words: status, files changed, results, open questions
- **Note (2026-12-20, D-020):** read `context-analyzer.md` §10 first. Changed rules: `SELECT 'a'|` → None (§2); `DECLARE @x |` Allowed adds TableTypes (R6/§7); `TOP (` reduced Allowed set (§7); per-clause operand keyword sets for WHERE/ON/HAVING (§8). Some TEST-004 rows are being updated for this; if a test still contradicts §10, report it.

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
