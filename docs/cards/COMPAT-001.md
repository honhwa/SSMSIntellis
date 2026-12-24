# COMPAT-001  Install/load smoke script

- **Agent / Tier:** compat-runner / T1
- **Labels:** scaffolding
- **Context (read only these):** PLAN.md §5.1 ("Install" bullet); `docs/cards/BUILD-001.md` item "LoadMarker.cs" (marker line format). No other files.
- **Task:** Write a PowerShell 5.1 script that installs (or uninstalls) a VSIX into one SSMS install, launches SSMS, waits for the load marker, closes SSMS, collects logs and writes `result.json`. The owner runs it on the VMs (COMPAT-002).
- **Inputs / examples:**
  1. File to create: `C:\Claude\SSMS_Intelis\tools\compat\Invoke-SmokeInstall.ps1`. Nothing else.
  2. Parameters: `-SsmsRoot <string>` (mandatory, e.g. `C:\Program Files\Microsoft SQL Server Management Studio 22\Release`), `-VsixPath <string>` (mandatory for Install), `-VsixId <string>` (mandatory), `-ComponentName <string>` (default `SsmsIntelis`), `-Mode Install|Uninstall` (default `Install`), `-Expect Load|Refuse` (default `Load`), `-OutDir <string>` (mandatory), `-TimeoutSeconds <int>` (default 120). Invalid combination → print `ERROR: <msg>`, exit 2.
  3. Steps (Install):
     a. Resolve `$ide = Join-Path $SsmsRoot 'Common7\IDE'`. `SSMS.exe` and `VSIXInstaller.exe` must exist in `$ide`; otherwise status `tool-not-found`, exit 3.
     b. `installationVersion`: value after `InstallationVersion=` in `$ide\SSMS.isolation.ini`; if that file is missing, first match of `Get-ChildItem $SsmsRoot -Recurse -Filter SSMS.isolation.ini`; if none, `null`.
     c. Log name `SsmsIntelis_smoke_<yyyyMMddHHmmss>.log`. Run `VSIXInstaller.exe /quiet /logFile:<logname> "<VsixPath>"` with `Start-Process -Wait -PassThru`; record `ExitCode`. Copy `$env:TEMP\<logname>` to `$OutDir\VSIXInstaller.log` if it exists.
     d. `extensionFolder`: search `$env:LOCALAPPDATA\Microsoft\SSMS\22.0_*\Extensions\` recursively for `extension.vsixmanifest` files whose text contains `Id="<VsixId>"` (ordinal); first match's directory, else `null`.
     e. Record `$launchUtc = [DateTime]::UtcNow`. Start `$ide\SSMS.exe /log "$OutDir\ActivityLog.xml"`. Poll every 2 s up to `-TimeoutSeconds` for a line in `$env:LOCALAPPDATA\SsmsIntelis\logs\load.log` where field 2 (tab-split) equals `-ComponentName` (ordinal) and field 1 parsed with `[DateTime]::Parse(<f1>, $null, 'RoundtripKind')` is ≥ `$launchUtc`. Then call `CloseMainWindow()`, wait 30 s, `Stop-Process -Force` if still running.
     f. If `$OutDir\ActivityLog.xml` is missing, copy the newest `$env:APPDATA\Microsoft\SSMS\22.0_*\ActivityLog.xml` there if one exists. `activityLogErrors`: up to 20 `entry` elements with `type` = `Error` (ordinal ignore case) whose `source` or `description` contains `-ComponentName` or `SsmsIntelis` (ordinal ignore case), as `"<source>: <description>"` truncated to 300 chars.
  4. Uninstall: step a, then `VSIXInstaller.exe /quiet /u:<VsixId>`, record exit code, step d. No SSMS launch.
  5. Status: Install+Load → `pass` if exit code 0 and `extensionFolder` not null and marker found, else `fail`. Install+Refuse → `refused` if exit code ≠ 0 and `extensionFolder` null and marker not found, else `fail`. Uninstall → `pass` if exit code 0 and `extensionFolder` null, else `fail`.
  6. Write `$OutDir\result.json` (UTF-8, `ConvertTo-Json -Depth 4`) with keys exactly: `schemaVersion` (1), `timestampUtc`, `machine` (`$env:COMPUTERNAME`), `osArch` (`$env:PROCESSOR_ARCHITECTURE`), `ssmsRoot`, `installationVersion`, `vsixPath`, `vsixId`, `mode`, `expect`, `installerExitCode`, `extensionFolder`, `loadMarkerFound`, `loadMarkerLine`, `activityLogErrors`, `status`. Print `STATUS: <status>`. Exit 0 for `pass`/`refused`, 1 for `fail`, 3 for `tool-not-found`.
- **Acceptance:** On the build machine (no SSMS needed): (1) `-SsmsRoot C:\DoesNotExist -VsixId x -VsixPath x.vsix -OutDir <tmp>` exits 3 and writes `result.json` with `status` = `tool-not-found`; (2) `-Mode Uninstall -Expect Refuse …` exits 2; (3) PowerShell parser reports no errors: `[System.Management.Automation.Language.Parser]::ParseFile(...)` returns 0 errors. Report these three outputs.
- **Out of scope:** Running on VMs (COMPAT-002), building VSIX files, any UI automation.
- **Owner action:** none.
- **Depends on:** none. **Parallel group:** P1 (folder `tools/compat/`).
- **PLAN rules:** §5.1 install/uninstall commands; P-23 (SSMS-version breakage, §0.1): result must record `installationVersion`.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** (round 2, 2026-09-13)
- Findings (round 1, all fixed): (1) result.json written before OutDir existed on tool-not-found; (2) `/logFile` passed full unquoted path instead of bare name; (3) manifest Id and component match not ordinal; (4) `WaitForExit` bool leaked to output; (5) catch swallowed exception with no message.
- Post-accept defect (found by COMPAT-002 local-22.9 real run), fixed in 2 rounds, re-accepted 2026-09-13: ActivityLog entries use child elements, not attributes, so activityLogErrors was always empty; first fix used property access, which throws under StrictMode for entries lacking `<guid>`; now uses `SelectNodes`/`SelectSingleNode`. Verified on the real log (1 error) and a 3-entry fixture.
- Reviewer fix 2026-09-13: `loadMarkerLine` held the Get-Content string with PS* note properties, so result.json grew to ~450 KB; now `[string]$line.ToString()`. Reproduced (440127 → 40 chars) and parser-checked. Existing local-22.9 artifacts left unchanged.
- Note for COMPAT-002: SSMS.exe may hand off to another process; if CloseMainWindow/Stop-Process misses it, capture that in the owner run.
