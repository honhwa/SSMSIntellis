# PERF-002  Phase 1 exit perf: analyze + rank benchmarks, allocation audit

- **Agent / Tier:** perf / T2
- **Labels:** hot-path
- **Context (read only these):** PLAN.md §4, §7 Phase 1 exit; `docs/decisions.md` D-019.6; `docs/design/matcher-ranker.md` §8; `docs/design/builtin-catalog.md` §2 (load budget); `tests/SsmsIntelis.Benchmarks/` (from PERF-001).
- **Task:** Add benchmarks on `Data/script5k.sql` with the IntelisTest fixture and with `Fixture.Large(10000, 10, 1)`: `Locate_5k`, `Analyze_5k` (200 seeded carets, one per invocation; report the distribution), `ScriptSymbols_5k_End`, `Complete_5k_Fixture`, `Complete_5k_Large`, `Match_10kObjects`, `BuiltinCatalog_Load`. Compute **p95 over the 200 caret positions** for `Analyze+Complete` (BenchmarkDotNet per-op stats plus a small custom percentile harness in `--latency` mode). Extend `budgets.json`: Complete p95 ≤ 5 ms (net48, PLAN §7), Match_10kObjects mean ≤ 1 ms with 0 B in the match loop, BuiltinCatalog_Load ≤ 40 ms. Audit allocations with the MemoryDiagnoser and report the top 5 allocation sites.
- **Inputs / examples:** As above. Measured on the dev box: record the CPU model, OS and runtime versions.
- **Acceptance:** `artifacts/perf/PERF-002.md` with results for net48 and net10.0 and a PASS/FAIL line per budget; `--check` passes on net48, or the report lists each miss with its hot spot for a follow-up core-engine card.
- **Out of scope:** Fixing engine code (separate cards), the CI regression gate on Windows (Phase 2/5).
- **Depends on:** CORE-007, PERF-001. **Parallel group:** PH1-H (folder `tests/SsmsIntelis.Benchmarks/`, `artifacts/perf/`).
- **PLAN rules:** §4 budgets, §7 Phase 1 exit "analyze+rank < 5 ms p95 on a 5k-line script", E4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
