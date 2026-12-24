# Phase 1 (Core engine) card index

Started 2026-12-19, in parallel with the end of Phase 0 (D-014). Decisions: D-014 (no VS/SSMS refs), D-016 (T2 design-level cards), D-017 (gate = decision + owner OK), D-018d/e (Linux CI, generated catalog), D-019 (engine design decisions).
Design docs (the source of truth for T2 cards): `docs/design/core-contracts.md`, `lexer.md`, `statement-locator.md`, `context-analyzer.md`, `scopes-symbols.md`, `matcher-ranker.md`, `builtin-catalog.md`, `test-kit.md`.

**Exit (PLAN §7):** ≥ 400 caret tests incl. P-01…P-15 · corpus fuzz clean · analyze+rank p95 < 5 ms on a 5k-line script (net48).

## Cards

| ID | Title | Agent / Tier | Labels | Depends on | Parallel group | Owner actions |
|---|---|---|---|---|---|---|
| [BUILD-004](BUILD-004.md) | Engine solution scaffolding, guards, CI | build-ci / T2 | scaffolding | — | PH1-A | — |
| [CAT-001](CAT-001.md) | CatalogGen input files (curated functions, sysvars, type flags) | catalog-gen / T1 | data | — | PH1-A | — |
| [CORE-001](CORE-001.md) | Core contracts, text primitives, stub facade | core-engine / T2 | hot-path | BUILD-004 | PH1-B | — |
| [CORE-002](CORE-002.md) | Lexer + incremental relex | core-engine / T2 | hot-path | CORE-001 | PH1-C | — |
| [CORE-003](CORE-003.md) | Matcher + TopK | core-engine / T2 | hot-path | CORE-001 | PH1-C | — |
| [TEST-001](TEST-001.md) | TestKit + IntelisTest fixture | test-writer / T2 | scaffolding | CORE-001 | PH1-C | — |
| [TEST-002](TEST-002.md) | Lexer tests | test-writer / T2 | — | CORE-001 | PH1-C | — |
| [CAT-002](CAT-002.md) | CatalogGen tool + Core BuiltinCatalog reader | metadata / T2 | data | CAT-001, CORE-001 | PH1-C | — |
| [PLAY-001](PLAY-001.md) | Playground skeleton (WPF, AvalonEdit) | ui-popup / T2 | threading | CORE-001, TEST-001 | PH1-D | — |
| [CORE-004](CORE-004.md) | StatementLocator, StatementIndex, TokenCursor | core-engine / T2 | hot-path | CORE-002 | PH1-E | — |
| [PERF-001](PERF-001.md) | Benchmarks project, 5k script generator, lexer benches | perf / T2 | hot-path | CORE-002, TEST-001 | PH1-E | — |
| [CAT-003](CAT-003.md) | Generate BuiltinCatalog.txt from local SQL 2022/2025 | catalog-gen / T1 | data | CAT-002 | PH1-E | Review the `absent`/`probe102` lists |
| [TEST-003](TEST-003.md) | Pitfall caret tests P-01…P-15 (≥ 120) | test-writer / T2 | — | TEST-001 | PH1-E | — |
| [TEST-004](TEST-004.md) | Context/scope/ranking caret tests (≥ 300) | test-writer / T2 | — | TEST-001 | PH1-E | — |
| [CORE-005](CORE-005.md) | ContextAnalyzer | core-engine / T2 | hot-path | CORE-004 (TEST-004 as oracle) | PH1-F | — |
| [CORE-006](CORE-006.md) | ScopeBuilder + ScriptSymbols | core-engine / T2 | hot-path | CORE-004 | PH1-F | — |
| [TEST-005](TEST-005.md) | Corpus + truncation fuzz + system-module dump | test-writer / T2 | — | TEST-001 (CORE-002) | PH1-F | — |
| [CORE-007](CORE-007.md) | CandidateProvider, Ranker, engine wiring | core-engine / T2 | hot-path | CORE-003, 005, 006, CAT-003, TEST-003, TEST-004 | PH1-G | — |
| [PERF-002](PERF-002.md) | Exit perf: analyze+rank p95, allocation audit | perf / T2 | hot-path | CORE-007, PERF-001 | PH1-H | — |
| [GATE-002](GATE-002.md) | Phase 1 exit | lead-architect / T3 | docs | all above | PH1-H | Approve the gate |

Test count plan: TEST-003 ≥ 120 + TEST-004 ≥ 300 = ≥ 420 caret tests (the exit needs ≥ 400). Lexer, statement, scope and matcher unit tests come on top.

## Order and parallelism
- **PH1-A (launch now, parallel):** BUILD-004 (root build files, `eng/`, `.github/`, project files), CAT-001 (`tools/CatalogGen/input/`).
- **PH1-B:** CORE-001 alone. It fixes every public signature so the next six cards can run in parallel.
- **PH1-C (parallel, disjoint folders):** CORE-002 (`Core/Lexing`), CORE-003 (`Core/Matching`), TEST-001 (`tests/SsmsIntelis.TestKit`), TEST-002 (`Core.Tests/Lexing`), CAT-002 (`tools/CatalogGen`, `Core/Catalog/BuiltinCatalog*.cs`). Two core-engine instances run at once (Lexing vs Matching).
- **PH1-D:** PLAY-001 (`tools/Playground`) as soon as TEST-001 lands, so engine work can be tried without SSMS from then on.
- **PH1-E (parallel):** CORE-004 (`Core/Statements`), PERF-001 (`tests/SsmsIntelis.Benchmarks`), CAT-003 (`Core/Catalog/BuiltinCatalog.txt`), TEST-003 (`Completion/Pitfalls`), TEST-004 (`Completion/Contexts`, `Analysis` tests).
- **PH1-F (parallel):** CORE-005 (`Core/Analysis`), CORE-006 (`Core/Scopes`), TEST-005 (`tests/SsmsIntelis.Corpus`, `tools/CorpusDump`).
- **PH1-G:** CORE-007 (`Core/Completion`). **PH1-H:** PERF-002, then GATE-002.
- Critical path: BUILD-004 → CORE-001 → CORE-002 → CORE-004 → CORE-005 → CORE-007 → PERF-002 → GATE-002.

## Working rules (all Phase 1 cards)
1. **Design docs are binding.** If code or a test needs a behavior the doc doesn't define, report `NEEDS-SPEC` to lead-architect. Don't invent it. Public signature changes go through lead-architect (core-contracts.md).
2. **Shared files** (`SsmsIntelis.sln`, `SsmsIntelis.Engine.slnf`, `eng/Versions.props`) get one-line additions only. The main session merges them. Only BUILD cards change project settings.
3. **No git yet:** until the owner sets up git, worktree isolation isn't available. Parallel agents share the tree, so each one builds and tests only its own projects (`dotnet test <project> --no-dependencies` after one shared Core build). The main session serializes full-solution builds. With git, use `isolation: worktree` per parallel group.
4. Engine rules E1–E7 (core-contracts.md §1) apply to every Core file. The banned-API and host-dependency guards must stay green.
5. Tests run on net10.0 (and on Linux via Docker for BUILD-004) and on net48. Perf budgets are judged on net48 (D-019.6).
6. SQL access (CAT-002/003, TEST-005 dump) uses Integrated Security against `localhost` and `localhost\SQL2025` only. No passwords and no writes to the servers.
