# PERF-001  Benchmarks project, 5k-line script generator, lexer benchmarks

- **Agent / Tier:** perf / T2
- **Labels:** hot-path
- **Context (read only these):** PLAN.md §4 (budgets), §6 (`SsmsIntelis.Benchmarks`); `docs/decisions.md` D-019.6 (net48 is the measured runtime); `docs/design/lexer.md` §3 (relex cost target); `docs/design/test-kit.md` §5 (`Fixture.Large`).
- **Task:**
  1. `tests/SsmsIntelis.Benchmarks/` (console, `net48;net10.0`, BenchmarkDotNet latest stable pinned in `eng/Versions.props`, refs Core + TestKit). Add to `SsmsIntelis.sln` and the Engine filter (it must build on Linux for net10.0).
  2. `ScriptGenerator.Generate(int lines, int seed)`: a deterministic realistic T-SQL script: ~40% SELECTs with 2–5 joins, subqueries, CTEs, window functions; DECLAREs; temp tables (CREATE/SELECT INTO/ALTER); procs with headers; MERGE/UPDATE/DELETE; comments (line, nested block); strings with `''`; `GO` every ~150 lines; sqlcmd `:setvar`/`$(x)`. Commit a generated `Data/script5k.sql` (seed 1) so other tools share the same input.
  3. Benchmarks now: `Lex_Full_5k`, `Relex_OneChar_Middle_5k` (insert + delete cycle), `Relex_TypeWord_5k` (type 8 chars), `Relex_CloseComment_5k` (worst case: insert `*/` that changes the rest). `[MemoryDiagnoser]`, columns Mean, P95, Allocated.
  4. `tests/SsmsIntelis.Benchmarks/budgets.json`: `{ "Relex_OneChar_Middle_5k": { "meanUs": 50, "allocatedBytes": 0 }, "Lex_Full_5k": { "meanMs": 8 } }`, plus a `--check` mode that runs in-process (short job) and exits 1 if a net48 result exceeds its budget by more than 15%.
- **Acceptance:** `dotnet run -c Release --project tests/SsmsIntelis.Benchmarks -f net48 -- --filter *Lex*` runs. Results table (net48 and net10.0) in the report and in `artifacts/perf/PERF-001.md`. Budgets met on net48, or the report names the gap and the hot spot (allocation or CPU profile) for core-engine.
- **Out of scope:** Analyzer/completion benchmarks (PERF-002), optimizing engine code yourself (report findings; core-engine fixes).
- **Depends on:** CORE-002, TEST-001. **Parallel group:** PH1-E (folder `tests/SsmsIntelis.Benchmarks/`).
- **PLAN rules:** §4 budgets, §5.5 Lexer incremental cost, E4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
