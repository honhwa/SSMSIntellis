# SPIKE-001 owner steps (dev box, SSMS 22.9)

Goal: record which text views SSMS creates for each window kind, so the agent can pick the query-view predicate and attach path.
The extension only logs. It changes no settings and hooks no commands.
Time: about 20 minutes. You need one SQL Server you normally use (any version).

VSIX (already built): `C:\Claude\SSMS_Intelis\spikes\Spike.Attach\bin\Release\Spike.Attach.vsix`
VsixId: `SsmsIntelis.Spike.Attach.2b8e4f61-7a3c-4d95-8e1f-c6b2a0d4e7f3`

## A. Prepare and install
1. Close every SSMS window. Open **Windows PowerShell** (not as admin) and keep this window open until step D.
2. Paste and run as-is. It installs the VSIX, starts SSMS, waits for the load marker, then closes SSMS by itself.
   ```powershell
   $root = 'C:\Claude\SSMS_Intelis'
   $out  = "$root\artifacts\spikes\SPIKE-001\local-22.9"
   $ssms = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release'
   $id   = 'SsmsIntelis.Spike.Attach.2b8e4f61-7a3c-4d95-8e1f-c6b2a0d4e7f3'
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   New-Item -ItemType Directory -Force "$out\scenarios" | Out-Null
   $log = "$env:LOCALAPPDATA\SsmsIntelis\spikes\Spike.Attach.log"
   if (Test-Path $log) { Move-Item $log "$log.$(Get-Date -Format yyyyMMddHHmmss).old" }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixPath "$root\spikes\Spike.Attach\bin\Release\Spike.Attach.vsix" -VsixId $id -ComponentName Spike.Attach -OutDir "$out\smoke-install"
   ```
   Expected: `STATUS: pass`. If not, stop and go to step D (uninstall).
3. Paste and run. It defines `Mark` and starts SSMS with an activity log.
   ```powershell
   $marks = "$out\scenarios\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   Mark 'start'
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\scenarios\ActivityLog.xml`""
   ```

## B. Scenarios
Before each scenario, run `Mark '<number>'` in the PowerShell window (for example `Mark '4'`), then do the steps in SSMS.
Wait about 2 seconds after each window opens. Write anything unexpected in the sheet (section C).

| # | Mark | Do this in SSMS | Expected |
|---|------|-----------------|----------|
| 4 | `Mark '4'` | Connect Object Explorer to your server. Click **New Query**. Type `SELECT 1` | Query tab opens |
| 5 | `Mark '5'` | **File > Open > File**, pick `C:\Claude\SSMS_Intelis\spikes\Spike.Attach\samples\sample.sql`. Connect or cancel the prompt, either is fine | Tab `sample.sql` |
| 6 | `Mark '6'` | In Object Explorer expand a database > Tables. Right-click any table > **Script Table as > SELECT To > New Query Editor Window** | Script tab opens |
| 7 | `Mark '7'` | Click **New Query**. **Query > SQLCMD Mode** (turn it on). Type `:setvar x 1`. Click another tab, then click back | Lines with `:` are highlighted grey |
| 8 | `Mark '8'` | In the scenario 4 tab: **Window > Split**. Click in the lower pane, then the upper pane. Then **Window > Remove Split** | Two panes on the same text |
| 9 | `Mark '9'` | Drag the scenario 4 tab out of SSMS so it floats. Click in it. Then **Window > Dock as Tabbed Document** | Tab floats, then docks again |
| 10 | `Mark '10'` | Close the `sample.sql` tab (don't save). Open the same file again as in step 5. Close it again | Tab closes, reopens, closes |
| 11 | `Mark '11'` | **File > Open > File**, pick `C:\Claude\SSMS_Intelis\spikes\Spike.Attach\samples\sample.txt` | Plain text tab |
| 12 | `Mark '12'` | **View > Output** | Output window shows |
| 13 | `Mark '13'` | In the scenario 4 tab run `SELECT name FROM sys.databases` with **Query > Include Actual Execution Plan** on. On the **Execution plan** tab right-click the plan > **Show Execution Plan XML** | An XML tab opens |
| 14 | `Mark '14'` | Click in the scenario 4 tab. **Query > Results To > Results to Text**. Run `SELECT name FROM sys.databases` again. Click inside the results text | Results show as text |
| 15 | `Mark 'end'` | Nothing | |

## C. Close, collect, observe
16. In SSMS: **File > Exit**. Answer **No** to every save prompt. Wait until SSMS is gone.
17. Paste and run as-is. It copies the logs and creates the observation sheet.
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Copy-Item $log "$out\scenarios\Spike.Attach.log" -Force
   Copy-Item "$env:LOCALAPPDATA\SsmsIntelis\logs\load.log" "$out\scenarios\load.log" -Force
   @('# SPIKE-001 local-22.9 observations',
     '- Date/time:',
     '- SQL Server name used:',
     '- SQL Server version (SELECT @@VERSION, first line):',
     '- Scenarios skipped or failed (number + why):',
     '- Anything unexpected (dialogs, errors, a tab that looked different):',
     '- Split (8): did Window > Split exist and work? yes/no',
     '- Float (9): did the tab float and re-dock? yes/no',
     '- XML plan (13): did an XML tab open? yes/no',
     '- Results to text (14): did results show as text? yes/no') | Set-Content -Encoding UTF8 "$out\observed.md"
   notepad "$out\observed.md"
   ```
18. Fill in `observed.md` (note the server name), save, close Notepad.

## D. Uninstall (always, even after a failure)
19. SSMS must be closed. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixId $id -ComponentName Spike.Attach -Mode Uninstall -OutDir "$out\smoke-uninstall"
   ```
   Expected: `STATUS: pass`. If you opened a new PowerShell window, first re-run the four `$root/$out/$ssms/$id` lines from step 2.

## Artifact list (all under `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-001\local-22.9\`)
- `smoke-install\result.json`
- `smoke-install\VSIXInstaller.log`
- `smoke-install\ActivityLog.xml`
- `scenarios\marks.log`
- `scenarios\Spike.Attach.log`
- `scenarios\load.log`
- `scenarios\ActivityLog.xml`
- `observed.md`
- `smoke-uninstall\result.json`

Then tell the main session "SPIKE-001 owner run done".
