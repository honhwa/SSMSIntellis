# TEST-004  Context, scope and ranking caret tests (≥ 300)

- **Agent / Tier:** test-writer / T2
- **Labels:** —
- **Context (read only these):** `docs/design/test-kit.md` (all); `docs/design/context-analyzer.md` (all); `docs/design/scopes-symbols.md` §2–§5; `docs/design/matcher-ranker.md` §2–§7; folders `tests/SsmsIntelis.Core.Tests/Completion/Contexts/` and `tests/SsmsIntelis.Core.Tests/Analysis/`.
- **Task:** Write caret-marker tests that pin the analyzer contract and candidate selection. **≥ 300 caret tests** in total, in these files:
  1. `Analysis/ContextTableTests.cs`: every row of context-analyzer.md §9 as `ContextIs` + `Allows` (must include / must not include), plus Filter/ReplaceSpan checks where the row names them. Add 2 variants per row (different casing, extra whitespace/newlines, comments between tokens, bracketed names, `AS` aliases), so ≥ 180 tests.
  2. `Analysis/KeywordSetTests.cs`: each row of §8 → `Contains` of every listed keyword (one test per row, the keywords as one InlineData).
  3. `Contexts/ObjectRefTests.cs`, `ColumnRefTests.cs`, `MemberTests.cs`, `ExecTests.cs`, `InsertTests.cs`, `DataTypeTests.cs`, `VariableTests.cs`, `JoinOnTests.cs`, `GroupByTests.cs`: candidate content with the IntelisTest fixture (Contains / DoesNotContain), at least 10 per file. Cover CTEs, temp tables, table variables, synonyms (`dbo.Cust` columns), views, TVF columns (`dbo.fnOrdersByCustomer(1) f` → `f.|` Contains OrderDate), the OUTPUT clause (`inserted.|`), MERGE source/target, `TOP (`, ORDER BY with aliases, and the ON-visibility rule (`FROM a JOIN b ON | JOIN c` doesn't offer c's alias).
  4. `Contexts/RankingTests.cs` (≥ 25): order rules from matcher-ranker.md §6, e.g. `SELECT * FROM Ord|` → Order(`Orders` with Detail dbo, `Orders` with Detail Sales) and ItemInsertText for the Sales one = `Sales.Orders` (default-schema bonus); `WITH Ord AS (SELECT 1 x) SELECT * FROM Ord|` → First `Ord` (Kind Cte); `SELECT * FROM |` → Order(Categories, vCustomerOrders) (tables before views); `SELECT O| FROM dbo.Orders` → First `OrderId` (shorter within the same match kind; columns before OBJECT_ID); `SELECT * FROM tc|` → Contains TBL_Contact (CamelHump); `EXEC u|` → First `uspAddOrder` (shorter than uspGetOrders); non-ranked mode (`options.Ranked = false`) strictly alphabetical.
  5. `Contexts/ScriptLocalTests.cs` (≥ 20): `Fixture.ScriptLocal` → keywords, built-ins, variables, temp tables, CTEs and derived columns still work; catalog objects don't appear; never an error.
  6. `Contexts/InsertTextTests.cs` (≥ 10): bracketing rules (§7): reserved names, names with spaces/`]` (use a temp table `#t ([a b] int, [x]]y] int)`), `FilterIsBracketed`, keywords upper-cased, variables keep `@`.
- **Inputs / examples:** As listed. Expected values only from the design docs and the fixture. Anything undetermined → `NEEDS-SPEC`, not a guess.
- **Acceptance:** ≥ 300 caret tests, compiling. Report the counts per file, the failing count (expected until CORE-005/006/007) and NEEDS-SPEC items.
- **Out of scope:** Pitfall tests (TEST-003), production code.
- **Depends on:** TEST-001. **Parallel group:** PH1-E (folders `tests/.../Completion/Contexts/`, `tests/.../Analysis/`).
- **PLAN rules:** §5.5 ContextAnalyzer/ScopeBuilder/Ranker, §1.1 context-dependent ordering, P-04…P-09, P-14.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
