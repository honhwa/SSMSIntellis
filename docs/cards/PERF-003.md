# PERF-003  Phase 2 exit perf: metadata benchmarks and budgets

- **Agent / Tier:** perf / T2
- **Labels:** hot-path
- **Context (read only these):** PLAN §4, §7 Phase 2 exit; D-019.6, D-024; `tests/SsmsIntelis.Benchmarks/` (budgets.json, `--check`, `--latency`); META-001/003/004 public APIs.
- **Task:** Add a benchmark class group `Metadata*` (reference `SsmsIntelis.Metadata`):
  - Offline (synthetic `SyntheticCatalog.Build(2000, 50)` = 100k columns, always runs): `Snapshot_Build_100k`, `DiskCache_Write_100k`, `DiskCache_Read_100k`, `TryGetObject_100k`, `GetColumns_100k`, `Complete_Member_100k` (`SELECT t.| FROM s03.T0421 t` and 199 more seeded carets on `script5k.sql` against the 100k snapshot; p95 via `--latency`), retained memory of one 100k snapshot.
  - Live (only with `INTELIS_SQL_TESTS=1`, localhost): `Load_IntelisMeta_100k`, `Load_IntelisMeta_Aw`, `Probe_IntelisMeta_100k` (10 iterations each, report median and max; not BenchmarkDotNet if too slow, use the custom harness).
  - Extend `budgets.json` (net48 is binding):

    | Metric | Budget |
    |---|---|
    | Snapshot_Build_100k | ≤ 250 ms |
    | Retained memory, 100k columns | ≤ 80 MB |
    | DiskCache_Read_100k (cold start) | ≤ 150 ms |
    | DiskCache_Write_100k | ≤ 300 ms |
    | TryGetObject_100k | ≤ 1 µs, 0 B |
    | GetColumns_100k (warm) | ≤ 200 ns, 0 B |
    | Complete_Member_100k p95 | ≤ 5 ms |
    | Load_IntelisMeta_100k (live) | ≤ 1.5 s |
    | Load_IntelisMeta_Aw (live) | ≤ 300 ms |
    | Probe_IntelisMeta_100k (live) | ≤ 50 ms |
  - `eng/Build-Local.ps1 -Perf` runs the offline group in `--check`; live rows run when `INTELIS_SQL_TESTS=1`.
- **Acceptance:** `artifacts/perf/PERF-003.md` with net48 and net10.0 numbers, dev-box CPU/OS/runtime, a PASS/FAIL line per budget, the MemoryDiagnoser top 5 allocation sites for the offline group, and the on-disk size of the 100k cache file. `--check` passes on net48, or each miss is listed with its hot spot for a metadata/T2 fix card. All Phase 1 budgets still pass.
- **Out of scope:** Fixing Metadata code (separate fix cards), in-SSMS latency (Phase 3).
- **Depends on:** META-004. **Owns:** `tests/SsmsIntelis.Benchmarks/` (Metadata files + budgets.json), `artifacts/perf/PERF-003.md`, the `-Perf` step of `eng/Build-Local.ps1`.
- **PLAN rules:** §4 latency/cold start/memory, §7 Phase 2 exit, P-19, D-019.6, E4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:

- **Note (main session, 2026-12-20):** META-001 reported only 1.8 MB retained for 100k columns, measured on synthetic in-test data. Re-measure retained memory on a snapshot loaded from the real IntelisMeta_100k database, with realistic name lengths, and confirm the 80 MB budget holds.
