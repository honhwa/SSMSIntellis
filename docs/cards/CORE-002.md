# CORE-002  Lexer with incremental relex

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/lexer.md` (all); `docs/design/core-contracts.md` §1 (rules E1–E5) and the Lexing part of §3; files under `src/SsmsIntelis.Core/Lexing/`.
- **Task:** Implement `TextWindow`, `Lexer.LexAll` and `Lexer.Relex` per lexer.md §1–§3, so that `DocumentState` works (full lex in the constructor and `Reset`, relex in `ApplyChange`). Zero allocations per token and per relex once arrays have grown.
- **Inputs / examples:** lexer.md §6 table. Incremental invariant: after any edit sequence the buffer equals `LexAll(newText)`.
- **Acceptance:**
  - TEST-002 tests green (`dotnet test SsmsIntelis.Engine.slnf --filter FullyQualifiedName~Lexing`, net10.0 and net48).
  - Add your own `Lexing/RelexEquivalenceTests.cs`: 2,000 seeded random edits (insert/delete/replace 1–20 chars, including quotes, `[`, `/*`, `*/`, `--`, newlines, `GO`) on a 300-line sample script; after each edit the buffer equals `LexAll` field for field.
  - Allocation test (net10.0): one-char insert in the middle of a 5,000-line text, measured after warm-up → 0 bytes allocated.
- **Out of scope:** StatementIndex, analyzer, benchmark project (PERF-001).
- **Depends on:** CORE-001. **Parallel group:** PH1-C (folder `src/SsmsIntelis.Core/Lexing/`, test file above).
- **PLAN rules:** §5.5 Lexer, P-01, P-02, P-13, E3, E4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
