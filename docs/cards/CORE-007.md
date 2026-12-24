# CORE-007  CandidateProvider, Ranker and CompletionEngine wiring

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/matcher-ranker.md` (all); `docs/design/core-contracts.md` §1, §3 (Completion), §4 (pipeline); `docs/design/scopes-symbols.md` §1 (types only); `docs/design/context-analyzer.md` §7 (Allowed sets); folder `src/SsmsIntelis.Core/Completion/`.
- **Task:** Implement `CandidateProvider` (all sources in §2, member resolution, columns with correlation bonus and dedupe, insert columns, parameters, JoinConditions from FKs, GroupByAll with aggregate detection from BuiltinCatalog), `Ranker` (weights §6, Matcher + TopK, ranked and non-ranked modes, deterministic order), result materialization (§7 InsertText/bracketing, Detail), and `CompletionEngine.GetCompletions` end to end, incl. script-local mode (`catalog == null`). No CompletionItem before top-K; no LINQ in the candidate loop.
- **Inputs / examples:** TEST-003 and TEST-004 (the acceptance oracle; report contradictions with the docs instead of editing tests).
- **Acceptance:**
  - `dotnet test SsmsIntelis.Engine.slnf -c Release` green on net10.0 and net48, in both run modes (`INTELIS_TEST_INCREMENTAL` unset and `=1`), including all TEST-003/TEST-004/TEST-005 tests.
  - Allocation test (net10.0): `GetCompletions` with `Fixture.Large(10000, 10, 1)` and filter `Cus` allocates < 64 KB per call after warm-up (the result items and per-request state only).
- **Out of scope:** Expanders, snippets, aliases-on-insert, `*` expansion (Phase 4); metadata loading (Phase 2).
- **Depends on:** CORE-003, CORE-005, CORE-006, CAT-003, TEST-003, TEST-004. **Parallel group:** PH1-G (folder `src/SsmsIntelis.Core/Completion/`).
- **PLAN rules:** §5.5 CandidateProvider/Matcher/Ranker, §1.1 ordering, P-04, P-07, P-09, P-10, P-13, P-14, P-19 (no I/O), E3–E7.
- **Report:** ≤ 150 words: status, files changed, results, open questions
- **Note (2026-12-20, D-020):** read `matcher-ranker.md` §9 first. In particular: built-in functions with SINCE `?` (`SinceMajor == 0`) are **shown**; do not filter by SinceMajor. JoinConditions orientation + self-join (§4); P-09 Detail order (§3); ORDER BY select aliases (§3); GroupByAll skips windowed calls/subqueries and is hidden when empty (§5); `sys.`/`INFORMATION_SCHEMA.` via BuiltinCatalog (§2 rule 3); exec parameter Detail (§2); pass the §6 tie-break comparer to both the `TopK` constructor and `DrainSorted` (§1). Context: also read `matcher-ranker.md` §9 and `test-kit.md` §7.

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **Note (main session, 2026-12-20):** EXEC object lists must include extended procedures (type `X`) as well as procedures (`P`). In BuiltinCatalog.txt `sys.sp_executesql` is `X`; `MemberTests` asserts it after `EXEC sys.`.
- **Note (main session, 2026-12-20, from CORE-006):** For `SELECT * INTO #t FROM <catalog table>`, ScriptSymbols emits `ColumnSymbol("*")` with `DeferredTable` set and `DeferredColumn="*"`. CORE-007 must expand it to the table's columns from the catalog. UNION terms after the first are sibling blocks with `Parent = null`. INSERT ... OUTPUT adds the pseudo sources `inserted`/`deleted` at the end of `Sources`.
- **Note (main session, 2026-12-20, from CORE-005):** (a) `SET |` options (NOCOUNT, XACT_ABORT, ANSI_NULLS, QUOTED_IDENTIFIER, LANGUAGE, DATEFIRST, DATEFORMAT, LOCK_TIMEOUT, ...) are not T-SQL keywords, so do not add them to the Keyword enum. CORE-007 adds them as name-based Keyword-kind items from a static list when the context is the SET statement. (b) In the Member context Allowed has no Schemas/Databases, so CORE-007 handles `db.|` (schemas of db) itself. (c) `DELETE |` and `INSERT |` return ObjectRef plus Keywords (FROM/TOP, INTO). `EXEC p @a = 1 |` returns Keyword {OUTPUT, OUT} with Clause=ExecArgs.
