# CORE-006  ScopeBuilder and ScriptSymbols

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/scopes-symbols.md` (all); `docs/design/statement-locator.md` §5 (TokenCursor); `docs/design/core-contracts.md` §1; folder `src/SsmsIntelis.Core/Scopes/`.
- **Task:** Implement `StatementScope.Build` (query blocks, sources incl. derived/VALUES/CTE/OPENJSON/STRING_SPLIT/GENERATE_SERIES/PIVOT/UNPIVOT, DML targets, OUTPUT pseudo-sources, correlation, ON visibility, select items with type inference) and `ScriptSymbols.Build` (variables per batch, module parameters, temp tables across batches with ALTER/DROP, SELECT INTO), plus the `DocumentState` cache keyed by `(Version, batch, caret statement)`.
- **Inputs / examples:** scopes-symbols.md §5 tables (both).
- **Acceptance:**
  - `tests/SsmsIntelis.Core.Tests/Scopes/StatementScopeTests.cs` and `ScriptSymbolsTests.cs` (write them: every §5 row + 15 robustness cases with truncated or garbled statements, e.g. `SELECT * FROM (SELECT`, `FROM t AS`, `WITH c AS (`, `PIVOT (`) green on net10.0 and net48. The builder never throws.
  - `ScriptSymbols.Build` on `script5k.sql` with the caret at the end: < 2 ms on net10.0 (perf-trait test as in CORE-005).
- **Out of scope:** Candidate generation (CORE-007), catalog lookups (sources keep names; resolution happens in CORE-007).
- **Depends on:** CORE-004. **Parallel group:** PH1-F (folder `src/SsmsIntelis.Core/Scopes/`, `tests/.../Scopes/`).
- **PLAN rules:** §5.5 ScopeBuilder/ScriptSymbols, P-04, P-05, P-06, P-07, P-11, E4, E5.
- **Report:** ≤ 150 words: status, files changed, results, open questions
- **Note (2026-12-20, D-020):** read `scopes-symbols.md` §6. TypeName is normalized to lower-case catalog format for built-in types (`bigint`, `nvarchar(max)`, `decimal(10,2)`; §4 "Type-name format"), and `SelectItem` gains `LastToken` (end of the expression, before the alias). Add the two new §5 ScriptSymbols rows to your tests.

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
