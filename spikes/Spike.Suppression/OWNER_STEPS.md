# SPIKE-002 owner steps (dev box, SSMS 22.9)

Goal: find the first way to stop the native T-SQL member list (the IntelliSense completion list) from popping up while error squiggles, quick info and parameter help keep working. Rungs are tried in order: R1 (command level), R2 (MEF interception), R3 (auto-list setting, second session only if the agent asks).
The extension changes no settings in session 1. It only hooks commands in T-SQL query windows, and only after you pick a rung from its menu. It starts in **Passthrough** (normal SSMS behavior).
You need: one SQL Server you normally use, a screen recorder that can record at **60 fps** (OBS, or Xbox Game Bar set to 60 fps), and the Snipping Tool for screenshots.
Time: session 1 about 75 minutes. Session 2 (R3) about 30 minutes, only when requested.

VSIX (already built): `C:\Claude\SSMS_Intelis\spikes\Spike.Suppression\bin\Release\Spike.Suppression.vsix`
VsixId: `SsmsIntelis.Spike.Suppression.4d7a1c3e-9b2f-4e85-a6c0-7f3e2d1b9a54`
Spike menu (mouse only, no shortcuts): **Tools > Spike Suppression >** `Passthrough (toggle)`, `Rung R1 (command + dismiss)`, `Rung R2 (MEF interception)`, `Rung R3 (auto-list setting, needs enableR3)`, `Per-key diagnostics (toggle)`, `Probe command chain now`, `Dump state to log`. The status bar shows `Spike.Suppression: <mode>` after each menu click. Other status messages can overwrite it later. That is normal.

Never use the keyboard to open the spike menu. Use the mouse only, so the menu cannot interfere with the keystroke scenarios.

---

# Session 1: baseline, R1, R2

## A. Prepare and install
1. Close every SSMS window. Open **Windows PowerShell** (not as admin) and keep it open until section F.
2. Paste and run as-is. The script moves any old spike log and config file aside, saves the "before" settings snapshot for S5, installs the VSIX, starts SSMS, waits for the load marker, then closes SSMS by itself.
   ```powershell
   $session = 'session1'
   $root = 'C:\Claude\SSMS_Intelis'
   $base = "$root\artifacts\spikes\SPIKE-002\local-22.9"
   $out  = "$base\$session"
   $ssms = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release'
   $id   = 'SsmsIntelis.Spike.Suppression.4d7a1c3e-9b2f-4e85-a6c0-7f3e2d1b9a54'
   $sp   = "$env:LOCALAPPDATA\SsmsIntelis\spikes"
   $log  = "$sp\Spike.Suppression.log"
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   New-Item -ItemType Directory -Force "$out", "$base\recordings", "$base\screenshots" | Out-Null
   $stamp = Get-Date -Format yyyyMMddHHmmss
   if (Test-Path $log) { Move-Item $log "$log.$stamp.old" }
   if (Test-Path "$sp\Spike.Suppression.config") { Move-Item "$sp\Spike.Suppression.config" "$sp\Spike.Suppression.config.$stamp.old" }
   function Save-S5([string]$dir, [string]$name) {
     $o = New-Object System.Collections.Generic.List[string]
     Get-ChildItem "$env:LOCALAPPDATA\Microsoft\SSMS" -Recurse -File -Filter '*.json' -ErrorAction SilentlyContinue |
       Where-Object { $_.Name -like '*settings*' -and $_.FullName -notlike '*ComponentModelCache*' } | Sort-Object FullName | ForEach-Object {
         $o.Add("file=$($_.FullName) sha256=$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)")
         Select-String -Path $_.FullName -Pattern 'autoListMembers|showCompletionOnTyping|languages\.sql' | ForEach-Object { $o.Add("  match: " + $_.Line.Trim()) } }
     Get-ChildItem ([Environment]::GetFolderPath('MyDocuments')) -Directory -Filter '*Management Studio*' -ErrorAction SilentlyContinue |
       Get-ChildItem -Recurse -File -Filter '*.vssettings' -ErrorAction SilentlyContinue | Sort-Object FullName | ForEach-Object {
         $o.Add("file=$($_.FullName) sha256=$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)")
         Select-String -Path $_.FullName -Pattern 'AutoListMembers' -AllMatches | ForEach-Object { foreach ($m in $_.Matches) { $s = [Math]::Max(0, $m.Index - 120); $o.Add("  match: " + $_.Line.Substring($s, [Math]::Min(300, $_.Line.Length - $s))) } } }
     $o.Add("r3SnapshotFileExists=" + (Test-Path "$env:LOCALAPPDATA\SsmsIntelis\spikes\Spike.Suppression.r3-snapshot.txt"))
     $o | Set-Content -Encoding UTF8 "$dir\s5-$name.txt"; "saved $dir\s5-$name.txt"
   }
   Save-S5 $out 'before'
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixPath "$root\spikes\Spike.Suppression\bin\Release\Spike.Suppression.vsix" -VsixId $id -ComponentName Spike.Suppression -OutDir "$base\smoke-install-$session"
   ```
   Expected: `STATUS: pass`. If not, stop and go to section F (uninstall).
3. Paste and run. It defines the `Mark` and `M` helpers and starts SSMS with an activity log.
   ```powershell
   $marks = "$out\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   $sec = 'P0'
   function M([int]$n) { Mark ("{0}-{1:D2}" -f $sec, $n) }
   Mark 'start'
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\ActivityLog.xml`""
   ```

## B. Prepare SSMS (not recorded)
4. Connect Object Explorer to your server. Click **New Query**. In the database drop-down of the toolbar pick `master`.
5. **Tools > Options**. Type `Auto list members` in the search box. Take a screenshot of the Transact-SQL (or SQL) entry and save it as `screenshots\options-before.png`. Click **Cancel**. Don't change anything.
   If "Auto list members" is **not** checked, stop here and tell the main session. The baseline would show no native lists.
6. Check that the menu **Tools > Spike Suppression** exists. Don't click any item yet.

## The 20 keystroke scenarios (used by sections C, D, E and G)
Rules for every scenario:
- Before a scenario, switch to PowerShell and run `M <number>` (for example `M 7`). Then click at the end of the text in the query window.
- Start each scenario on a new empty line: press **Esc**, **Ctrl+End**, **Enter**, **Enter**.
- "wait 2 s" means take your hands off the keyboard and count to two.
- In the "Expected" column, **P0** means Passthrough, the baseline. **R** means R1, R2 or R3 is active.

| # | Keys to press (type the text exactly) | Expected P0 | Expected R (the S1 check) |
|---|---|---|---|
| 01 | `SELECT * FROM dbo.` wait 2 s | Member list opens after the dot | Text typed, no list in any frame |
| 02 | `SELECT * FROM Sy` wait 2 s | List opens while typing the letters | Text typed, no list |
| 03 | `EXEC sp_` wait 2 s | List opens | No list |
| 04 | `USE ` (with the space) then `m`, wait 2 s | List of databases opens | No list |
| 05 | `SELECT name FROM sys.objects`, then press **Left** 4 times, then **Ctrl+Space**, wait 2 s | List opens at the caret | No list, text unchanged |
| 06 | On the empty line press **Ctrl+J**, wait 2 s | List opens | No list |
| 07 | `SELECT * FROM sys.` wait 2 s, **Backspace** once (removes the dot), wait 2 s, type `.` wait 2 s | List opens and closes, opens again | No list at any point |
| 08 | As fast as you can (at least 10 characters per second, no pauses): `SELECT name FROM sys.tables WHERE name LIKE 'a%';` then wait 2 s | Lists flash while typing | No list in any frame, text exactly as typed |
| 09 | `SELECT * FROM master.sys.` wait 2 s | List opens after each dot | No list |
| 10 | `SELECT * FROM sys.objects AS o WHERE o.` wait 2 s | Column list opens | No list |
| 11 | `DECLARE @abc int; SELECT @` wait 2 s | List with `@abc` may open | No list |
| 12 | `SELECT * FROM ` (with the space) then **Ctrl+Space**, wait 2 s | List opens | No list |
| 13 | `SELECT * FROM sys.` wait 1 s, **Esc**, then **Ctrl+J**, wait 2 s | List opens, closes, opens | No list |
| 14 | `SELECT * FROM [sys].` wait 2 s | List opens | No list |
| 15 | `-- see sys.` wait 2 s | Usually no list (comment) | No list |
| 16 | `SELECT 'sys.` wait 2 s, then `';` | Usually no list (string) | No list |
| 17 | `SELECT * FROM sys.ob` then **Enter** immediately, wait 2 s | List item may be committed | New line, no list, no item inserted |
| 18 | `SELECT * FROM sys.ob` then **Tab** immediately, wait 2 s | List item may be committed | Tab inserted, no list |
| 19 | `SELECT DATEADD(` wait 2 s, then `day, 1, GETDATE())` | Parameter tip may show | Parameter tip may show (that is allowed), no member list |
| 20 | At normal speed: `SELECT t.name, c.name FROM sys.tables AS t JOIN sys.columns AS c ON c.object_id = t.object_id;` wait 2 s | Lists open along the way | No list |

## Checks used in every rung section
- **S2 squiggles:** **File > Open > File** `C:\Claude\SSMS_Intelis\spikes\Spike.Suppression\samples\S2-squiggles.sql`. Connect to your server and pick `master`. Wait 5 s. Both `SELEC 1;` and `dbo.NoSuchTable` must show a red squiggle. Take a screenshot `screenshots\S2-<rung>.png`. Close the tab without saving.
- **S3 quick info / parameter help:** in the query window with the scenarios, hover the mouse over `sys.objects` (scenario 05) for 2 s. A tooltip should appear: screenshot `screenshots\S3-<rung>-quickinfo.png`. Then click inside the parentheses of `DATEADD(` (scenario 19) and press **Ctrl+Shift+Space**. A parameter tip should appear: screenshot `screenshots\S3-<rung>-paraminfo.png`. Press **Esc**.
- **Latency (S6):** the menu item **Tools > Spike Suppression > Per-key diagnostics (toggle)** turns diagnostics off. The status bar then shows `(diagnostics off)`. Run `Mark '<rung>-latency'`. Click **New Query**. Type the three lines from `C:\Claude\SSMS_Intelis\spikes\Spike.Suppression\samples\latency-text.txt` by hand (open the file in Notepad next to SSMS; don't paste). Then use the same menu item again to turn diagnostics back on. Close that query tab without saving.

## C. Baseline: Passthrough (P0)
7. In PowerShell run `$sec = 'P0'; Mark 'P0-begin'`. The status bar should show `Spike.Suppression: Passthrough`; if not, click **Tools > Spike Suppression > Dump state to log** once to see it.
8. Start the 60 fps recording of the whole screen. Save it as `recordings\P0-baseline-scenarios.mp4`.
9. Click into the query window from step 4. Do scenarios 01 to 20.
10. Stop the recording.
11. Do **S2** (screenshot `S2-P0.png`), **S3** (`S3-P0-quickinfo.png`, `S3-P0-paraminfo.png`) and **Latency** (`Mark 'P0-latency'`).
12. **Tools > Spike Suppression > Probe command chain now**, then **Dump state to log**. Run `Mark 'P0-end'`.

## D. Rung R1 (command filter + dismiss after typing)
13. In PowerShell run `$sec = 'R1'; Mark 'R1-begin'`. Click **Tools > Spike Suppression > Rung R1 (command + dismiss)**. The status bar shows `Spike.Suppression: R1`.
14. Click **New Query** and pick `master` (a fresh window for R1). Start the recording `recordings\R1-scenarios.mp4`.
15. Do scenarios 01 to 20. Stop the recording.
16. In PowerShell run `notepad "$base\checklist.md"` and fill in the R1 column of the S1 table now, while you remember. Save and close Notepad.
17. Do **S2** (`S2-R1.png`) and **S3** (`S3-R1-quickinfo.png`, `S3-R1-paraminfo.png`).
18. **S4 toggle:** start the recording `recordings\R1-S4-toggle.mp4`. Run `Mark 'R1-S4'`.
    a. Click **Tools > Spike Suppression > Passthrough (toggle)**. The status bar shows `Passthrough`. Do scenarios **01** and **06**. The native list must open again, without a restart.
    b. Click **Tools > Spike Suppression > Passthrough (toggle)** again. The status bar shows `R1`. Do scenarios **01** and **06**. There must be no list.
    Stop the recording.
19. Do **Latency** (`Mark 'R1-latency'`). Then **Probe command chain now**, **Dump state to log**, and `Mark 'R1-end'`.

## E. Rung R2 (MEF interception)
20. In PowerShell run `$sec = 'R2'; Mark 'R2-begin'`. Click **Tools > Spike Suppression > Rung R2 (MEF interception)**. The status bar shows `R2`.
21. Click **New Query** and pick `master`. Start the recording `recordings\R2-scenarios.mp4`. Do scenarios 01 to 20. Stop the recording.
22. Do **S2** (`S2-R2.png`) and **S3** (`S3-R2-quickinfo.png`, `S3-R2-paraminfo.png`).
23. **S4 toggle:** the same as step 18, with the recording `recordings\R2-S4-toggle.mp4`, `Mark 'R2-S4'`, and the status bar showing `R2` after the second toggle.
24. Do **Latency** (`Mark 'R2-latency'`). Then **Probe command chain now**, **Dump state to log**, `Mark 'R2-end'`.
25. Click **Tools > Spike Suppression > Passthrough (toggle)** so the status bar shows `Passthrough`. **Tools > Options**, search `Auto list members`, screenshot `screenshots\options-after.png`, **Cancel**. **File > Exit**. Answer **No** to every save prompt. Wait until SSMS is gone.

## E2. Collect (session 1)
26. Paste and run as-is. It copies the logs, saves the "after" S5 snapshot and its diff, runs the latency report and opens the checklist.
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Copy-Item $log "$out\Spike.Suppression.log" -Force
   Copy-Item "$env:LOCALAPPDATA\SsmsIntelis\logs\load.log" "$out\load.log" -Force
   Save-S5 $out 'after'
   $b = Get-Content "$out\s5-before.txt"; $a = Get-Content "$out\s5-after.txt"
   $d = Compare-Object $b $a | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" }
   if (-not $d) { $d = 'NO DIFFERENCES' }
   $d | Set-Content -Encoding UTF8 "$out\s5-diff.txt"; Get-Content "$out\s5-diff.txt"
   & "$root\spikes\Spike.Suppression\Get-TypecharLatency.ps1" -LogPath "$out\Spike.Suppression.log" -OutFile "$out\latency.txt"
   notepad "$base\checklist.md"
   ```
27. Fill in `checklist.md` (session 1 sections), save, close Notepad. A changed hash in `s5-diff.txt` with no changed `match:` line may come from other settings. Note it in the checklist; the agent checks it.

## F. Uninstall (always, even after a failure)
28. SSMS must be closed. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixId $id -ComponentName Spike.Suppression -Mode Uninstall -OutDir "$base\smoke-uninstall-$session"
   ```
   Expected: `STATUS: pass`. If you opened a new PowerShell window, first re-run the variable lines and the `Save-S5` function from step 2 (everything above `Save-S5 $out 'before'`).

## Session 1 artifact list (under `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-002\local-22.9\`)
- `smoke-install-session1\result.json`, `smoke-install-session1\VSIXInstaller.log`, `smoke-install-session1\ActivityLog.xml`
- `session1\marks.log`, `session1\Spike.Suppression.log`, `session1\load.log`, `session1\ActivityLog.xml`
- `session1\s5-before.txt`, `session1\s5-after.txt`, `session1\s5-diff.txt`, `session1\latency.txt`
- `recordings\P0-baseline-scenarios.mp4`, `recordings\R1-scenarios.mp4`, `recordings\R1-S4-toggle.mp4`, `recordings\R2-scenarios.mp4`, `recordings\R2-S4-toggle.mp4`
- `screenshots\options-before.png`, `screenshots\options-after.png`, `screenshots\S2-P0.png`, `screenshots\S2-R1.png`, `screenshots\S2-R2.png`, `screenshots\S3-P0-quickinfo.png`, `screenshots\S3-P0-paraminfo.png`, `screenshots\S3-R1-quickinfo.png`, `screenshots\S3-R1-paraminfo.png`, `screenshots\S3-R2-quickinfo.png`, `screenshots\S3-R2-paraminfo.png`
- `checklist.md`
- `smoke-uninstall-session1\result.json`

Then tell the main session "SPIKE-002 session 1 done".

---

# Session 2: R3 (only when the agent or main session asks for it)

R3 temporarily turns off the T-SQL "Auto list members" preference and restores it. Error squiggles and IntelliSense itself are never touched. The value is saved to a snapshot file before the change, restored when you leave R3 or exit SSMS, and restored at the next SSMS start if SSMS crashed. Session 2 checks the restore (S5) three ways: the spike log (`RESTORE_OK=1`), the Options screenshots, and the settings-file diff. The restore compares both the value and whether it was explicitly saved. If the option was on its default before, SSMS offers no way to "un-save" it. The log then shows `RESTORE_OK=0 reason=persisted-state-not-restorable` even though the check box looks the same, and S5 counts as FAIL. Only an R3 run can hit this.

## G. Prepare and install
29. Close every SSMS window. Paste the step 2 block into PowerShell, change its first line to `$session = 'session2'`, and run it. Expected `STATUS: pass`.
30. Paste and run. It turns on the R3 switch (the config file is read at SSMS start), defines the helpers and starts SSMS.
   ```powershell
   New-Item -ItemType Directory -Force $sp | Out-Null
   Set-Content -Encoding ASCII "$sp\Spike.Suppression.config" -Value 'enableR3=true'
   $marks = "$out\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   $sec = 'R3'
   function M([int]$n) { Mark ("{0}-{1:D2}" -f $sec, $n) }
   Mark 'start'
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\ActivityLog.xml`""
   ```
31. Connect Object Explorer, **New Query**, pick `master`. **Tools > Options**, search `Auto list members`, screenshot `screenshots\R3-options-before.png`, **Cancel**.

## H. Rung R3
32. `Mark 'R3-begin'`. Click **Tools > Spike Suppression > Rung R3 (auto-list setting, needs enableR3)**. If the item is greyed out, the config was not read: exit SSMS, check step 30, start again. Wait 3 s.
33. **Tools > Options**, search `Auto list members`: screenshot `screenshots\R3-options-during.png` (expected: unchecked). Click **Cancel**. Never click OK here.
34. **New Query**, pick `master`. Recording `recordings\R3-scenarios.mp4`. Scenarios 01 to 20. Stop the recording.
35. **S2** (`S2-R3.png`) and **S3** (`S3-R3-quickinfo.png`, `S3-R3-paraminfo.png`).
36. **S4 toggle:** as step 18, with the recording `recordings\R3-S4-toggle.mp4` and `Mark 'R3-S4'`. After the first toggle (Passthrough) wait 3 s before scenario 01. After the second toggle (R3) wait 3 s before scenario 01.
37. **Latency** (`Mark 'R3-latency'`). **Probe command chain now**, **Dump state to log**.
38. **Restore check:** click **Tools > Spike Suppression > Passthrough (toggle)**. Wait 3 s. **Tools > Options**, search `Auto list members`: screenshot `screenshots\R3-options-after-restore.png` (expected: the same as before). **Cancel**. **Dump state to log**. `Mark 'R3-end'`.
39. **File > Exit**, **No** to save prompts. Start SSMS again **without** the spike config. Paste and run:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Move-Item "$sp\Spike.Suppression.config" "$sp\Spike.Suppression.config.session2.old" -Force
   Mark 'restart-check'
   Start-Process "$ssms\Common7\IDE\SSMS.exe"
   ```
   **Tools > Options**, search `Auto list members`: screenshot `screenshots\R3-options-after-restart.png` (expected: the same as before). **Cancel**. **File > Exit**.

## I. Collect (session 2), then uninstall
40. Run the step 26 block **unchanged** (`$out` still points to session2). Fill in the session 2 part of `checklist.md`.
41. Run the step 28 uninstall block. Expected `STATUS: pass`.

## Session 2 artifact list (under `...\SPIKE-002\local-22.9\`)
- `session2\marks.log`, `session2\Spike.Suppression.log`, `session2\load.log`, `session2\ActivityLog.xml`, `session2\s5-before.txt`, `session2\s5-after.txt`, `session2\s5-diff.txt`, `session2\latency.txt`
- `recordings\R3-scenarios.mp4`, `recordings\R3-S4-toggle.mp4`
- `screenshots\R3-options-before.png`, `screenshots\R3-options-during.png`, `screenshots\R3-options-after-restore.png`, `screenshots\R3-options-after-restart.png`, `screenshots\S2-R3.png`, `screenshots\S3-R3-quickinfo.png`, `screenshots\S3-R3-paraminfo.png`
- `checklist.md` (updated), `smoke-install-session2\result.json`, `smoke-install-session2\VSIXInstaller.log`, `smoke-install-session2\ActivityLog.xml`, `smoke-uninstall-session2\result.json`

Then tell the main session "SPIKE-002 session 2 done".
