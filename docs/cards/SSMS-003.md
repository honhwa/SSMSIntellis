# SSMS-003  SSMS slice: cross-database names and trigger names

- **Agent / Tier:** ssms-integration / T3 (opus)
- **Labels:** ssms-internal, threading, P-14, P-20, P-22, P-25
- **Context (read only these):** `docs/design/phase4.md` §2, §6 (last bullet); D-026, D-028; HOST-003 public API; files `src/SsmsIntelis.Vsix/{Completion,Editor,Connection,Commands}/`, `Infrastructure/IntelisRuntime.cs`.
- **Task:** pass the frame's `CrossDatabaseCatalog` (HOST-003) to `Compute`; on `ReferencedDatabaseReady` for the active view, ask `ShouldRestartAfterLoad` (Host decides) and, when true and no session is open, start one through the broker on the UI thread via `JoinableTaskFactory` (no I/O there). Map `Trigger`, `Snippet`, `StarExpansion` in `GlyphMap` and extend the package-load glyph check. Refresh command unchanged (Host now covers referenced DBs). All handlers guarded (P-20).
- **Inputs / examples:** connected to DB A, type `SELECT * FROM B.` → first time empty or loading, list appears by itself within 2 s after the load; `B.dbo.` → objects; alias over `B.dbo.T` → columns; `ENABLE TRIGGER ` → trigger names with parent detail.
- **Acceptance:** `eng/Build-Local.ps1` green (main session runs it); VSIX content check green; no decision logic in Vsix (reviewer check, GATE-004 C9); PH4-M1 smoke (SMOKE-001) passes.
- **Out of scope:** expanders, snippets, placeholder session (SSMS-004); chord work (separate agent, D-027).
- **Depends on:** CORE-009, CORE-010, META-005, HOST-003. **Parallel group:** G2 (with CORE-011, CORE-013; Vsix only). **Owns:** `src/SsmsIntelis.Vsix/` (only the parts named above).
- **PLAN rules:** §5.1 reference policy (no SMO compile refs), §5.6, §5.7, P-14, P-20, P-21, P-22, P-25, D-012, D-026.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
