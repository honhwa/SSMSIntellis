# TEST-001  TestKit: caret parser, CompletionAssert, InMemorySchemaCatalog, IntelisTest fixture

- **Agent / Tier:** test-writer / T2
- **Labels:** scaffolding
- **Context (read only these):** `docs/design/test-kit.md` (all); `docs/design/core-contracts.md` §3 (Catalog contracts, Completion types); project `tests/SsmsIntelis.TestKit/`.
- **Task:** Implement the TestKit per test-kit.md §2–§5: `CaretText`, `CompletionAssert` (all listed methods, the ErrorSink collector, the `INTELIS_TEST_INCREMENTAL` typing mode), `UseCultureAttribute`, `InMemorySchemaCatalog : ISchemaCatalog` (OrdinalIgnoreCase lookups; `TryGetObject(null, name)` tries DefaultSchema, then dbo; synonyms resolve to their target's columns), the fixture loader `Fixture.IntelisTest` / `Fixture.ScriptLocal` / `Fixture.Large(...)`, and write `Fixtures/IntelisTest.catalog.txt` with exactly the contents of test-kit.md §5. This is test infrastructure, so writing code here is in scope for test-writer.
- **Inputs / examples:** `CaretText.Parse("SELECT |")` → ("SELECT ", 7); `Parse("a | b ¦", '¦')` → ("a | b ", 6); two markers → ArgumentException. `Fixture.IntelisTest.TryGetObject(null, "orders", out o)` → dbo.Orders; `TryGetObject("sales", "ORDERS")` → Sales.Orders; `GetColumns(dbo.Cust)` = Customers' columns; `GetForeignKeys(dbo.Orders)` returns FK_Orders_Customers and FK_OrderLines_Orders; `Fixture.Large(10000, 10, 42)` builds deterministically (same names for the same seed).
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/TestKit/TestKitTests.cs` covering every example + a fixture sanity test (20 objects, 6 FKs, parameter counts as listed) green on net10.0 and net48. `CompletionAssert.Run` against the CORE-001 stubs reports the NotImplementedException as a test failure with a clear message.
- **Out of scope:** Completion tests themselves (TEST-003/004), production code.
- **Depends on:** CORE-001. **Parallel group:** PH1-C (folder `tests/SsmsIntelis.TestKit/`, `tests/.../TestKit/`).
- **PLAN rules:** P-13 (culture attribute), E5 (ErrorSink), §6 caret-marker specs.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
