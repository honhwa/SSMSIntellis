# SPIKE-007 Owner Steps

Two parts. Part 1 runs on the dev box (VS 2026 + SSMS 22.9). Part 2 runs on vm-a (SSMS 22.3.3).
Before every SSMS start, install or uninstall: close every SSMS window. The scripts refuse to run while `SSMS.exe` is running.

Paths below are relative to `C:\Claude\SSMS_Intelis`.

## Part 1: dev loop and breakpoint hit (dev box, SSMS 22.9)

The agent already verified deploy + load under `/rootsuffix Exp` on this box. Only the debugger check is left.

1. Close all SSMS windows. If you have never started the Exp instance, start it once and close it:
   `"C:\Program Files\Microsoft SQL Server Management Studio 22\Release\Common7\IDE\SSMS.exe" /rootsuffix Exp`
2. In VS 2026 open `SsmsIntelis.sln`, select **Debug | Any CPU**, **Build > Rebuild Solution**.
3. Deploy the Debug build into the Exp hive:
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\dev\Deploy-Dev.ps1`
   Expected last lines: `Deployed to ...\SSMS\22.0_<id>Exp\Extensions\...` and exit code 0.
4. Open `src\SsmsIntelis.Vsix\IntelisPackage.cs` and set a breakpoint on the line `LoadMarker.Write("SsmsIntelis", typeof(IntelisPackage).Assembly);`.
5. Press **F5**. VS starts `SSMS.exe /rootsuffix Exp /log` (project Debug properties). Do not press F5 again before the SSMS window appears; the package loads a few seconds after startup.
6. When the breakpoint is hit, take a full-screen screenshot showing the yellow line and the **Call Stack** window. Save it as `artifacts\spikes\SPIKE-007\dev-22.9\breakpoint-hit.png`.
   If the breakpoint shows "will not currently be hit", screenshot the tooltip instead and also open **Debug > Windows > Modules** and screenshot the `SsmsIntelis.dll` row (path + symbol status).
7. Press **Continue**, then close SSMS normally (this ends the debug session).
8. Copy `%APPDATA%\Microsoft\SSMS\22.0_<id>Exp\ActivityLog.xml` to `artifacts\spikes\SPIKE-007\dev-22.9\ActivityLog.xml` (`<id>` = `InstallationID` in `SSMS.isolation.ini`, `e0ae1525` on the dev box).
9. Remove the extension from the Exp hive:
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\dev\Deploy-Dev.ps1 -Uninstall`

Return: `artifacts\spikes\SPIKE-007\dev-22.9\breakpoint-hit.png` (plus the Modules screenshot if step 6 fell back) and `...\dev-22.9\ActivityLog.xml`.

Attach-to-process (for code that runs after startup, e.g. later command filters): start `SSMS.exe /rootsuffix Exp`, then in VS **Debug > Attach to Process**, select `SSMS.exe`, code type **Managed (.NET Framework 4.x)**. `InitializeAsync` runs during startup, before you can attach, so use F5 (steps 4-5) for it.

Do not set `DeployExtension=true` for F5: the VSSDK deploy writes to `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<id>Exp`, which SSMS never reads.

## Part 2: 22.3.3 run (vm-a)

Uses the VSIX rebuilt by SPIKE-007 (package registration fix). This run replaces nothing in `artifacts\compat\`.

1. Revert vm-a to checkpoint `clean-ssms`. Confirm no SSMS runs: `Get-Process SSMS -ErrorAction SilentlyContinue` prints nothing.
2. Copy to `C:\smoke\` on the VM: `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix`, `tools\compat\Invoke-SmokeInstall.ps1`, `tools\dev\Dump-VersionSources.ps1`, `tools\dev\Deploy-Dev.ps1`.
3. Install, start SSMS, wait for the load marker, close (normal hive):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixPath C:\smoke\SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir C:\smoke\SPIKE-007\vm-a-22.3.3\smoke-install
   ```
   Expected console line: `STATUS: pass`.
4. Dump the version sources (read-only):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Dump-VersionSources.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -OutDir C:\smoke\SPIKE-007\vm-a-22.3.3 -ActivityLog C:\smoke\SPIKE-007\vm-a-22.3.3\smoke-install\ActivityLog.xml
   ```
5. Uninstall from the normal hive:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Mode Uninstall -OutDir C:\smoke\SPIKE-007\vm-a-22.3.3\smoke-uninstall
   ```
6. Exp hive check: start `"C:\Program Files\Microsoft SQL Server Management Studio 22\Release\Common7\IDE\SSMS.exe" /rootsuffix Exp` once and close it. Then:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Deploy-Dev.ps1 -VsixPath C:\smoke\SsmsIntelis.vsix *> C:\smoke\SPIKE-007\vm-a-22.3.3\deploy-dev.txt
   ```
7. Start `SSMS.exe /rootsuffix Exp /log C:\smoke\SPIKE-007\vm-a-22.3.3\exp-ActivityLog.xml`, wait 60 s, close it. Copy `%LOCALAPPDATA%\SsmsIntelis\logs\load.log` to `C:\smoke\SPIKE-007\vm-a-22.3.3\load.log`.
8. `powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Deploy-Dev.ps1 -Uninstall *> C:\smoke\SPIKE-007\vm-a-22.3.3\deploy-dev-uninstall.txt`
9. Bring back `C:\smoke\SPIKE-007\vm-a-22.3.3\` **unchanged** to `artifacts\spikes\SPIKE-007\vm-a-22.3.3\`.

Return (all under `artifacts\spikes\SPIKE-007\vm-a-22.3.3\`): `version-sources.txt`, `smoke-install\result.json`, `smoke-install\ActivityLog.xml`, `smoke-install\VSIXInstaller.log`, `smoke-uninstall\result.json`, `deploy-dev.txt`, `exp-ActivityLog.xml`, `load.log`, `deploy-dev-uninstall.txt`.

## latest (22.10): pending owner confirmation of a second environment

Same as Part 2 with label `vm-b-latest`. Never blocks the card (D-003).
