# Phase 2 (Metadata) cards

Run order is strictly sequential, one agent at a time. Design decisions: D-024.

| # | Card | Agent / Tier | Depends on | Owns |
|---|---|---|---|---|
| 1 | META-002 Throwaway test DB scripts | test-writer / T2 | — | `tests/SsmsIntelis.Metadata.Tests/Sql/` |
| 2 | META-001 Project, Snapshot (ISchemaCatalog), DiskCache | metadata / T2 | — | `src/SsmsIntelis.Metadata/` (not Loading/, Service/) |
| 3 | META-003 Loader, feature detection, connection filters | metadata / T2 | META-001, META-002 run | `src/SsmsIntelis.Metadata/Loading/` |
| 4 | META-004 MetadataService: store, single-flight, change detector, manual refresh | metadata / T2 | META-003 | `src/SsmsIntelis.Metadata/Service/` |
| 5 | PERF-003 Metadata benchmarks and budgets | perf / T2 | META-004 | `tests/SsmsIntelis.Benchmarks/`, `artifacts/perf/PERF-003.md` |
| 6 | GATE-003 Phase 2 exit | lead-architect / T3 | all above | `docs/decisions.md`, PLAN §7 |

META-002 runs first so the owner can OK the setup script while META-001 is built.

## Owner steps
- **O-1 (before META-003):** OK the main session to run `setup-testdbs.sql` with `sqlcmd -E` on `localhost` and `localhost\SQL2025`. It creates only `IntelisMeta_Aw`, `IntelisMeta_100k` and `IntelisMeta_RO`; `teardown-testdbs.sql` removes them.
- **O-2 (optional):** restore the real AdventureWorks2022 `.bak` locally; the main session then runs one extra loader check against it. Not needed for GATE-003.
- **O-3 (before Phase 5, does not block GATE-003):** load an Azure SQL DB with the META-003 loader. Windows auth does not work there, so the owner types the SQL-auth or Entra credentials; they are never stored. The exact procedure is written when the owner has an Azure DB.

## Budgets (net48, binding; full table in PERF-003)
100k columns: build ≤ 250 ms, ≤ 80 MB retained, disk-cache read ≤ 150 ms, live load ≤ 1.5 s, probe ≤ 50 ms, member completion p95 ≤ 5 ms. AdventureWorks stand-in live load ≤ 300 ms.
