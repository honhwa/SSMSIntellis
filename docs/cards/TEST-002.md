# TEST-002  Lexer tests (token rules, keywords, incremental)

- **Agent / Tier:** test-writer / T2
- **Labels:** —
- **Context (read only these):** `docs/design/lexer.md` (all); `docs/design/core-contracts.md` §3 Lexing types; folder `tests/SsmsIntelis.Core.Tests/Lexing/`.
- **Task:** Write xUnit tests for the lexer from lexer.md: every row of the §6 table; one test per row of the §2 token table (positive case + an `Unterminated` case where applicable); `PrecededByNewline` rules; GO-line rules (`GO`, `go 3`, `GO -- c`, `  GO`, `GO;` → not a separator, `SELECT GO`, `GO x` → not a separator); sqlcmd command only at line start; keyword flags (`Reserved` for SELECT, not for APPLY); P-13 culture (`tr-TR`, `de-DE`) for `select`/`insert`/`identity`; and incremental cases: for 30 hand-picked edits (typing a closing `'`, deleting `*/`, inserting `[`, joining two words by deleting a space, splitting a word, inserting a newline before `GO`, editing inside a nested comment, appending at EOF, editing at offset 0, replacing everything), assert `Relex` result buffer == `LexAll(newText)`, plus `RelexResult.FirstChangedIndex` ≤ the index of the first token whose span is affected.
- **Inputs / examples:** lexer.md §6. Helper: `TokenAssert.Tokens(string text, params (TokenKind kind, string text, TokenFlags flags)[] expected)` in `Lexing/TokenAssert.cs` (create it; test-only).
- **Acceptance:** ≥ 80 test cases. They compile against CORE-001 and fail with NotImplementedException until CORE-002 lands. Report the count per area. If a case isn't determined by lexer.md, list it as `NEEDS-SPEC`.
- **Out of scope:** Production code; RelexEquivalence fuzz (CORE-002 owns it).
- **Depends on:** CORE-001. **Parallel group:** PH1-C (folder `tests/SsmsIntelis.Core.Tests/Lexing/`, except `KeywordTableTests.cs` and `RelexEquivalenceTests.cs`, owned by CORE-001/CORE-002).
- **PLAN rules:** P-01, P-02, P-13, §5.5 Lexer.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
