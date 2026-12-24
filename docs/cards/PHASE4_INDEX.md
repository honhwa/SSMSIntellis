# Phase 4 (expanders, snippets, cross-database) cards

Design: `docs/design/phase4.md`. Decisions: Proposed D-029 (end of `GATE-004-RESULT.md`). Cross-db + triggers ship first (PH4-M1) so the owner can dogfood them early.

| # | Card | Agent / Tier (model) | Depends on | Group | SSMS session? |
|---|---|---|---|---|---|
| 1 | CORE-008 Contracts: enums, InsertPlan, ICrossDatabaseCatalog, options, Triggers candidates | core-engine / T2 (sonnet) | — | G0 | no |
| 2 | CAT-004 Default snippets JSON (21, incl. `ssf`) | catalog-gen / T1 (haiku) | — | G0 | no |
| 3 | CORE-009 Cross-database names in Core (D-028) | core-engine / T2 (sonnet) | 1 | G1 | no |
| 4 | CORE-010 Trigger names, ALTER INDEX, BACKUP/RESTORE/DBCC (stretch) | core-engine / T2 (sonnet) | 1 | G1 | no |
| 5 | META-005 Load trigger names (loader, snapshot, cache) | metadata / T2 (sonnet) | 1 | G1 | no |
| 6 | HOST-003 CrossDatabaseCatalog + referenced-DB loads | metadata / T2 (sonnet) | 1 | G1 | no |
| 7 | SSMS-003 SSMS slice: cross-db + triggers | ssms-integration / T3 (opus) | 3–6 | G2 | no |
| 8 | SMOKE-001 PH4-M1 smoke (cross-db, triggers, chord C3, latency C5) | main session / T3 | 7 | — | **yes** |
| 9 | CORE-011 Expanders I: alias, qualification, function `()`, `*` | core-engine / T2 (sonnet) | 3, 4 | G2 | no |
| 10 | CORE-013 Snippet engine | core-engine / T2 (sonnet) | 1, 2 | G2 | no |
| 11 | CORE-012 Expanders II: INSERT, EXEC, JOIN rules | core-engine / T2 (sonnet) | 9 | G3 | no |
| 12 | HOST-004 Options, policies, placeholder session, snippet library | ui-popup / T2 (sonnet) | 1, 6, 10 | G3 | no |
| 13 | DOCS-002 User guide | docs / T1 (haiku) | 2 (after 8 for final keys) | G3 | no |
| 14 | SSMS-004 InsertPlan apply, placeholders, `*`, snippet folders, options | ssms-integration / T3 (opus) | 8, 11, 12 | G4 | no |
| 15 | TEST-006 Adversarial caret tests + corpus | test-writer / T2 (sonnet) | 10, 11 | G4 | no |
| 16 | PERF-004 Phase 4 benchmarks | perf / T2 (sonnet) | 6, 10, 11, 12 | G4 | no |
| 17 | SMOKE-002 PH4-M2 smoke (expanders, snippets) | main session / T3 | 14 | — | **yes** |
| 18 | GATE-005 Phase 4 exit | lead-architect / T3 (opus) | all + dogfood week | — | no |

## Parallel groups (no shared files inside a group)
- **G0:** CORE-008 ‖ CAT-004.
- **G1:** CORE-009 (Core `Completion/CandidateProvider*`, `Scopes/`) ‖ CORE-010 (Core `Analysis/`, `Statements/`, `Lexing/Keyword*`) ‖ META-005 (Metadata `Loading/`, `Snapshot/`, `Cache/`) ‖ HOST-003 (Host `Connections/`, Metadata `Service/`).
- **G2:** SSMS-003 (Vsix) ‖ CORE-011 (Core `Expanders/`, `CandidateProvider*`, `Analysis/`) ‖ CORE-013 (Core `Snippets/`, `CandidateProvider.Snippets.cs`, Core csproj).
- **G3:** CORE-012 (Core) ‖ HOST-004 (Host) ‖ DOCS-002 (docs).
- **G4:** SSMS-004 (Vsix) ‖ TEST-006 (Core tests `Phase4/Adversarial/`) ‖ PERF-004 (Benchmarks).
- Critical path: CORE-008 → CORE-009/010 → CORE-011 → CORE-012 → SSMS-004 → SMOKE-002 → dogfood → GATE-005.

## Rules for parallel runs (no git, D-023; Proposed D-029.9)
- No worktrees. Each agent edits only the folders its card owns and builds/tests with `--artifacts-path artifacts/build/<CARD-ID>`. Only the main session runs `eng/Build-Local.ps1`, after each group.
- A card that needs a change outside its folders reports it as a finding instead of editing.
- Each new test lives in its card's `Phase4/<Area>/` folder. All test projects run on net10.0 and net48.

## Owner steps
- **O-1:** OK the DDL in `IntelisMeta_Aw` for PH4-M1/M2 (schema `Subsidy`, tables, a trigger, a procedure; all dropped at the end) and the temporary `smoke.json` in our own snippets folder.
- **O-2:** close SSMS and approve computer use for PH4-M1, then PH4-M2.
- **O-3:** after PH4-M1, install the build for daily use (cross-db) and re-enable Intelis (GATE-004 C7). After PH4-M2, one week of dogfood on real work; note anything wrong (statement + caret).
- **O-4:** GATE-004 C1 (22.3.3 re-run), C2 (Azure), C6 (theme) before Phase 5.
- **O-5:** OK on GATE-004 now and GATE-005 at the end.
