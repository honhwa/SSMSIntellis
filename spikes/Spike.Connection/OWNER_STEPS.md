# SPIKE-003 owner steps (dev box, SSMS 22.9)

Goal: record what SSMS reports as server, database and authentication for each query window, and which event (or poll) notices each change first.
The extension only reads and logs. It opens no SQL connection, changes no settings and hooks no editor commands. It never logs a password (only its length).
Time: about 25 minutes.

VSIX (already built): `C:\Claude\SSMS_Intelis\spikes\Spike.Connection\bin\Release\Spike.Connection.vsix`
VsixId: `SsmsIntelis.Spike.Connection.6e2f8b4a-1d7c-4a39-b5e2-9c4a0f6d3e71`

Instances used in this run:
- **Primary** = `localhost` (default instance). This is where the setup script runs.
- **Secondary** = `localhost\SQL2025` (the other local instance, used for the "second server" step).
- Want it the other way round? Use `localhost\SQL2025` as Primary and `localhost` as Secondary everywhere below, and set `$primary`/`$secondary` in step 3 to match.

**Passwords:** type the `intelis_sql` password only into the SSMS connection dialog. Don't write it into any file, the observation sheet or a chat message. Leave **Remember password** unticked.

## A. Setup (once)
1. Open SSMS the way you normally do. Connect to **Primary** with **Windows Authentication**. Click **New Query**.
   Open `C:\Claude\SSMS_Intelis\spikes\Spike.Connection\setup\SPIKE-003-setup.sql` (**File > Open > File**), then **Execute** (F5).
   Expected: two result grids.
   - Grid 1 has 2 rows (`IntelisA`, `IntelisB`), `marker_table` is filled, `user_exists = 1`, `is_datareader = 1`.
   - Grid 2 has 1 row: `sql_auth_enabled = 1`, `login_disabled = 0`.
   If you get the error "Login intelis_sql does not exist", or `sql_auth_enabled = 0`, or `login_disabled = 1`: stop and tell the main session. The script never changes logins.
   The script is safe to run again.
2. Close every SSMS window (**File > Exit**, answer **No** to save prompts).

## B. Install and start
3. Open **Windows PowerShell** (not as admin) and keep this window open until step D. Paste and run as-is. It installs the VSIX, starts SSMS, waits for the load marker, then closes SSMS by itself.
   ```powershell
   $root = 'C:\Claude\SSMS_Intelis'
   $out  = "$root\artifacts\spikes\SPIKE-003\local-22.9"
   $ssms = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release'
   $id   = 'SsmsIntelis.Spike.Connection.6e2f8b4a-1d7c-4a39-b5e2-9c4a0f6d3e71'
   $primary   = 'localhost'
   $secondary = 'localhost\SQL2025'
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   New-Item -ItemType Directory -Force "$out\scenarios" | Out-Null
   $log = "$env:LOCALAPPDATA\SsmsIntelis\spikes\Spike.Connection.log"
   if (Test-Path $log) { Move-Item $log "$log.$(Get-Date -Format yyyyMMddHHmmss).old" }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixPath "$root\spikes\Spike.Connection\bin\Release\Spike.Connection.vsix" -VsixId $id -ComponentName Spike.Connection -OutDir "$out\smoke-install"
   ```
   Expected: `STATUS: pass`. If not, stop and go to step D (uninstall).
4. Paste and run. It defines `Mark` and starts SSMS with an activity log.
   ```powershell
   $marks = "$out\scenarios\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   Mark ("start primary=$primary secondary=$secondary")
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\scenarios\ActivityLog.xml`""
   ```
   If SSMS opens a connection dialog on startup, click **Cancel**. Close any query tab that opens by itself.

## C. Scenarios
Run the `Mark` command in PowerShell **right before** you do the step in SSMS. After each step, wait until the status bar settles, then **wait 5 more seconds** before the next Mark.
For each step write down what the **status bar at the bottom of the query window** shows (server, login, database, or "Disconnected") in the sheet from step 16. You can fill the sheet at the end if you jot it down on paper.

| # | Mark | Do this in SSMS | Expected status bar |
|---|------|-----------------|---------------------|
| 5 | `Mark 'S1'` | **Object Explorer > Connect > Database Engine**. Server name = Primary (`localhost`), Authentication = **Windows Authentication**. If a certificate error appears, tick **Trust server certificate** and connect again. Expand **Databases**, right-click **IntelisA** > **New Query** | Primary, your Windows login, `IntelisA` |
| 6 | `Mark 'S2'` | In that query tab, change the database dropdown on the toolbar (**Available Databases**) to **IntelisB** | Database changes to `IntelisB` |
| 7 | `Mark 'S3'` | In the same tab type `USE IntelisA;` and press **F5** | Database back to `IntelisA`, dropdown shows `IntelisA` |
| 8 | `Mark 'S4'` | In the same tab: **Query > Connection > Change Connection…**. Server = Primary, Authentication = **SQL Server Authentication**, Login = `intelis_sql`, type the password, **Remember password unticked**. Tick **Trust server certificate** if needed. **Connect** | Primary, `intelis_sql`, some database (write down which) |
| 9 | `Mark 'S5'` | **Object Explorer > Connect > Database Engine**. Server = Secondary (`localhost\SQL2025`), **Windows Authentication**, Connect. Right-click the **server node** `localhost\SQL2025` > **New Query** | Secondary, your Windows login, `master` (or your default database) |
| 10 | `Mark 'S6'` | Click the tab from step 5. Wait 3 seconds. Click the tab from step 9. Wait 3 seconds | Status bar follows the tab you click |
| 11 | `Mark 'S7'` | In the step 9 tab: **Query > Connection > Disconnect** | "Disconnected" |
| 12 | `Mark 'S8'` | In the same tab: **Query > Connection > Connect…**. Server = Secondary, **Windows Authentication**, Connect | Secondary, your Windows login, a database (write down which) |
| 13 | `Mark 'S9'` | **File > New > Database Engine Query**. In the connection dialog click **Cancel** | A query tab with no connection ("Disconnected" or empty status bar). If no tab opens, write that down |
| 14 | `Mark 'S10'` | Click the tab from step 5 (the `intelis_sql` one). Wait 3 seconds | Primary, `intelis_sql`, database from step 8 |
| 15 | `Mark 'end'` | Nothing | |

## D. Close, collect, observe, uninstall
16. In SSMS: **File > Exit**. Answer **No** to every save prompt. Wait until SSMS is gone. Then paste and run as-is. It copies the logs and creates the observation sheet.
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Copy-Item $log "$out\scenarios\Spike.Connection.log" -Force
   Copy-Item "$env:LOCALAPPDATA\SsmsIntelis\logs\load.log" "$out\scenarios\load.log" -Force
   @('# SPIKE-003 local-22.9 observations',
     '(No passwords in this file.)',
     '- Date/time:',
     "- Primary instance used: $primary",
     "- Secondary instance used: $secondary",
     '- Setup script (step 1): grid 1 two rows with user_exists=1 and is_datareader=1? yes/no',
     '- Windows login name shown in the status bar (e.g. DOMAIN\user):',
     '',
     '| Step | Server (status bar) | Database (status bar) | Login (status bar) | Connected? | Notes (dialogs, errors, surprises) |',
     '|------|---------------------|-----------------------|--------------------|------------|-------------------------------------|',
     '| S1 | | | | | |',
     '| S2 | | | | | |',
     '| S3 | | | | | |',
     '| S4 | | | | | |',
     '| S5 | | | | | |',
     '| S6 (tab from S5 clicked last) | | | | | |',
     '| S7 | | | | | |',
     '| S8 | | | | | |',
     '| S9 | | | | | did a tab open? yes/no |',
     '| S10 | | | | | |',
     '',
     '- Did Trust server certificate have to be ticked? Which steps:',
     '- Steps skipped or failed (number + why):',
     '- Anything unexpected (error dialogs, SSMS slow or frozen, a tab that looked different):') | Set-Content -Encoding UTF8 "$out\observed.md"
   notepad "$out\observed.md"
   ```
17. Fill in `observed.md`, save, close Notepad.
18. Uninstall (always, even after a failure). SSMS must be closed. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixId $id -ComponentName Spike.Connection -Mode Uninstall -OutDir "$out\smoke-uninstall"
   ```
   Expected: `STATUS: pass`. If you opened a new PowerShell window, first re-run the `$root/$out/$ssms/$id` lines from step 3.

The databases `IntelisA`/`IntelisB` and the `intelis_sql` users can stay; later spikes (SPIKE-004) may reuse them.

## Artifact list (all under `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-003\local-22.9\`)
- `smoke-install\result.json`
- `smoke-install\VSIXInstaller.log`
- `smoke-install\ActivityLog.xml`
- `scenarios\marks.log`
- `scenarios\Spike.Connection.log`
- `scenarios\load.log`
- `scenarios\ActivityLog.xml`
- `observed.md`
- `smoke-uninstall\result.json`

Then tell the main session "SPIKE-003 owner run done".
