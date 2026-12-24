# CORE-001  Core contracts, text primitives and stub facade

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path (types used on the hot path)
- **Context (read only these):** `docs/design/core-contracts.md` (all); `docs/design/lexer.md` §4 (Keyword enum list) and §5 (TokenBuffer); `src/SsmsIntelis.Core/` as scaffolded by BUILD-004.
- **Task:** Implement every public type in core-contracts.md §3 with the exact signatures. Fully implement the small ones: `TextSpan`, `StringTextSource`, `TextChange`, `CharFold`, `Token`, the enums, the `Keyword` enum (full list, alphabetical) and `KeywordTable` (static hash table per lexer.md §4), `TokenBuffer` (pooled, incl. internal `Clear/Add/Splice`), `TokenText`, `MultiPartName`, `CompletionContext` (internal constructor plus a builder used by the analyzer), `CompletionItem`, `CompletionResult`, `CompletionOptions`, the catalog structs/interfaces, `BuiltinFunction`/`BuiltinType`. Stub with `throw new NotImplementedException()`: `Lexer.LexAll/Relex`, `BuiltinCatalog` members, the internal pipeline stages. `DocumentState` calls `Lexer` (so it throws until CORE-002). `CompletionEngine.Analyze/GetCompletions` implement rule E5 now (try/catch → Empty/None + ErrorSink).
- **Inputs / examples:** `KeywordTable.TryGet("select")` → SELECT; `TryGet("SeLeCt")` → SELECT; `TryGet("go")` → false; `TryGet("Straße")` → false; `IsReserved(Keyword.SELECT)` → true, `IsReserved(Keyword.APPLY)` → false; `TokenText.GetIdentifierName` on `[a]]b]` → `a]b`, on `"x""y"` → `x"y`; `MultiPartName(["My]Db","dbo"]).ToString()` → `[My]]Db].dbo`; `Marshal.SizeOf<Token>()` (or `Unsafe.SizeOf`) = 12.
- **Acceptance:** Build green with no warnings (analyzers on). New unit tests in `tests/SsmsIntelis.Core.Tests/Lexing/KeywordTableTests.cs` and `tests/.../Completion/ContractsTests.cs` covering the examples, including KeywordTable under `tr-TR` and an allocation check (`GC.GetAllocatedBytesForCurrentThread` delta 0 over 10,000 `TryGet` calls, net10.0 only). `CompletionEngine.GetCompletions` on any input returns Empty and reports `NotImplementedException` to the ErrorSink (test).
- **Out of scope:** Lexer logic, analyzer, scopes, matcher, catalog reader.
- **Depends on:** BUILD-004. **Parallel group:** PH1-B (folders `src/SsmsIntelis.Core/{Text,Lexing(types only),Catalog(contracts only),Completion}`; tests listed above).
- **PLAN rules:** §5.5, P-13, E1–E7 (core-contracts §1).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
