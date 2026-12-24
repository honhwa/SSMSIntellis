# HOST-003  Cross-database catalog in Host + referenced-DB loads in MetadataService

- **Agent / Tier:** metadata / T2 (sonnet)
- **Labels:** threading, P-14, P-17, P-18, P-20, P-21
- **Context (read only these):** `docs/design/phase4.md` §2 (Host part); D-028; PLAN §5.6 Cross-database, §5.7; files `src/SsmsIntelis.Host/Connections/*`, `Host/Completion/CompletionController.cs`, `src/SsmsIntelis.Metadata/Service/*`.
- **Task:**
  1. Metadata `Service/`: confirm `Activate` does no I/O on the caller thread (fix if it does); add `Evict(ConnectionKey)`; a load that fails with no access / DB offline (SqlException 916, 4060, 942, 952) publishes a failed status once and is **not** retried automatically until `Refresh(force)`; `DdlDetector` flags CREATE/ALTER/DROP/ENABLE/DISABLE TRIGGER.
  2. Host: `CrossDatabaseCatalog` (§2), created by `ConnectionTracker` for the frame's current catalog; referenced-key LRU (cap from a ctor parameter, default 8); failed set; `ReferencedDatabaseReady(frameId, db)` event; Refresh also force-refreshes the frame's referenced keys and clears the failed set; log lines `cross-db request|ready|unavailable db=<name>` (no secrets).
  3. `CompletionController.ShouldRestartAfterLoad(ITextSource text, int caret, string db)` per §2, never throws.
- **Inputs / examples:** fake gateway: first `TryGetDatabase("Other")` → false + one Activate on key (srv, Other, p); second call while pending → false, no second Activate; SnapshotChanged Ready → event raised once with the requesting frame; then → true. Name not in `Databases`, excluded by the filter, or equal to the current DB → false, no Activate. 9 referenced DBs → the LRU one evicted. Failed → false until Refresh. Factory wrapper calls `ChangeDatabase("Other")` inside the factory task. `ShouldRestartAfterLoad("SELECT * FROM Other.|", …, "Other")` → true; `"Third"` → false.
- **Acceptance:** `tests/SsmsIntelis.Host.Tests/CrossDb/` ≥ 25 tests incl. 8 threads × 500 `TryGetDatabase` calls with concurrent Ready events (no exception, one Activate per key); `tests/SsmsIntelis.Metadata.Tests/Service/` additions green; `TryGetDatabase` 0 B allocated on the ready path and ≤ 2 µs mean (net48). `dotnet test` on both test projects with `--artifacts-path artifacts/build/HOST-003`.
- **Out of scope:** Vsix wiring (SSMS-003), Core resolution (CORE-009), options UI.
- **Depends on:** CORE-008. **Parallel group:** G1 (with CORE-009, CORE-010, META-005). **Owns:** `src/SsmsIntelis.Host/Connections/`, `CompletionController.ShouldRestartAfterLoad` (only that method), `src/SsmsIntelis.Metadata/Service/`, `tests/SsmsIntelis.Host.Tests/CrossDb/`, `tests/SsmsIntelis.Metadata.Tests/Service/`.
- **PLAN rules:** §5.6, §5.7, P-14, P-17, P-18, P-20, P-21, D-026.4, D-028, no I/O on the UI thread.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

## Implementation notes
- DdlDetector ENABLE/DISABLE TRIGGER part skipped: those statements only change is_disabled, so no schema refresh is needed (META-005).
- No-access (916/4060/942/952) is detected in MetadataService via reflection on the exception Number (SqlClient stays confined to Loading); the service opens the connection itself so it sees the exception.
