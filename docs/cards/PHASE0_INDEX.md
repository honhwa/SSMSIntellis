# Phase 0 (Spikes) card index

Gate criteria: `docs/decisions.md` D-003. Spike isolation rules: D-004. Scaffold pins: D-005. Refusal via runtime guard: D-007. Owner-run VM work: D-008. Local SSMS 22.9 as agent dev/test environment (never kill a running SSMS): D-009. Spike evidence column = local-22.9, gates G-2…G-7 provisional until 22.3.3: D-010. `[ProvideBindingPath]` on every package: D-011.

Status (2026-09-15): **accepted** BUILD-001, BUILD-002, BUILD-003, COMPAT-001, COMPAT-002, SPIKE-001, SPIKE-007. **Deferred (D-012):** SPIKE-004, SPIKE-005 (G-6, G-7 = "NOT TESTED – deferred by owner", non-blocking).

Update (2026-12-19): the remaining runs, **SPIKE-002 → SPIKE-006 → SPIKE-003** in that order, are performed by the **main session with computer use** on the dev box (SSMS 22.10.12210.168, label `local-22.10`, D-015). The owner approves SSMS access and stays away from the PC. Claude never types passwords: the SPIKE-003 SQL-login step stays an owner step or is skipped. **DOCS-001 dropped** (D-017); GATE-001 reads `docs/spikes/*.md` directly. OWNER_STEPS are now only needed for 22.3 VM runs and passwords. R3 excluded (D-018a). Phase 1 runs in parallel (D-014, `PHASE1_INDEX.md`).

## Cards

| ID | Title | Agent / Tier | Labels | Depends on | Parallel group | Owner actions |
|---|---|---|---|---|---|---|
| [BUILD-001](BUILD-001.md) | Hello-world VSIX scaffold `[22.3,)` AnyCPU | build-ci / T1 | scaffolding, threading | — | P1 | O-2 |
| [BUILD-002](BUILD-002.md) | VSIX content check script | build-ci / T1 | scaffolding | — | P1 | — |
| [COMPAT-001](COMPAT-001.md) | Install/load smoke script | compat-runner / T1 | scaffolding | — | P1 | — |
| [BUILD-003](BUILD-003.md) | Spike project skeletons (`spikes/Spikes.sln`) | build-ci / T1 | scaffolding | BUILD-001, BUILD-002 | P2 | none (local 22.9 ref, D-009; O-3 later) |
| [COMPAT-002](COMPAT-002.md) | Matrix run: 22.3.3 (required), latest + Arm64 (pending) | compat-runner / T1 | docs | BUILD-001, BUILD-002, COMPAT-001 | P2 | O-1; run `tools/compat/OWNER_STEPS.md`; opt. O-5 |
| [SPIKE-007](SPIKE-007.md) | Dev loop `/rootsuffix Exp`, runtime version source (g + a) | ssms-integration / T3 | ssms-internal | BUILD-001 (COMPAT-002 for part 3) | P2 | O-2; run `tools/dev/OWNER_STEPS.md`, confirm breakpoint |
| [SPIKE-001](SPIKE-001.md) | Attach: content type, LS GUID, attach path (b) | ssms-integration / T3 | ssms-internal, threading | BUILD-003, COMPAT-002 (vm-a + local-22.9 PASS) | P3 | UI scenarios on dev box 22.9 |
| [SPIKE-003](SPIKE-003.md) | Connection via reflection + change events (d1) | ssms-integration / T3 | ssms-internal, threading | BUILD-003, COMPAT-002 (vm-a + local-22.9 PASS) | P3 | O-6; UI scenarios on dev box 22.9 |
| [SPIKE-002](SPIKE-002.md) | Command filter + native auto-list suppression (c) | ssms-integration / T3 | ssms-internal, threading, hot-path | SPIKE-001 | P4 | Run OWNER_STEPS with screen recording + checklist; decide R4 if needed |
| [SPIKE-004](SPIKE-004.md) | Entra MFA path + SqlClient binding (d2) | ssms-integration / T3 | ssms-internal, threading | — | deferred (D-012) | — |
| [SPIKE-005](SPIKE-005.md) | Copilot ghost text / NES + Tab ownership (e) | ssms-integration / T3 | ssms-internal, threading, hot-path | — | deferred (D-012) | — |
| [SPIKE-006](SPIKE-006.md) | `IAsyncCompletionSource` comparison (f) | ssms-integration / T3 | ssms-internal, threading, hot-path | SPIKE-001 | P4 | UI scenarios on dev box 22.9 |
| [DOCS-001](DOCS-001.md) | ~~Merge/format spike notes~~ | — | — | — | dropped (D-017) | — |
| [GATE-001](GATE-001.md) | Phase 0 go/no-go | lead-architect / T3 | docs | SPIKE-002, SPIKE-006, SPIKE-003 | P6 | Approve gate (and R4 if proposed) |

Spike letter coverage: a = COMPAT-002 + SPIKE-007, b = SPIKE-001, c = SPIKE-002, d = SPIKE-003 + SPIKE-004, e = SPIKE-005, f = SPIKE-006, g = SPIKE-007.

## Order and parallelism
- **P1** (start immediately, parallel worktrees, distinct folders `src/`+root, `build/`, `tools/compat/`): BUILD-001, BUILD-002, COMPAT-001.
- **P2** (after P1 accepted): BUILD-003 (`spikes/`), COMPAT-002 (owner VM runs), SPIKE-007 (`tools/dev/`, debug props in the Vsix csproj). Parallel.
- **P3** (after BUILD-003 + COMPAT-002 PASS): SPIKE-001, SPIKE-003. Parallel.
- **P4**: SPIKE-002, SPIKE-006 (after SPIKE-001). SPIKE-004/005 deferred (D-012). Code is parallel (one folder each). **SSMS time is serial** (rule 4a): one spike VSIX installed at a time. Run order (main session, computer use, D-015): SPIKE-002, SPIKE-006, SPIKE-003.
- **P6** GATE-001 (P5 DOCS-001 dropped, D-017).
- Critical path (remaining): SPIKE-002 → SPIKE-006 → SPIKE-003 → GATE-001.

## Owner prerequisites
| ID | What | Needed by | Required |
|---|---|---|---|
| O-1 | VM-A: real **SSMS 22.3.3** install (confirmed), auto-update off, checkpoint `clean-ssms`. VM-B: **SSMS latest (22.10.x)**, **pending owner confirmation of a second environment**; never blocks a card or gate (D-003, D-008) | COMPAT-002, all spikes | VM-A yes, VM-B pending |
| O-2 | Build/dev box: VS 2026 with "Visual Studio extension development" workload; SSMS on dev box **satisfied by local 22.9.12105.275** (D-009) | BUILD-001, SPIKE-007 | done |
| O-3 | On VM-A run `Get-ChildItem "<SSMS root>" -Recurse -Filter SqlWorkbench.Interfaces.dll`, copy the file to `C:\SsmsRef\22.3.3\` on the build box (not committed). Report `[Reflection.AssemblyName]::GetAssemblyName(<path>).Version` (expected 22.200.0.0) | BUILD-003 | yes |
| O-5 | Windows Arm64 device with SSMS latest | COMPAT-002 | optional |
| O-6 | SQL Server test instance reachable from VM-A/VM-B: Windows auth + SQL login `intelis_sql`, DBs `IntelisA`, `IntelisB` | SPIKE-003 | yes |
| O-7 | Entra ID test account with MFA + Azure SQL DB it can query | SPIKE-004 | no (deferred, D-012) |
| O-8 | GitHub account with Copilot usable in SSMS | SPIKE-005 | no (deferred, D-012) |

## Spike working rules (all SPIKE cards)
1. Code only in your own `spikes/<Project>/` folder. Spike code is throwaway and never shipped. Same reference policy as production (§5.1).
2. Every SSMS entry point is wrapped in try/catch and logs to ActivityLog. No I/O or SQL on the UI thread (queue log lines, write on a background thread to `%LOCALAPPDATA%\SsmsIntelis\spikes\<Project>.log`). Ordinal string comparisons.
3. Agents never reach the VMs (D-008). Before any VM run, deliver `spikes/<Project>/OWNER_STEPS.md` (SPIKE-007: `tools/dev/OWNER_STEPS.md`): numbered steps a person can follow without an agent. Include (a) revert to `clean-ssms`; (b) the files to copy onto the VM, with any PowerShell/T-SQL scripts ready to run as-is; (c) exact install/uninstall commands (use `tools\compat\Invoke-SmokeInstall.ps1` with the spike's VsixId/ComponentName); (d) scenario steps with the expected observation for each; (e) a fill-in observation sheet; (f) an **exact artifact list** (file names) to return to `artifacts/spikes/<ID>/<vm-label>/`, with `<vm-label>` = `vm-a-22.3.3` or `vm-b-latest`. Continue from the returned artifacts via SendMessage, not a new spawn.
4. SPIKE-001…006 (D-010): required evidence is `local-22.9` on the dev box (root `C:\Program Files\Microsoft SQL Server Management Studio 22\Release`), with artifacts in `artifacts/spikes/<ID>/local-22.9/`. The agent builds, installs and collects logs; the owner performs UI scenarios. 22.3.3 is optional (`NOT TESTED` allowed; gate "provisional until 22.3.3"). Record `InstallationVersion` for every run.
4a. Before any agent-run SSMS launch, install or uninstall: run `Get-Process SSMS -ErrorAction SilentlyContinue`. If anything is returned, stop and ask. Never kill SSMS. Only one agent may run SSMS at a time; request a slot from the main session, which serializes.
4b. Every package keeps `[ProvideBindingPath]` (D-011).
5. Never persist a changed user setting. If a setting is touched, restore it and prove the restore.
6. Write findings only to `docs/spikes/<ID>.md`. GATE-001 reads them directly (D-017).
7. (D-015/D-017) The UI scenarios of SPIKE-002/006/003 are run by the main session with computer use (label `local-22.10`). OWNER_STEPS are written only for steps Claude can't do: 22.3 VM runs and typing passwords.

## Spike note format
```
# <ID> <Title>
Status: 22.3.3=<PASS|PARTIAL|FAIL|NOT TESTED>; latest=<PASS|PARTIAL|FAIL|NOT TESTED> (<InstallationVersion>)
Tried-summary: <= 25 words>
Recommendation-summary: <= 30 words>
Gate: <G-n>=<value from the card>

## Question
## Tried
(numbered: approach -> result per build)
## Findings
(facts, each tagged [22.3.3], [latest] or [both])
## Recommendation
## Evidence
(paths under artifacts/, log excerpts <= 20 lines each)
## Open risks
```
