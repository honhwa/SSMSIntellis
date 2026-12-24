# COMPAT-002 Owner Steps

Run one target at a time. For each target, revert to checkpoint `clean-ssms`, then follow the numbered steps.

## local-22.9 (Agent run — included for reference)

Agent runs these commands directly on the build box with local SSMS 22.9.

1. Check that no SSMS.exe process is running:
   ```powershell
   Get-Process SSMS -ErrorAction SilentlyContinue
   ```
   If any SSMS process appears, stop and report "blocked: SSMS running (PIDs ...)".

2. Copy `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix` and `tools\compat\Invoke-SmokeInstall.ps1` to the target machine's working directory.

3. Run the install command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixPath SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir artifacts\compat\local-22.9
   ```

4. Run the uninstall command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Mode Uninstall -OutDir artifacts\compat\local-22.9-uninstall
   ```

5. Verify no SSMS.exe processes remain running after uninstall.

6. Collect artifacts from `artifacts\compat\local-22.9\` and `local-22.9-uninstall\` (each must contain `result.json`; plus `ActivityLog.xml` and `VSIXInstaller.log` where produced).

## vm-a-22.3.3 (Owner run)

SSMS 22.3.3 x64 environment.

1. Revert VM to checkpoint `clean-ssms`.

2. Copy `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix` and `tools\compat\Invoke-SmokeInstall.ps1` to `C:\smoke\` on the VM.

3. Run the install command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixPath C:\smoke\SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir C:\smoke\vm-a-22.3.3
   ```

4. Run the uninstall command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Mode Uninstall -OutDir C:\smoke\vm-a-22.3.3-uninstall
   ```

5. Bring back folders `C:\smoke\vm-a-22.3.3\` and `C:\smoke\vm-a-22.3.3-uninstall\` **unchanged** to `C:\Claude\SSMS_Intelis\artifacts\compat\vm-a-22.3.3\` and `…\vm-a-22.3.3-uninstall\`. Each must contain `result.json`; plus `ActivityLog.xml` and `VSIXInstaller.log` where produced.

## vm-b-latest (Owner run — pending confirmation)

SSMS latest (22.10.x) x64 environment. **Pending owner confirmation of a second environment.**

1. Revert VM to checkpoint `clean-ssms`.

2. Copy `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix` and `tools\compat\Invoke-SmokeInstall.ps1` to `C:\smoke\` on the VM.

3. Run the install command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixPath C:\smoke\SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir C:\smoke\vm-b-latest
   ```

4. Run the uninstall command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Mode Uninstall -OutDir C:\smoke\vm-b-latest-uninstall
   ```

5. Bring back folders `C:\smoke\vm-b-latest\` and `C:\smoke\vm-b-latest-uninstall\` **unchanged** to `C:\Claude\SSMS_Intelis\artifacts\compat\vm-b-latest\` and `…\vm-b-latest-uninstall\`. Each must contain `result.json`; plus `ActivityLog.xml` and `VSIXInstaller.log` where produced.

## arm64-latest (Owner run — optional)

Arm64 device with SSMS latest environment. **Optional (O-5).**

1. Revert device to checkpoint `clean-ssms` (if applicable).

2. Copy `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix` and `tools\compat\Invoke-SmokeInstall.ps1` to `C:\smoke\` on the device.

3. Run the install command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixPath C:\smoke\SsmsIntelis.vsix -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Expect Load -OutDir C:\smoke\arm64-latest
   ```

4. Run the uninstall command:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File C:\smoke\Invoke-SmokeInstall.ps1 -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" -VsixId SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3 -Mode Uninstall -OutDir C:\smoke\arm64-latest-uninstall
   ```

5. Bring back folders `C:\smoke\arm64-latest\` and `C:\smoke\arm64-latest-uninstall\` **unchanged** to `C:\Claude\SSMS_Intelis\artifacts\compat\arm64-latest\` and `…\arm64-latest-uninstall\`. Each must contain `result.json`; plus `ActivityLog.xml` and `VSIXInstaller.log` where produced.
