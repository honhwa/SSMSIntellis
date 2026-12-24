# HOST-002  ConnectionTracker and metadata wiring (host-free)

- **Agent / Tier:** metadata / T2 (it knows `MetadataService`; no SSMS internals here)
- **Labels:** P-17, P-20, P-21, SPIKE-003 F2–F4
- **Context (read only these):** PLAN §5.7, P-17, P-20, P-21; D-024, D-026.5; SPIKE-003 `artifacts/spikes/SPIKE-003/local-22.10/results.md` (Findings); META-004 public API; `src/SsmsIntelis.Metadata/Loading/SqlConnectionFactory.cs`.
- **Task:** in `src/SsmsIntelis.Host/Connections/`:
  - `ConnectionFacts` (plain data from the Vsix bridge): `FrameId` (opaque string), `Server`, `Database`, `AuthKind` {Windows, Sql, Entra, Unknown}, `UserName`, `Password` (`SecureString?`, SQL auth only), `Encrypt`, `TrustServerCertificate`, `IsConnected` (bool?, null = unknown), `Source` {EditorEvent, ServiceEvent, FocusPoll, ExecutePoll}, `SourceFrameId`.
  - `ConnectionTracker` (thread-safe, never throws, no I/O on the caller's thread):
    - `OnFacts(ConnectionFacts)`. It keeps the `ConnectionKey` per FrameId, compares keys (OrdinalIgnoreCase) and acts only on a real change (the service event also fires on tab switch).
    - **F2:** `IsConnected == false`, or a disconnect event, or (Database empty and the last event was a disconnect) → state NotConnected, no catalog.
    - **F3:** facts from a poll whose `SourceFrameId != FrameId` (Object Explorer or another window) are ignored. Editor events beat polls received within 500 ms.
    - **F4:** an empty Database is a valid pending state. When the database arrives, call `Activate` with the new key. No full server reload (the database list is shared, META-004).
    - Unsupported auth (Entra, Unknown) → state ScriptLocal with a status text (P-21). No load, no exception.
    - `ISchemaCatalog? CatalogFor(FrameId)`: the lock-free typing-path read, through `MetadataService.TryGetCatalog`.
    - `Refresh(FrameId)` → `MetadataService.Refresh(key, force: true)` (Ctrl+Shift+D, D-024.5). `NotifyExecuted(FrameId, batchText)` → `NotifyBatchExecuted`.
    - `StatusFor(FrameId)` → {NotConnected, ScriptLocal(reason), Loading, Ready(objectCount), Failed(reason)}, from `SnapshotChanged`.
    - Connection factory per key: built from the facts through `SqlConnectionFactory` (Metadata/Loading). The password is copied as a `SecureString`, never logged, and never part of the key.
  - `PopupHold`: the controller sets `MetadataService.PopupOpen` while a session is open (P-17).
- **Acceptance (`tests/SsmsIntelis.Host.Tests/Connections/`, fake MetadataService behind an interface, fake clock):**
  - Replay of the SPIKE-003 S1–S10 sequence as a fact script: the final key per frame matches the status-bar column. S7 and S9 → NotConnected (F2). The 23:47:44 OE poll is ignored (F3). S5 activates only after the database arrives (F4).
  - 20 identical facts → 1 `Activate`. Tab switch between 2 frames → no reload.
  - SQL auth facts → the key Principal is the login name. A log/ToString scan of all test output contains no password text.
  - Entra → ScriptLocal, 0 loads.
  - `Refresh` on a NotConnected frame is a no-op with a status text.
  - Stress: 4 frames × 2,000 random facts from 6 threads, no exception, completes < 5 s.
  - Integration (`INTELIS_SQL_TESTS=1`): facts for `localhost`/`IntelisMeta_Aw`, Windows auth → Ready within 2 s.
  - `eng/Build-Local.ps1` green.
- **Budgets:** `CatalogFor` 0 B and < 1 µs p95. `OnFacts` < 0.1 ms on the caller's thread (work is queued).
- **Computer-use smoke:** none (covered by SSMS-002 M2).
- **Out of scope:** reflection/SSMS events (SSMS-002), Entra token reuse (v1.x, D-012).
- **Depends on:** BUILD-005 (it can run in parallel with HOST-001, but one agent at a time). **Owns:** `src/SsmsIntelis.Host/Connections/`, `tests/SsmsIntelis.Host.Tests/Connections/`.
- **PLAN rules:** §5.7, P-17, P-20, P-21, D-024.1/.2/.5, D-026.5, ordinal comparisons.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
