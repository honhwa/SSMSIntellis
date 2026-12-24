# CORE-011  Expanders I: alias, column qualification, function parentheses, `*`

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** hot path, P-07, P-08, P-09, P-13
- **Context (read only these):** `docs/design/phase4.md` §1 (InsertPlan, options), §4 common rules + E1–E4; `docs/design/matcher-ranker.md` §3, §7; files `src/SsmsIntelis.Core/Completion/CandidateProvider*.cs` (not `.Snippets.cs`), `Completion/EnginePipeline.cs`, `Analysis/*` (only for the E4 `*` context).
- **Task:** implement E1–E4 in a new `Core/Expanders/` folder (`AliasGenerator`, `ColumnQualifier`, `FunctionParens`, `StarExpander`), called at item materialization for top-K items only. E4 adds the `*` context to the analyzer. Each option off → exactly today's output.
- **Inputs / examples:** every E1 example in §4; `FROM dbo.Orders o JOIN dbo.Orders |` → `Orders o1`; `FROM dbo.A a, dbo.B|` → `B b`; `FROM dbo.Ord| o` (alias already there) → no alias; `UPDATE dbo.T|` → no alias; `IncludeAs=true` → `Orders AS o`; `SELECT Id| FROM dbo.A a JOIN dbo.B b ON …` (Id in both) WhenAmbiguous → `a.Id`, Always → every column qualified, Never → `Id`; `GETD|` → `GETDATE()` caret before `)`; `CURRENT_TIMESTAMP` → no parens; `COUNT|(` → no parens; `SELECT *|` over `FROM dbo.A a JOIN dbo.B b` → `a.c1, a.c2, b.c1`; `SELECT a.*|` → `a.c1, a.c2`; `SELECT *|` over one table → bare names; `SELECT COUNT(*|)` → no item (P-08); `*` over a derived table with CASE (P-07) → the derived columns; unresolvable source → no item; item has `CommitTabOnly`.
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Phase4/Expanders1/` ≥ 50 caret tests (alias ≥ 20 incl. Turkish-I / ß names and every option, P-13); all existing tests green; materialization of 500 items with alias on ≤ +0.3 ms mean vs off (Benchmarks, net48). `dotnet test` with `--artifacts-path artifacts/build/CORE-011`.
- **Out of scope:** INSERT/EXEC/JOIN (CORE-012), snippets (CORE-013), Host/Vsix.
- **Depends on:** CORE-009, CORE-010. **Parallel group:** G2 (with SSMS-003, CORE-013). **Owns:** `Core/Expanders/` (E1–E4 files), files in Context, `tests/SsmsIntelis.Core.Tests/Phase4/Expanders1/`.
- **PLAN rules:** §1.2 (aliases, `*`, qualification, function parentheses rows), §5.5 Expanders, P-07, P-08, P-09, P-13.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
