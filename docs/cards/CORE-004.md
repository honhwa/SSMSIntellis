# CORE-004  StatementLocator, StatementIndex and TokenCursor

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/statement-locator.md` (all); `docs/design/core-contracts.md` §1 and the Lexing types; folders `src/SsmsIntelis.Core/Statements/`, `src/SsmsIntelis.Core/Completion/DocumentState.cs` (wiring only).
- **Task:** Implement `StatementKind`, `StatementInfo`, `StatementIndex` (lazy, incremental invalidation via `RelexResult`), `LocateForCaret`, `GetBatch`, `ForEachStatement`, and the shared `TokenCursor` helper (§5, incl. `SkipBalancedParens`, `TryReadMultiPartName`, `TryReadAlias`). Wire `DocumentState` to own the index and call `Invalidate` after each relex.
- **Inputs / examples:** statement-locator.md §6 table; caret rules §4.
- **Acceptance:**
  - `tests/SsmsIntelis.Core.Tests/Statements/StatementIndexTests.cs` (write it: every §6 row, the §4 caret cases, batches with `GO 2`, 10 TokenCursor cases incl. `[a]]b].dbo..x`, `a.b.` with a trailing dot, unbalanced parens) green on net10.0 and net48.
  - Incremental test: after random edits (seeded, 500 edits on a 300-line script), the lazily maintained index equals a freshly built index for every statement.
  - Locating the caret statement in a 5,000-line script after a one-char edit: no allocation beyond the boundary list growth (net10.0 allocation test).
- **Out of scope:** Clause analysis (CORE-005), scopes (CORE-006).
- **Depends on:** CORE-002. **Parallel group:** PH1-E (folder `src/SsmsIntelis.Core/Statements/`, `tests/.../Statements/`, `DocumentState.cs`).
- **PLAN rules:** §5.5 StatementLocator, P-03 (skip unknown constructs by balanced parens), E4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
