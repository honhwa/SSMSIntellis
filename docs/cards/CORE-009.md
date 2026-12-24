# CORE-009  Cross-database names in Core (D-028)

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** hot path, P-14, P-07, P-09
- **Context (read only these):** `docs/design/phase4.md` §2 (Core part); `docs/design/matcher-ranker.md` §2–§4; `docs/design/scopes-symbols.md` (source resolution); `docs/design/test-kit.md`; D-028; files `src/SsmsIntelis.Core/Completion/CandidateProvider*.cs` (not `.Snippets.cs`), `Completion/MultiPartName.cs`, `Scopes/*`.
- **Task:** add `Core/Catalog/CatalogResolver.cs` per §2 and route **every** object resolution through it (sources, Member rules, InsertColumns and ExecArgs targets, JOIN ON, `*`/derived columns), so all `GetColumns/GetParameters/GetForeignKeys` calls use the owner catalog. Implement the new Member rules for other databases, gated by `options.CrossDatabase` and `catalog is ICrossDatabaseCatalog`. Add a `FakeCrossDbCatalog` (dictionary of named fake catalogs, records `TryGetDatabase` calls, can answer "not ready") to the test kit.
- **Inputs / examples:** the §2 owner case (all four carets) verbatim; plus: `FROM OtherDb..|` → OtherDb default-schema objects; `FROM OtherDb.dbo.T t JOIN dbo.U u ON |` → same-name PK items across databases, no FK items; `INSERT INTO OtherDb.dbo.T (|` → T's columns; `EXEC OtherDb.dbo.p |` → p's parameters; `FROM Srv.Db.dbo.T x WHERE x.|` → nothing (4 parts); database not ready → nothing and exactly one `TryGetDatabase` call per request; `CrossDatabase=false` → nothing and no call; a source alias or schema named like a database wins (rules 1–3); bracketed `[A.B]` and `[x]]y]` parts.
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Phase4/CrossDb/` ≥ 30 caret tests covering every example; all existing tests green; `dotnet test tests/SsmsIntelis.Core.Tests -c Release --artifacts-path artifacts/build/CORE-009` (net10.0 + net48). PERF-002 `GetCompletions` p95 on the 5k-line script unchanged within 5 % (run `tests/SsmsIntelis.Benchmarks` filter `*GetCompletions*` with the same artifacts path).
- **Out of scope:** loading other databases (HOST-003), analyzer changes, expanders.
- **Depends on:** CORE-008. **Parallel group:** G1 (with CORE-010, META-005, HOST-003). **Owns:** the files in Context, `Core/Catalog/CatalogResolver.cs`, `tests/SsmsIntelis.Core.Tests/Phase4/CrossDb/`, the test-kit fake.
- **PLAN rules:** §5.6 Cross-database, P-14, P-07, P-09, P-13, D-028, never throw (D-019.7).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
