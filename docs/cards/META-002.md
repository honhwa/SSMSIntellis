# META-002  Throwaway test databases (generated AdventureWorks stand-in, 100k-column, read-only)

- **Agent / Tier:** test-writer / T2
- **Labels:** test-data, owner-OK-before-run
- **Context (read only these):** PLAN §5.6 (result sets 1–5), P-16; D-013, D-024; this card.
- **Task:** Write T-SQL scripts only. **The agent never connects to a server.** The main session runs them with `sqlcmd -E` after the owner's OK.
  - `tests/SsmsIntelis.Metadata.Tests/Sql/setup-testdbs.sql` — idempotent (drops and recreates only), runnable on SQL 2016+ with `sqlcmd -E -S <server> -i ...`. It touches **only** databases whose name starts with `IntelisMeta_`; it starts with `:on error exit` and stops with `RAISERROR(…, 16, 1)` if `SERVERPROPERTY('ProductMajorVersion')` < 13.
    1. `IntelisMeta_Aw` (AdventureWorks-sized stand-in): schemas dbo, Sales, Person, Production, HumanResources, Purchasing; ~70 tables / ~600 columns; 20 views; 25 procs (some params with defaults, some OUTPUT); 10 scalar fns; 5 inline TVFs; 5 multi-statement TVFs; 3 synonyms (one to a table, one to a proc, one to a missing object); 2 table types; 2 sequences; 30 FKs incl. one composite and one self-reference; PKs and one UNIQUE constraint.
       Edge columns: identity, computed, rowversion, nullable/not null, `nvarchar(max)`, `varbinary(max)`, `decimal(19,4)`, `datetime2(3)`, xml, geography, an alias UDT, a sparse column, one system-versioned temporal table with `HIDDEN` period columns, one graph NODE and one EDGE table (2017+, guarded by version), names with a space, with `]`, and with unicode (`Kunde_Ä`).
    2. `IntelisMeta_100k`: 10 schemas `s00`–`s09`; 2,000 tables `s0N.T0000…` × 50 columns = **100,000 table columns** (mixed types, every 10th table has an identity PK); 200 views (5 columns each); 200 procs with 5 params; 1,000 FKs. Generated with set-based dynamic SQL, finishes < 5 min.
    3. `IntelisMeta_RO`: 5 tables, 1 view, 1 proc, 1 FK, then `ALTER DATABASE IntelisMeta_RO SET READ_ONLY`.
  - `tests/SsmsIntelis.Metadata.Tests/Sql/teardown-testdbs.sql` — drops the three DBs (sets RO back to READ_WRITE first), nothing else.
  - `tests/SsmsIntelis.Metadata.Tests/Sql/expected-counts.tsv` — header `db	kind	count`; one row per DB × {schemas, Table, View, Procedure, ScalarFunction, TableFunction, Synonym, TableType, Sequence, columns, parameters, foreignKeys, hiddenColumns, generatedAlwaysColumns, graphInternalColumns}. Counts are what the loader must report for user objects only (ms_shipped = 0); for SQL 2016 the graph rows are 0. Add a comment line per DB explaining how each count is derived from the script.
  - `tests/SsmsIntelis.Metadata.Tests/Sql/README.md` (≤ 15 lines): run order, servers (`localhost`: all three; `localhost\SQL2025`: Aw + RO), env vars used by META-003 tests: `INTELIS_SQL_TESTS=1`, `INTELIS_SQL_SERVERS=localhost;localhost\SQL2025`.
- **Acceptance (checked by the main session):**
  - Scripts contain no `CREATE LOGIN`, no server-level `ALTER`/`sp_configure`, no object outside `IntelisMeta_*`, no passwords.
  - Setup run twice in a row on `localhost` succeeds both times; teardown leaves no `IntelisMeta_*` DB.
  - After setup, `SELECT COUNT(*) FROM IntelisMeta_100k.sys.columns c JOIN IntelisMeta_100k.sys.tables t ON t.object_id = c.object_id` = 100000, and every row of `expected-counts.tsv` matches a manual catalog query the main session runs.
- **Out of scope:** loader code and tests (META-003); real AdventureWorks (optional owner step, see PHASE2_INDEX).
- **Depends on:** none. **Owns:** `tests/SsmsIntelis.Metadata.Tests/Sql/`.
- **PLAN rules:** P-16 (feature coverage incl. hidden/generated/graph, read-only DB), §7 Phase 2 exit, D-013, D-024.
- **Report:** ≤ 150 words: status, files, object counts per DB, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
