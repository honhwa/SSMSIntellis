# COMPAT-002  Install/load matrix run: 22.3.3 (required), latest and Arm64 (pending)

- **Agent / Tier:** compat-runner / T1
- **Labels:** docs
- **Context (read only these):** this card; `docs/cards/PHASE0_INDEX.md` sections "Spike working rules" and "Spike note format"; `docs/decisions.md` D-003, D-007, D-008; files under `C:\Claude\SSMS_Intelis\artifacts\compat\`.
- **Task:** Agents cannot reach the VMs (D-008). (1) Write `tools/compat/OWNER_STEPS.md` with the exact owner procedure below. (2) After the owner returns the artifacts (continued via SendMessage), read each `result.json` and write `docs/spikes/COMPAT-002.md` in the spike note format. The manifest refusal test (< 22.3) is dropped (D-007).
- **Inputs / examples:**
  1. `tools/compat/OWNER_STEPS.md` must contain, per target, numbered steps: revert to checkpoint `clean-ssms`; copy `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix` and `tools\compat\Invoke-SmokeInstall.ps1` to `C:\smoke\` on the target; run
     `powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "<root>" -VsixPath C:\smoke\SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir C:\smoke\<Label>`
     then `… -Mode Uninstall -OutDir C:\smoke\<Label>-uninstall`; bring back both folders **unchanged** to `C:\Claude\SSMS_Intelis\artifacts\compat\<Label>\` and `…\<Label>-uninstall\` (each must contain `result.json`; plus `ActivityLog.xml` and `VSIXInstaller.log` where produced). Default `<root>`: `C:\Program Files\Microsoft SQL Server Management Studio 22\Release` (owner corrects if different).

     | Label | Target | Status |
     |---|---|---|
     | local-22.9 | this build box, SSMS 22.9.12105.275, root `C:\Program Files\Microsoft SQL Server Management Studio 22\Release`. **Run by the agent itself** with the same two commands (use `-OutDir C:\Claude\SSMS_Intelis\artifacts\compat\local-22.9` and `…\local-22.9-uninstall`). First check that no `SSMS.exe` is running; if one is, stop and ask (D-009) | required (agent) |
     | vm-a-22.3.3 | SSMS 22.3.3 x64 (owner-run) | required |
     | vm-b-latest | SSMS latest (22.10.x) x64 | pending owner confirmation of a second environment |
     | arm64-latest | Arm64 device, SSMS latest | optional (O-5) |
  2. Expected per target: install `status` = `pass` and uninstall `status` = `pass`. Run local-22.9 yourself first. A missing vm-a folder → deliver local-22.9 results and report "vm-a blocked on owner" (the card is not complete without vm-a). Missing folder for vm-b or arm64 → row `NOT TESTED`.
  3. `docs/spikes/COMPAT-002.md` header: `Status: 22.3.3=<PASS if vm-a install and uninstall both pass, else FAIL>; latest=<PASS|FAIL from vm-b if present, else from local-22.9, else NOT TESTED> (<installationVersion of the source used, or n/a>)`; `Gate: G-1=<GO if vm-a PASS, else NO-GO>` (latest NOT TESTED does not change G-1; D-003). Body: table `Label | installationVersion | osArch | installerExitCode | extensionFolder found | loadMarkerFound | status | expected | verdict`, verdict = `OK` if status equals `pass`, else `MISMATCH`. Under "Evidence", for each MISMATCH paste `activityLogErrors` (max 10 lines) and the last 20 lines of `VSIXInstaller.log`. Under "Open risks": `MISMATCH <Label>: status <x>, expected pass` and, if applicable, `latest NOT TESTED (pending second environment)`.
- **Acceptance:** `artifacts\compat\local-22.9\result.json` and `local-22.9-uninstall\result.json` exist, produced by the agent. `tools/compat/OWNER_STEPS.md` exists and contains the commands above verbatim for each label. `docs/spikes/COMPAT-002.md` has every header line, one row per returned folder plus `NOT TESTED` rows for missing vm-b/arm64, and every cell traces to a `result.json` value.
- **Out of scope:** Diagnosing failures (SPIKE-007), editing `docs/spikes.md`, editing `Invoke-SmokeInstall.ps1`, refusal testing.
- **Owner action:** O-1 (22.3.3 environment; second latest environment pending), optional O-5; run `tools/compat/OWNER_STEPS.md` and return artifacts.
- **Depends on:** BUILD-001, BUILD-002, COMPAT-001 (all accepted). **Parallel group:** P2 (files `tools/compat/OWNER_STEPS.md`, `docs/spikes/COMPAT-002.md`).
- **PLAN rules:** §5.1 manifest + install/uninstall; §7 Phase 0 item (a); P-23.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** 2026-09-14. G-1=GO. Reviewer cross-checked all four result.json files against the evidence table.
- Findings / notes: (1) the "22.3.3" environment reports InstallationVersion 22.3.11520.95; the mapping of that build to the 22.3.3 marketing release is assumed, not verified — record the real build number wherever "22.3.3" is cited. (2) Arm64 install never exercised; the arm64 InstallationTarget is untested. (3) local-22.9 install result.json is 450 KB from the pre-fix script (content valid).
