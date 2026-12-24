# META-003  Loader: one round trip per database, feature detection, connection filters

- **Agent / Tier:** metadata / T2
- **Labels:** sql, P-16
- **Context (read only these):** PLAN §5.6 (loader list, server level, P-16 line), §5.1 SqlClient bullet, P-16, P-18, P-19; D-013, D-024; META-001 public API (`SnapshotBuilder`); `tests/SsmsIntelis.Metadata.Tests/Sql/` (README, expected-counts.tsv).
- **Task:** everything under `src/SsmsIntelis.Metadata/Loading/` (the only folder allowed to use `Microsoft.Data.SqlClient`).
  - `ServerInfoProbe`: once per connection, reads `SERVERPROPERTY('ProductMajorVersion')`, `EngineEdition` (5 = Azure SQL DB, 8 = MI), `DATABASEPROPERTYEX(DB_NAME(),'Updateability')`; feature-detects `sys.columns` columns `is_hidden`, `generated_always_type`, `graph_type` via `COL_LENGTH('sys.columns', …)`. Result cached per server.
  - `MetadataQueryBuilder`: builds the single batch from the probe (missing feature → literal `0`/NULL column, never a reference to a missing column). Prefix `SET NOCOUNT ON; SET LOCK_TIMEOUT 2000; SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;`. Result sets in PLAN §5.6 order 1–5 (6 is v1.x, not loaded) + `sys.databases` (name, state_desc, `HAS_DBACCESS(name)`) + the change stamp `MAX(modify_date), COUNT(*)` from `sys.objects` and the `sys.columns` count. Only user objects (`is_ms_shipped = 0`). No `sys.sysservers`, no instance DMVs, no writes, no temp tables. Linked servers: not loaded (P-18; v1.x).
  - `MetadataLoader.LoadAsync(DbConnection, CancellationToken) → LoadResult { SchemaSnapshot Snapshot; LoadStatus Status (Complete | Partial | Failed); string ErrorOrNull }`: CommandTimeout 30 s, cancellable. Required sets (schemas, objects, columns) failing → `Failed`; an optional set (parameters, FKs, databases) failing → logged, `Partial`, snapshot still built. Maps `sys.types` to D-020 type names, flags to `ColumnFlags` (PrimaryKey from index columns, RowVersion from `timestamp` type, GraphInternal from graph_type), table types via `sys.table_types`, synonyms resolved to `SynonymTargetId` when the target is in the same DB (else -1).
  - `MetadataLoader.ProbeStampAsync(DbConnection, CancellationToken) → ChangeStamp?` — the cheap change-detector query alone (null on error). Perf: ≤ 50 ms on `IntelisMeta_100k`.
  - `SqlConnectionFactory`: Windows auth and SQL auth from `SqlConnectionStringBuilder` (`ApplicationName="SSMS Intelis"`, `Pooling=true`, encrypt/trust flags passed in; no `ApplicationIntent=ReadOnly`, so the loader sees the same replica as the query window). Password only as `SecureString`/`SqlCredential`; **never** logged, never in exception messages, never in `ToString()` (P-21 groundwork).
  - `ConnectionFilter`: include/exclude lists for servers and databases, `*` wildcard, ordinal-ignore-case; exclude wins; databases not ONLINE or without access are skipped. `IsAllowed(server, database)`.
- **Acceptance:**
  - Unit (no SQL): `Loading/QueryBuilderTests.cs` — batch for each feature combination (2016 no graph, 2022, Azure edition 5) contains no reference to a missing column and no banned token (`sysservers`, `sys.dm_`, `INSERT`, `UPDATE`, `DELETE`, `CREATE`, `ALTER`, `DROP`, `#`). `ConnectionFilterTests.cs` ≥ 12 rows. `FactorySecretsTests.cs`: password never appears in any string the factory or loader produces.
  - Integration (skip unless `INTELIS_SQL_TESTS=1`, servers from `INTELIS_SQL_SERVERS`): `Loading/LoaderIntegrationTests.cs` loads each DB from META-002 on each listed server → `Complete`, and every row in `expected-counts.tsv` matches; `IntelisMeta_RO` loads `Complete`; a cancelled token returns within 1 s with `Failed` and no snapshot; a fault-injected optional set (test hook) → `Partial` with all required data.
  - Spot checks on `IntelisMeta_Aw`: temporal period columns `Hidden|GeneratedAlways`, `Kunde_Ä` found case-insensitively, proc OUTPUT/default params, synonym to missing object → -1.
  - Perf (net48, localhost, `INTELIS_PERF_ASSERT=1`): `IntelisMeta_100k` load end to end ≤ 1.5 s; `IntelisMeta_Aw` ≤ 300 ms.
  - `eng/Build-Local.ps1` green with and without `INTELIS_SQL_TESTS`.
- **Out of scope:** caching, refresh, store (META-004); Entra/MFA (D-012); lazy MS_Description (v1.x).
- **Depends on:** META-001, META-002 (scripts run by the main session). **Owns:** `src/SsmsIntelis.Metadata/Loading/`, `tests/SsmsIntelis.Metadata.Tests/Loading/`.
- **PLAN rules:** §5.6 loader, §5.1 assembly policy, P-13, P-16, P-18, P-19, P-21 (no secrets), D-013, D-024.
- **Report:** ≤ 150 words: status, files changed, measured numbers, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
