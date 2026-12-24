# SPIKE-007 Dev loop (/rootsuffix Exp), runtime version source, COMPAT-002 mismatch
Status: 22.3.3=PARTIAL (22.3.11520.95: load + version source evidenced via COMPAT-002 vm-a; Exp dev loop not run, waived by owner 2026-09-14, re-verify in Phase 5 matrix); latest=PASS (local-22.9/dev-22.9, 22.9.12105.275; breakpoint hit confirmed)
Tried-summary: Diagnosed load failure, compared ProvideBindingPath vs CodeBase, tested VSSDK F5 deploy and VSIXInstaller into Exp hive, dumped seven version-source candidates.
Recommendation-summary: Keep [ProvideBindingPath]. Dev loop = Deploy-Dev.ps1 + F5 launching SSMS /rootsuffix Exp. Guard reads SSMS.isolation.ini InstallationVersion next to the SSMS exe; SSMS.exe FileVersion fallback.
Gate: G-8=GO-DEGRADED deploy script (Exp hive via tools/dev/Deploy-Dev.ps1, F5 launch + breakpoint confirmed on dev-22.9; VSSDK F5 auto-deploy impossible)
G-1 guard version source: SSMS.isolation.ini `InstallationVersion` (Common7\IDE, next to SSMS.exe), fallback SSMS.exe FileVersionInfo numeric parts

## Question
1. Why did COMPAT-002 local-22.9 install succeed but never write the load marker, and what is the fix?
2. Can F5 from VS 2026 deploy to and launch `SSMS.exe /rootsuffix Exp`? If not, what is the deploy path?
3. Which in-process source reliably gives the SSMS `InstallationVersion` for the §5.1 runtime guard (D-007), and what does it cost?

## Tried
1. Read `artifacts/compat/local-22.9/ActivityLog.xml` -> [latest] `CreateInstance failed for package [IntelisPackage]`, `FileNotFoundException` for `SsmsIntelis, Version=0.0.1.0`. pkgdef had `"Assembly"=` only, no `CodeBase`, no `BindingPaths`.
2. `PackageRegistration(RegisterUsing = RegistrationMethod.CodeBase)` on the attribute, full rebuild with `/nodeReuse:false` -> pkgdef unchanged (`"Assembly"=`). VSSDK 17.14.2120 `CreatePkgDef` ignores it. Only the MSBuild property `/p:UseCodebase=true` emits `"CodeBase"="$PackageFolder$\SsmsIntelis.dll"`.
3. `[ProvideBindingPath]` (attribute only) -> pkgdef gains `[$RootKey$\BindingPaths\{6F3B...}] "$PackageFolder$"=""`. Smoke install/launch/uninstall -> [latest] install `pass`, marker found, `Begin/End package load [IntelisPackage]`, uninstall `pass`.
4. Comparison: `/p:UseCodebase=true` VSIX (scratch build, not committed) -> [latest] install `pass`, uninstall `pass`.
5. VSSDK F5 deploy: Debug build with `/p:DeployExtension=true /p:DeployTargetInstanceId=e0ae1525` -> deploys to `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_e0ae1525Exp\Extensions\...`. `SSMS.exe /rootsuffix Exp` creates and reads `%LOCALAPPDATA%\Microsoft\SSMS\22.0_e0ae1525Exp` -> no load. Wrong hive, no MSBuild property redirects it.
6. `VSIXInstaller.exe /quiet /rootSuffix:Exp <vsix>` -> exit 0, files in `SSMS\22.0_e0ae1525Exp\Extensions\<rand>`, but two Exp launches do not load the package. The installer touched the default hive's `extensions.configurationchanged` (23:05:32) and left the Exp marker stale (23:03:02).
7. Touch `SSMS\22.0_e0ae1525Exp\Extensions\extensions.configurationchanged`, launch Exp -> [latest] marker written, package loaded.
8. Wrapped 6+7 (+ uninstall first, PDB copy) in `tools/dev/Deploy-Dev.ps1`. Debug VSIX deploy -> Exp launch -> marker found -> `Deploy-Dev.ps1 -Uninstall` removes the folder. Added F5 launch properties (Debug only) to the csproj.
9. `tools/dev/Dump-VersionSources.ps1` on local 22.9 -> see Findings.

## Findings
- [latest] Root cause confirmed: SSMS 22.9 does not probe the per-user extension folder. A package registered by `Assembly` name only fails with `FileNotFoundException` at CreateInstance. Both `BindingPaths` and `CodeBase` fix it, with no other change.
- [latest] `RegisterUsing = RegistrationMethod.CodeBase` on `PackageRegistration` has no effect with VSSDK BuildTools 17.14.2120. `CodeBase` needs the csproj property `UseCodebase=true`.
- [latest] Chosen: `[ProvideBindingPath]` in `IntelisPackage` and the 6 spike packages. Rationale: attribute-only (no csproj change). Assemblies bind by name in the default Load context, so the future §6 `SsmsIntelis.Core`/`.Metadata` next to the VSIX DLL resolve the same way for the package and for MEF parts. No LoadFrom/Load duplicate type identity. The added probe path cannot shadow SSMS assemblies: §5.1 forbids shipping any `Microsoft.SqlServer.*`, `Microsoft.Data.SqlClient*`, `Microsoft.VisualStudio.*` or `SqlWorkbench.*` binary, and `Check-VsixContent.ps1` enforces that (exit 0 on all 7 VSIXs).
- [latest] The owner's own `SsmsDataAnalyzer` extension on this box uses `CodeBase`. Both mechanisms work on 22.9.
- [latest] VSSDK F5 deploy (`DeployExtension=true`) treats the SSMS instance as VS and writes to `VisualStudio\18.0_<id>Exp`. SSMS reads `SSMS\22.0_<id><suffix>` (`SSMS.pkgdef`: `UserExtensionsRootFolder=$AppDataLocalFolder$\Extensions`). `VsRegEdit.exe` targets the same wrong root (`Software\Microsoft\VisualStudio\18.0`).
- [latest] `VSIXInstaller /rootSuffix:Exp` installs and uninstalls in the Exp folder correctly, but refreshes the default hive's config marker. Deploys to Exp need a manual touch of `<Exp hive>\Extensions\extensions.configurationchanged`. A side effect is one cache rescan of the default hive on its next start (harmless).
- [latest] ActivityLog shell version on SSMS 22.9 is `Microsoft Visual Studio 2026 version: 18.0.12031.234`. Shell-level APIs (IVsShell/DTE-style) do not reflect the SSMS minor and are unusable for the guard.
- [latest] Version candidates on 22.9.12105.275:
  - A `SSMS.isolation.ini` `InstallationVersion=22.9.12105.275` (1264 bytes). Cost: first 10.5 ms cold, warm p50 0.4 ms (PowerShell).
  - A2 `devenv.isolation.ini` also exists: `InstallationVersion=22.9.12105.275`, `SetupFinished=false`. Don't use it; read the ini named after the running exe.
  - B `SSMS.exe` FileVersion `22.9.12105.275 built by: stable`, numeric parts `22.9.12105.275`. Cost: first 5 ms, warm p50 0.9 ms. It is already read in-process by `LoadMarker` (load.log field 5).
  - C Setup Configuration (vswhere) `installationVersion=22.9.12105.275`. In-process it needs COM + `Microsoft.VisualStudio.Setup.Configuration.Interop`. Overkill.
  - D Uninstall registry `DisplayVersion=22.9.0`: 3 parts, HKLM, not tied to the running exe.
  - E `SqlWorkbench.Interfaces` asm `22.200.0.0` (stable across minors), file `22.9.136.47165` (different numbering). Unusable.
- [latest] Owner F5 run on dev-22.9 hit the breakpoint in `IntelisPackage.cs` line 24 (`LoadMarker.Write(...)`) in SSMS.exe PID 29472, on thread "[55000] Worker Thread". Call stack: `AsyncPackage.IAsyncLoadablePackageInitialize.Initialize` -> `JoinableTaskFactory.RunAsync` -> `ThreadPoolWorkQueue.Dispatch`. So the continuation after `await TaskScheduler.Default` runs off the UI thread. ActivityLog: `Begin package load [IntelisPackage]` / `[SsmsIntelis] loaded 0.0.1.0` / `End package load`, and no SsmsIntelis errors. The 26 errors in that log are all SSMS/shell (UI library loads, Unified Settings, autoupdatescheduler, PkgDefManagement).
- [22.3.3] `InstallationVersion=22.3.11520.95` read from `Common7\IDE\SSMS.isolation.ini` by `Invoke-SmokeInstall.ps1` (COMPAT-002 vm-a `result.json`). Candidate A exists at the expected location on 22.3.
- [22.3.3] In-process SSMS.exe FileVersion from the COMPAT-002 vm-a load marker: `22.3.11520.95 built by: d18.3`. The numeric parts equal `InstallationVersion`. The `built by:` suffix differs per build (`stable` on 22.9, `d18.3` on 22.3), so the fallback must parse the numeric FileVersion parts only, never the string.
- [22.3.3] Part 2 (Dump-VersionSources, Deploy-Dev / Exp quirk on the VM): waived by owner 2026-09-14, re-verify in Phase 5 matrix.

## Recommendation
- Part 3: keep `[ProvideBindingPath]` (done). If a private copy of a third-party or versioned assembly is ever bundled (e.g. the §0.1 ScriptDom note), give it its own `[ProvideCodeBase]` entry instead of relying on the binding path.
- G-8 dev loop: GO-DEGRADED deploy script. Build Debug -> `tools/dev/Deploy-Dev.ps1` -> F5 (csproj Debug properties launch `SSMS.exe /rootsuffix Exp /log`, `DeployExtension` stays false). Attach-to-process only for code after startup.
- G-1 guard (Phase 3, not implemented here): on a background thread in `InitializeAsync`, take the exe directory (`AppDomain.CurrentDomain.BaseDirectory`, or `Process.MainModule` if that is not `Common7\IDE`). Read `<exe name>.isolation.ini`, ordinal `StartsWith("InstallationVersion=")`, `Version.TryParse`. If the file is missing or unparsable, fall back to `FileVersionInfo(SSMS.exe)` numeric parts. If both fail, stay enabled and log (don't block users on a probe failure). Compare against `22.3`. Inject it as `Func<Version?>` so the guard test can fake 22.2. Cost is under 1 ms warm, one small file read, never on the UI thread.

## Evidence
- `artifacts/compat/local-22.9/ActivityLog.xml` (before fix), record 258:
```
Error [VisualStudio] CreateInstance failed for package [IntelisPackage]Source: 'mscorlib' Description: Could not load file or assembly 'SsmsIntelis, Version=0.0.1.0, Culture=neutral, PublicKeyToken=null' or one of its dependencies. The system cannot find the file specified.
System.IO.FileNotFoundException ... at System.AppDomain.CreateInstance(String assemblyName, String typeName)
```
- `artifacts/spikes/SPIKE-007/local-22.9/smoke-install/` (after fix): `result.json` `status=pass`, `loadMarkerFound=true`, `installerExitCode=0`. `SsmsIntelis.pkgdef` contains `BindingPaths`. ActivityLog:
```
259 Information [VisualStudio] Begin package load [IntelisPackage]
260 Information [SsmsIntelis] loaded 0.0.1.0
261 Information [VisualStudio] End package load [IntelisPackage]
```
- `artifacts/spikes/SPIKE-007/local-22.9/smoke-uninstall/result.json`: `status=pass`.
- `artifacts/spikes/SPIKE-007/local-22.9/compare-codebase-install/` and `compare-codebase-uninstall/`: both `pass`. `SsmsIntelis.pkgdef` (`/p:UseCodebase=true`) vs `SsmsIntelis.RegisterUsing-attribute-only.pkgdef` (still `Assembly=`).
- `artifacts/spikes/SPIKE-007/local-22.9/exp-vssdk-deploy/msbuild-deploy-excerpt.txt`:
```
VsixDeploymentPath = %LOCALAPPDATA%\Microsoft\VisualStudio\18.0_e0ae1525Exp\Extensions\SSMS Intelis\SSMS Intelis\0.0.1\
```
  `result.json`: `loadMarkerFound=false`. The hive created by SSMS is `SSMS\22.0_e0ae1525Exp`.
- `exp-vsixinstaller/`, `exp-vsixinstaller-2nd-launch/`: VSIXInstaller exit 0, `loadMarkerFound=false` twice. `exp-touch-configchanged/`: `loadMarkerFound=true`, ActivityLog `Begin/End package load [IntelisPackage]`.
- `deploy-dev/`: `deploy-dev.txt` (uninstall, install, PDB copy, touch, exit 0), `result.json` `loadMarkerFound=true` under `/rootsuffix Exp`, `deploy-dev-uninstall.txt` (folder removed).
- `artifacts/spikes/SPIKE-007/dev-22.9/breakpoint-hit.png` (owner F5 run, reviewed by main session). `dev-22.9/ActivityLog.xml` records 1191-1193: `Begin package load [IntelisPackage]`, `[SsmsIntelis] loaded 0.0.1.0`, `End package load [IntelisPackage]`.
- `artifacts/compat/vm-a-22.3.3/result.json`: `installationVersion=22.3.11520.95`, `status=pass`, loadMarkerLine:
```
2026-09-14T06:00:58.5514602Z	SsmsIntelis	loaded	C:\Program Files\Microsoft SQL Server Management Studio 22\Release\Common7\IDE\SSMS.exe	22.3.11520.95 built by: d18.3	AMD64	0.0.1.0
```
- `artifacts/spikes/SPIKE-007/local-22.9/version-sources.txt` (full dump). `launch-exp.ps1` is the agent's launcher used for the Exp runs.

## Open risks
- The Exp dev loop (Deploy-Dev + configurationchanged quirk) and the full version-source dump are unverified on 22.3 (waived by owner 2026-09-14, re-verify in Phase 5 matrix). The load on 22.3 and version sources A/B are evidenced only indirectly via COMPAT-002 vm-a.
- `ProvideBindingPath` puts the extension folder on SSMS-wide probing. If another extension ships an assembly with the same simple name as ours, first-found wins. Our names are prefixed `SsmsIntelis.`.
- Not fixed, outside this card, found in `tools/compat/Invoke-SmokeInstall.ps1` (COMPAT-002 tooling): (a) the ActivityLog error filter reads `description`/`source` via `GetAttribute`, but they are child elements. That is why COMPAT-002 reported "no ActivityLog errors" despite the CreateInstance error. (b) `loadMarkerLine` is stored as a PowerShell-decorated string, so `result.json` balloons to ~450 KB. Fix with `[string]$line` / `.ToString()`.
- The Exp hive `SSMS\22.0_e0ae1525Exp` stays on the dev box (no extensions installed). The VSSDK test hive `VisualStudio\18.0_e0ae1525Exp` created by this spike was deleted.
