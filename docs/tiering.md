# Tiering log

Record cards that had to be re-tiered, so similar cards start at the right tier next time.

| Card | Started | Escalated to | Why (1 line) | Rule for next time |
|---|---|---|---|---|
| BUILD-001 | T1 (haiku) | — (accepted after rework) | Needed 2–4 review rounds (csproj/VSSDK details, pkgdef, binding path) | Scaffolding/CI cards start at T2 (D-016) |
| BUILD-003 | T1 (haiku) | — (accepted after rework) | Multiple review rounds on project copies and reference wiring | Scaffolding/CI cards start at T2 (D-016) |
| COMPAT-001 | T1 (haiku) | — (accepted after rework) | Multiple review rounds on PowerShell edge cases (paths, log discovery, exit codes) | Compat/scripting cards start at T2 (D-016) |
| agent: build-ci | T1 | T2 (sonnet) | Evidence above; 2026-12-19 owner decision | Design-level cards allowed |
| agent: compat-runner | T1 | T2 (sonnet) | Evidence above | Design-level cards allowed |
| agent: test-writer | T1 | T2 (sonnet) | Tests need behaviour understanding from design docs, not only tables | Design-level cards allowed; expected results still come from design docs/fixture |
| agent: docs, catalog-gen | T1 | stay T1 | Pure data/markdown work stays deterministic | Keep cards byte-exact |
