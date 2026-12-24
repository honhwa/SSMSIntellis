# Phase 3 (SSMS MVP) cards

Strictly sequential, one agent at a time. Design: D-026 (async presenter, R2, host-free `SsmsIntelis.Host`).

| # | Card | Agent / Tier | Depends on | SSMS session? |
|---|---|---|---|---|
| 1 | BUILD-005 Host project, VSIX payload, PreCheck tests (GATE-003 C4) | build-ci / T2 | — | no |
| 2 | HOST-001 Controller, options, trigger/commit policy, latency, warm-up | ui-popup / T2 | BUILD-005 | no |
| 3 | HOST-002 ConnectionTracker (F2–F4) + metadata wiring | metadata / T2 | BUILD-005 | no |
| 4 | SSMS-001 Thin slice: package, attach, async adapters, R2 | ssms-integration / T3 | HOST-001, HOST-002 | **M1 smoke** |
| 5 | SSMS-002 ConnectionBridge events, Ctrl+Shift+D/P, options, status | ssms-integration / T3 | SSMS-001 | **M2 smoke** |
| 6 | GATE-004 Phase 3 exit | lead-architect / T3 | all | no |

Before card 1 is accepted, the main session closes D-025 C3 (`Build-Local.ps1 -Perf` with the SQL tests off). D-025 C1 (SQL2025 Aw check) is due before GATE-004.

## Smoke rules (M1, M2)
The main session runs them with computer use, only when the owner has closed SSMS. Each run is install → test → uninstall with `tools/compat/Invoke-SmokeInstall.ps1`. Owner and SSMS settings are never changed. Only our own options page is opened (read-only) and our own toggle is used (it is restored to on). The DDL in M2 step 5 touches only `IntelisMeta_Aw`.

## Owner steps
- **O-1 (before M1):** SQL Prompt 11 is installed with Enable Suggestions on, and its popup will compete with ours. Choose one: (a) turn SQL Prompt suggestions off yourself for the smoke runs; (b) allow the main session to toggle it off and restore it; or (c) run with it on, and M1/M2 then record coexistence only.
- **O-2:** close SSMS and approve computer-use access for M1, then again for M2.
- **O-3 (before Phase 5 at the latest):** re-run M2 on the 22.3.3 VM (D-022 C4, D-026.7).
- **O-4:** give the OK on GATE-004.
