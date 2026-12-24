# PERF-004  Phase 4 benchmarks and budgets

- **Agent / Tier:** perf / T2 (sonnet)
- **Labels:** perf, hot path, P-19
- **Context (read only these):** PLAN §4 budgets, P-19; `docs/design/phase4.md` §2, §4, §5; `artifacts/perf/PERF-003.md` (format); `tests/SsmsIntelis.Benchmarks/`.
- **Task:** add BenchmarkDotNet suites (net48) and write `artifacts/perf/PERF-004.md`. Budgets (binding): `GetCompletions` 5k-line script with 1,000 snippets loaded p95 ≤ +0.5 ms vs none; materialize 500 items with all expanders on ≤ +0.5 ms mean vs off; `*` and INSERT expansion over a 1,000-column table ≤ 2 ms; member completion on a referenced 100k-column catalog through `CrossDatabaseCatalog` p95 ≤ 5 ms; `TryGetDatabase` ready path 0 B; `SnippetCatalog.Parse` 1,000 snippets ≤ 20 ms; `Refilter` 10k items unchanged (HOST-001 budget). Allocation per keystroke on the typing path does not grow vs PERF-003 baseline by more than 10 %.
- **Inputs / examples:** reuse the 100k synthetic catalog and the 5k-line script; a generated 1,000-snippet JSON under `tests/SsmsIntelis.Benchmarks/Data/`.
- **Acceptance:** report table with each budget PASS/FAIL and the numbers; FAILs become findings for the owning card (no production fixes here). `dotnet run -c Release --project tests/SsmsIntelis.Benchmarks --artifacts-path artifacts/build/PERF-004 -- --filter *Phase4*`.
- **Out of scope:** production code changes.
- **Depends on:** CORE-012, CORE-013, HOST-003, HOST-004. **Parallel group:** G4 (with SSMS-004, TEST-006). **Owns:** `tests/SsmsIntelis.Benchmarks/Phase4/`, `tests/SsmsIntelis.Benchmarks/Data/`, `artifacts/perf/PERF-004.md`.
- **PLAN rules:** §4, P-19, §5.5 hot-path rules.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
