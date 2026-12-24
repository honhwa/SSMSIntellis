# META-001  Metadata project, Snapshot (ISchemaCatalog) and binary DiskCache

- **Agent / Tier:** metadata / T2
- **Labels:** hot-path (catalog reads are on the typing path)
- **Context (read only these):** PLAN §4 (budgets), §5.6 "Snapshot store" + "Disk cache"; `docs/design/core-contracts.md` §1 (E6) and "Catalog contracts"; D-019.1, D-024; `tests/SsmsIntelis.TestKit/` `InMemorySchemaCatalog` (behaviour reference only).
- **Task:**
  1. Create `src/SsmsIntelis.Metadata/SsmsIntelis.Metadata.csproj` (netstandard2.0, references Core; **no** VS/SSMS refs; `Microsoft.Data.SqlClient` 6.1.x added now with `Private=false`, used only under `Loading/` from META-003) and `tests/SsmsIntelis.Metadata.Tests/` (net10.0 + net48, xUnit, same settings as Core.Tests). Add both to `SsmsIntelis.Engine.slnf` and the full .sln; extend the BUILD-004 host-dependency guard to Metadata.
  2. Add guard test `SqlClientConfinementTests`: source scan, `Microsoft.Data.SqlClient` may appear only in `src/SsmsIntelis.Metadata/Loading/**`.
  3. `Snapshot/`: `SnapshotBuilder` (mutable, fed by the loader or tests: AddDatabase/AddSchema/AddObject/AddColumn/AddParameter/AddForeignKey, SetDefaultSchema, SetServerInfo) → `SchemaSnapshot : ISchemaCatalog` (immutable, thread-safe).
     - Layout: one string pool (dedupe ordinal; type names and repeated column names stored once), object struct array sorted by (schema, name) OrdinalIgnoreCase, `objectId → [start,count)` ranges into column/parameter arrays, FK adjacency array (From and To).
     - `TryGetObject`: binary search, null schema → DefaultSchema then `dbo`; synonyms resolve via `SynonymTargetId` in `GetColumns`/`GetParameters` (one hop, cycle-safe).
     - `GetColumns`/`GetParameters`/`GetForeignKeys` return cached read-only views (allocated at most once per object; empty → shared static empty).
     - Columns ordered by Ordinal, parameters by Ordinal; TypeName in D-020 lower-case catalog format (`nvarchar(max)`, `decimal(10,2)`), formatted by the builder.
     - `Stamp` property (`ChangeStamp`: MaxModifyDate, ObjectCount, ColumnCount) used by META-004.
  4. `Cache/DiskCache`: `BinaryWriter`/`BinaryReader`, layout `magic "SIMC" | formatVersion u16 | ChangeStamp | string pool | struct arrays`. Path `%LOCALAPPDATA%\SsmsIntelis\cache\<hex SHA-256 of "server|database|principal" (upper-invariant)>.bin` (root injectable for tests). Write to `*.tmp` then atomic replace. Unknown magic/version, truncation or any read error → file deleted, `TryRead` returns false, never throws. No passwords or connection strings in the file (only names). Write API is sync; META-004 calls it off-thread.
- **Acceptance:**
  - `tests/SsmsIntelis.Metadata.Tests/Snapshot/SchemaSnapshotTests.cs`: every `ISchemaCatalog` member incl. case-insensitive lookup, bracket-free names with `]`/space/unicode, default-schema fallback, synonym → table columns, synonym to missing target → empty, cycle A→B→A → empty, FK both directions, empty catalog.
  - Contract parity: run the Core `TestKit` fixture catalog through `SnapshotBuilder`; `CompletionEngine.GetCompletions` gives identical results with `InMemorySchemaCatalog` and `SchemaSnapshot` for 20 representative caret specs from Core.Tests.
  - `Cache/DiskCacheTests.cs`: round trip equal (deep compare), wrong magic, version+1, truncated at 10 random offsets, zero-length file → false + file gone; concurrent read during write never sees a partial file.
  - Synthetic 100k-column builder fixture (`SyntheticCatalog.Build(tables: 2000, cols: 50)`, in tests) and perf-trait tests (assert only when `INTELIS_PERF_ASSERT=1`, net48):
    - build snapshot ≤ 250 ms; retained managed memory ≤ 80 MB (`GC.GetTotalMemory(true)` delta, target ≤ 40 MB);
    - `DiskCache.TryRead` 100k → ready catalog ≤ 150 ms; write ≤ 300 ms;
    - `TryGetObject` ≤ 1 µs, 0 B; `GetColumns` 0 B after first call per object.
  - `eng/Build-Local.ps1` green (Metadata tests run in the engine step).
- **Out of scope:** SQL access (META-003), service/refresh/LRU (META-004), benchmarks project (PERF-003).
- **Depends on:** none (META-002 may run before). **Owns:** `src/SsmsIntelis.Metadata/` (except `Loading/`, `Service/`), `tests/SsmsIntelis.Metadata.Tests/{Snapshot,Cache,Guards}/`, slnf/sln entries.
- **PLAN rules:** §4 memory/cold start, §5.6 Snapshot + Disk cache, P-13 (ordinal-ignore-case), P-19 (zero I/O on typing path), E6, D-019.1, D-020.2, D-024.
- **Report:** ≤ 150 words: status, files changed, measured numbers, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
