# SPIKE-007  Dev loop (/rootsuffix Exp) and runtime version source (spike g + a)

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal
- **Context (read only these):** PLAN.md §0.1 (rows "InstallationTarget…", "VSIXInstaller.exe /quiet…"), §5.1 ("Debug", "Runtime guard", "Install" bullets); `docs/decisions.md` D-007, D-008; `docs/cards/BUILD-001.md`; `docs/spikes/COMPAT-002.md` once it exists; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `src/SsmsIntelis.Vsix/SsmsIntelis.Vsix.csproj` (debug properties only); `tools/dev/`.
- **Task:** (1) Make F5 from VS 2026 launch `SSMS.exe /rootsuffix Exp` with the scaffold deployed to the Exp hive and a breakpoint in `InitializeAsync` hit. If that's impossible, write `tools/dev/Deploy-Dev.ps1`, which deploys the built extension into `%LOCALAPPDATA%\Microsoft\SSMS\22.0_*\Extensions\SsmsIntelis` (plus whatever cache refresh is needed), and document attach-to-process debugging. (2) Determine a reliable in-process source for the SSMS `InstallationVersion` on 22.3.3 for the §5.1 runtime guard, which is now the accepted proof of refusal below 22.3 (D-007), and its cost; recommend it, no guard code in `src/`. (3) Diagnose any COMPAT-002 MISMATCH from the returned artifacts.
- **Inputs / examples:** Expected: `SSMS.isolation.ini` next to `SSMS.exe` with `InstallationVersion=22.3.x…`; verify, don't assume.
- **Acceptance:**
  - `docs/spikes/SPIKE-007.md` in spike note format with `Gate: G-8=<GO Exp|GO-DEGRADED deploy script>` and `G-1 guard version source: <recommended source>`.
  - Delivered before any owner run (D-008): `tools/dev/OWNER_STEPS.md` with ≤ 10 dev-loop steps, a script that dumps the version-source candidates to `artifacts/spikes/SPIKE-007/<env-label>/version-sources.txt`, and the exact artifacts to return (breakpoint-hit screenshot, ActivityLog). The agent itself verifies on local-22.9 (D-009; check first that no `SSMS.exe` is running, stop and ask if one is): the Exp-hive deploy, the load marker written under `/rootsuffix Exp`, and the version-source dump. Evidence goes to `artifacts/spikes/SPIKE-007/local-22.9/`. Owner-only: the breakpoint-hit confirmation in the VS debugger, and the 22.3 run.
  - Any csproj change limited to debug/deploy properties; BUILD-001 acceptance still holds (release VSIX content unchanged, `Check-VsixContent.ps1` exit 0).
- **Out of scope:** Version guard implementation, manifest refusal testing (dropped, D-007), spike projects, CI.
- **Owner action:** confirm the breakpoint hit in the VS debugger (dev box, SSMS 22.9); run the 22.3 part of `tools/dev/OWNER_STEPS.md` and return artifacts.
- **Depends on:** BUILD-001 (accepted). Part (3) needs COMPAT-002. **Parallel group:** P2 (folders `tools/dev/`, debug properties in `src/SsmsIntelis.Vsix/SsmsIntelis.Vsix.csproj`).
- **Time box:** 1 day agent work + 1 owner session.
- **PLAN rules:** §5.1 (debug, runtime guard, install), P-23, guarded entry points.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** 2026-09-14. Owner breakpoint-hit on 22.9 reviewed (screenshot: IntelisPackage.cs:24, SSMS.exe, worker thread [55000]). vm-a Exp dev-loop run waived by owner, re-verify in Phase 5 matrix. G-8=GO-DEGRADED (Deploy-Dev.ps1 + F5 launch); G-1 guard source = SSMS.isolation.ini InstallationVersion, fallback SSMS.exe FileVersion numeric parts.
- (Earlier: agent work accepted 2026-09-13 pending owner items.)
- Reviewed: [ProvideBindingPath] in IntelisPackage + 6 spike packages, pkgdef now has BindingPaths `$PackageFolder$`; release VSIX Check-VsixContent exit 0; StartAction/StartProgram/StartArguments confined to Debug|AnyCPU group, DeployExtension=false; Deploy-Dev.ps1 refuses when SSMS runs, never kills, uses VSIXInstaller /u + install + configurationchanged touch in the Exp hive only; no SSMS processes or SsmsIntelis extensions left installed.
- Notes: (1) 440 KB result.json files under artifacts/spikes/SPIKE-007 came from an intermediate COMPAT-001 revision (since fixed); not a current defect. (2) The F5-deploy experiment left an empty-ish `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_692cdd95Exp` hive (created 2026-09-13 23:19) — owner may delete. (3) Record [ProvideBindingPath] as a decision at GATE-001 (applies to all future packages).
