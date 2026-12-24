# TEST-005  Corpus and truncation fuzz (+ local system-module dump)

- **Agent / Tier:** test-writer / T2
- **Labels:** —
- **Context (read only these):** PLAN.md §6 (`SsmsIntelis.Corpus` line), §2 P-03; `docs/decisions.md` D-019.7/8; `docs/design/test-kit.md` §1, §3; `docs/design/core-contracts.md` (DocumentState, CompletionEngine, TextChange).
- **Task:**
  1. Project `tests/SsmsIntelis.Corpus/` (xunit; net10.0 everywhere plus net48 on Windows; refs Core + TestKit). Add to the sln and the Engine filter.
  2. `Scripts/*.sql`: **≥ 40 handwritten scripts** (your own text, no copied third-party code), 30–300 lines each, covering: procs with TRY/CATCH and transactions, MERGE with OUTPUT, recursive CTEs, PIVOT/UNPIVOT, window functions with frames, JSON (OPENJSON WITH, JSON_OBJECT), dynamic SQL, cursors, temp tables + table variables, triggers, functions (scalar, inline, multi-statement), views, sqlcmd (`:setvar`, `$(x)`), `GO n`, nested comments, strings with `''` and `N''`, bracketed and quoted identifiers, `IS DISTINCT FROM`, `GENERATE_SERIES`, `STRING_SPLIT`, `TRIM(… FROM …)`, intentionally broken/truncated statements.
  3. `tools/CorpusDump/Export-SystemModules.ps1` (PowerShell 5.1, `System.Data.SqlClient`, Integrated Security only): exports `OBJECT_SCHEMA_NAME(object_id) + '.' + OBJECT_NAME(object_id)` and `definition` from `sys.all_sql_modules` in master and msdb on `localhost` and `localhost\SQL2025` to `artifacts/corpus/<server>/<db>/<schema>.<name>.sql` (gitignored, never committed, D-019.8). Run it once and report the file count.
  4. Tests:
     - `TruncationFuzzTests`: for every script (repo `Scripts/` + `artifacts/corpus/**` if present), for every token boundary (each token's Start and End) and every 7th character offset: `GetCompletions` with the IntelisTest fixture must report **no ErrorSink error**. Collect timings per call. Fail if any call > 50 ms. Print max, p99 and p95 per corpus. With `INTELIS_PERF_ASSERT=1`, also fail if p99 > 10 ms.
     - `TypingEquivalenceTests`: for every repo script, type it char by char through `ApplyChange` (plus 200 seeded random deletes/inserts per script) and, every 50 edits, assert the tokens equal `LexAll` and `GetCompletions` at the end of the text doesn't error.
     - The system-module corpus runs only when the folder exists (test skipped otherwise, with a message), so Linux CI uses only the repo scripts.
- **Inputs / examples:** see above.
- **Acceptance:** Project builds. The tests run (they fail until CORE-007 lands; report the current state). Dump script run: count of files per server/db. ≥ 40 scripts committed.
- **Out of scope:** Production code; perf benchmarks (PERF).
- **Depends on:** TEST-001 (CORE-002 for meaningful typing results). **Parallel group:** PH1-F (folders `tests/SsmsIntelis.Corpus/`, `tools/CorpusDump/`).
- **PLAN rules:** P-03 (corpus truncation), §7 Phase 1 exit (corpus fuzz clean), E5, D-019.8.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **Resolved (main session, 2026-12-20):** (1) The 50 ms limit covers the `GetCompletions` call only. The document lex is incremental in real use and has its own budget (PERF-001). (2) Keep the sampled defaults (200 files, 300 offsets, 25 typing files) for CI. Run the full system corpus with `INTELIS_CORPUS_MAX_FILES=0` and `INTELIS_CORPUS_MAX_OFFSETS=0` before the GATE-002 sign-off.
