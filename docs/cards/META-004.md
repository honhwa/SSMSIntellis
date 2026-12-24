# META-004  MetadataService: snapshot store, single-flight loads, change detector, manual refresh

- **Agent / Tier:** metadata / T2
- **Labels:** concurrency, P-17
- **Context (read only these):** PLAN §4 (cold start, LRU), §5.6 "Snapshot store" + "Change detection", P-17, P-19, P-20; SPIKE-003 `results.md` F4 only; D-024; META-001/META-003 public APIs.
- **Task:** `src/SsmsIntelis.Metadata/Service/` (no SqlClient types in signatures; connections come in as `Func<CancellationToken, Task<DbConnection>>` supplied per key by the caller, so the service never sees a password).
  - `ConnectionKey(Server, Database, Principal)`: ordinal-ignore-case equality; Principal = login name or `windows:<DOMAIN\user>`; `ToString()` never contains secrets. Empty Database is valid (F4: DB arrives later).
  - `MetadataService` (thread-safe, all public methods non-blocking and never throw; errors go to an `Action<string>` log sink):
    - `ISchemaCatalog TryGetCatalog(ConnectionKey)` — lock-free read of the current snapshot (`Volatile.Read`), null if none. This is the only call on the typing path: no I/O, no locks, no allocation.
    - `void Activate(ConnectionKey, connectionFactory)` — on window focus / DB change. If no snapshot in memory: start `DiskCache.TryRead` off-thread, publish it, then run a change probe. Empty Database → no load.
    - `void Refresh(ConnectionKey, bool force)` — manual refresh (Phase 3 binds Ctrl+Shift+D, D-024): `force` skips the 60 s debounce and the stamp compare, but still single-flight.
    - `void NotifyBatchExecuted(ConnectionKey, string batchText)` — uses the Core lexer; if a statement starts with CREATE/ALTER/DROP, or EXEC(UTE) `sp_rename`, or contains `SELECT … INTO` a non-temp table, schedule a reload (skips debounce, still single-flight).
    - `bool PopupOpen { set; }` — while true, completed loads are held and published when it turns false (P-17: never swap under an open popup).
    - `event Action<ConnectionKey, LoadStatus> SnapshotChanged` (raised off the UI thread).
  - Change detector: probe = `ChangeStamp` query only (from META-003), at most once per 60 s per key (clock injectable), reload only when the stamp differs.
  - Single in-flight load per key; a new forced request cancels and restarts the running one. `Failed`/`Partial` results never replace an existing `Complete` snapshot (a `Partial` is published only when nothing is present). After a `Complete` load: atomic swap (`Interlocked.Exchange`), then `DiskCache.Write` on a background task.
  - Server-level database list shared per (Server, Principal), so switching databases does not re-read it (F4).
  - LRU: snapshots not activated for 30 min are evicted (clock injectable); disk files stay.
  - `ConnectionFilter` (META-003) consulted in `Activate`/`Refresh`: disallowed → no load, `TryGetCatalog` null.
- **Acceptance (`tests/SsmsIntelis.Metadata.Tests/Service/`, fake loader + fake clock, no SQL):**
  - 50 concurrent `Refresh(force)` calls on one key → exactly 1 load completes and is published; earlier ones cancelled.
  - Probe called twice within 60 s → 1 probe; unchanged stamp → no load; changed stamp → 1 load.
  - `Failed` and `Partial` after a good snapshot → old snapshot kept, `SnapshotChanged` reports the status.
  - `PopupOpen=true` during load completion → `TryGetCatalog` returns the old snapshot until `PopupOpen=false`.
  - Disk-cache warm start publishes before the network load finishes; corrupt cache → network load only.
  - DDL detection table: ≥ 15 rows (`CREATE TABLE`, `alter view`, `-- DROP` in a comment → no, `'DROP'` in a string → no, `SELECT * INTO #t` → no, `SELECT * INTO dbo.t` → yes, `EXEC sp_rename` → yes).
  - LRU eviction at 30 min; filter-excluded key never loads; empty-Database key never loads, then loads after `Activate` with the database.
  - Stress: 10 keys × 1,000 random operations from 8 threads, no exception, no deadlock (completes < 10 s), `TryGetCatalog` never returns a torn or `Failed` snapshot.
  - Integration (`INTELIS_SQL_TESTS=1`): `Activate` on `localhost/IntelisMeta_Aw` with a fresh cache root → catalog within 2 s; second service instance → catalog from disk cache ≤ 150 ms (net48).
  - `eng/Build-Local.ps1` green.
- **Out of scope:** SSMS events, ConnectionBridge, the Ctrl+Shift+D command itself (Phase 3); cross-db lazy load (v1.x).
- **Depends on:** META-003. **Owns:** `src/SsmsIntelis.Metadata/Service/`, `tests/SsmsIntelis.Metadata.Tests/Service/`.
- **PLAN rules:** §4 cold start + LRU, §5.6 store + change detection, P-17, P-19, P-20 (enqueue only), E6, D-024.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
