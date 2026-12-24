# META-005  Trigger names: loader, snapshot, disk cache, change stamp

- **Agent / Tier:** metadata / T2 (sonnet)
- **Labels:** metadata, P-16, P-17
- **Context (read only these):** `docs/design/phase4.md` §3 (loader part); PLAN §5.6; files `src/SsmsIntelis.Metadata/Loading/{MetadataQueryBuilder,MetadataLoader}.cs`, `Snapshot/*`, `Cache/DiskCache.cs`, `Service/DdlDetector.cs` (read only, report gaps); `tests/SsmsIntelis.Metadata.Tests/Sql/setup-testdbs.sql` (read only).
- **Task:** add the optional `triggers` result set (§3 query, P-16: a failure drops only this set), map rows to `CatalogObject` kind Trigger with `ParentName`, store `ParentName` in the snapshot string pool, bump the disk-cache format version (old files discarded), add `TR` to the change-stamp object types. `TryGetObject` never returns a Trigger. If `DdlDetector` does not flag `CREATE/ALTER/DROP/ENABLE/DISABLE TRIGGER`, report it (do not edit Service/, HOST-003 owns it this round).
- **Inputs / examples:** fake reader rows `(101, 'dbo', 'trg_A', 'dbo.T')` and `(102, '', 'ddl_B', 'DATABASE')` → two Trigger objects, schemas `dbo` / ``; cache write → read round-trip keeps both with ParentName; an old-version cache file → discarded, no exception; `triggers` set failing → snapshot still built, other sets intact.
- **Acceptance:** unit tests in `tests/SsmsIntelis.Metadata.Tests/Triggers/` (≥ 10) green without SQL; SQL-gated test (skipped without the env var, like the existing 7): on `IntelisMeta_Aw` after `CREATE TABLE dbo.TrgT(x int); CREATE TRIGGER dbo.trg_T ON dbo.TrgT AFTER INSERT AS RETURN;` the snapshot holds `trg_T` with ParentName `dbo.TrgT`; the test drops both. PERF-003 budgets for 100k unchanged (build ≤ 250 ms, ≤ 80 MB, cache read ≤ 150 ms). `dotnet test tests/SsmsIntelis.Metadata.Tests -c Release --artifacts-path artifacts/build/META-005`.
- **Out of scope:** Core analyzer/candidates, Service/ changes, index names.
- **Depends on:** CORE-008. **Parallel group:** G1 (with CORE-009, CORE-010, HOST-003). **Owns:** `src/SsmsIntelis.Metadata/{Loading,Snapshot,Cache}/`, `tests/SsmsIntelis.Metadata.Tests/Triggers/`.
- **PLAN rules:** §5.6, P-16, P-17, P-19, reference policy (SqlClient only in Metadata).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
