# BUILD-002  VSIX content check script (forbidden binaries + manifest range)

- **Agent / Tier:** build-ci / T1
- **Labels:** scaffolding
- **Context (read only these):** PLAN.md §5.1 (reference policy bullet "CI fails if the VSIX contains…", manifest block). No other files.
- **Task:** Write a PowerShell 5.1-compatible script that inspects a `.vsix` (zip) and fails on forbidden binaries or a wrong installation-target block, plus a self-test script with generated fixtures. No GitHub workflow in this card (deferred to Phase 1).
- **Inputs / examples:**
  1. Files to create: `C:\Claude\SSMS_Intelis\build\Check-VsixContent.ps1`, `C:\Claude\SSMS_Intelis\build\tests\Check-VsixContent.Tests.ps1`.
  2. `Check-VsixContent.ps1` parameters: `-VsixPath <string>` (mandatory). Uses `System.IO.Compression.ZipFile` (`Add-Type -AssemblyName System.IO.Compression.FileSystem`). No external modules.
  3. Forbidden rule: for every zip entry whose file name (leaf) ends with `.dll` or `.exe` (ordinal ignore case), it is forbidden if the leaf matches any of these wildcard patterns (case-insensitive `-like`): `Microsoft.SqlServer.*`, `Microsoft.Data.SqlClient*`, `Microsoft.VisualStudio.*`, `MessagePack*`, `SqlWorkbench.*`. Print `FORBIDDEN: <entry FullName>` per hit.
  4. Manifest rule: read entry `extension.vsixmanifest`; parse as XML; select all elements with local-name `InstallationTarget`. Must be exactly 2, each with `Id="Microsoft.VisualStudio.Ssms"` and `Version="[22.3,)"`; child `ProductArchitecture` values must be exactly the set {`amd64`, `arm64`}. Each violation prints `MANIFEST: <one-line description>`. Missing manifest prints `MANIFEST: extension.vsixmanifest not found`.
  5. Output and exit codes: any FORBIDDEN or MANIFEST line → exit 1. File not found / not a zip → print `ERROR: <message>` and exit 2. Otherwise print `OK: <N> entries checked` and exit 0.
  6. Test script builds fixtures in `$env:TEMP\SsmsIntelisVsixCheck\` (delete at start and end), runs the checker with `powershell -NoProfile -File`, and asserts exit codes. Print `PASS <case>` / `FAIL <case> expected <x> got <y>`; exit 1 if any FAIL. Cases (manifest "good" = the §5.1 Installation block):
     | Case | Entries | Expected exit |
     |---|---|---|
     | good | good manifest, `SsmsIntelis.dll`, `SsmsIntelis.pkgdef` | 0 |
     | sqlclient | good + `Microsoft.Data.SqlClient.dll` | 1 |
     | smo-subfolder | good + `lib/Microsoft.SqlServer.Smo.dll` | 1 |
     | vs-sdk | good + `Microsoft.VisualStudio.Shell.15.0.dll` | 1 |
     | messagepack | good + `MessagePack.dll` | 1 |
     | workbench | good + `SqlWorkbench.Interfaces.dll` | 1 |
     | wrong-range | manifest with `[22.0,)` | 1 |
     | amd64-only | manifest with only the amd64 target | 1 |
     | no-manifest | `SsmsIntelis.dll` only | 1 |
     | not-zip | a text file renamed `.vsix` | 2 |
     | pkgdef-name-ok | good + `Microsoft.VisualStudio.Foo.pkgdef` (not dll/exe) | 0 |
- **Acceptance:** `powershell -NoProfile -File C:\Claude\SSMS_Intelis\build\tests\Check-VsixContent.Tests.ps1` exits 0 and prints 11 `PASS` lines.
- **Out of scope:** Building the VSIX, GitHub Actions, any `src/` change.
- **Owner action:** none.
- **Depends on:** none. **Parallel group:** P1 (folder `build/`).
- **PLAN rules:** §5.1 reference policy (forbidden binaries), §5.1 manifest `[22.3,)` amd64 + arm64.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** (round 1, 2026-09-13; reviewer re-ran tests: 11 PASS, exit 0)
- Findings (non-blocking, fold into the Phase 1 CI card): (1) manifest is located by leaf name anywhere in the zip; should be the root entry `extension.vsixmanifest` only; (2) `GetElementsByTagName` matches qualified name, not local-name as specified (works for the unprefixed manifest we generate); (3) `#Requires -Version 5.0` instead of 5.1.
