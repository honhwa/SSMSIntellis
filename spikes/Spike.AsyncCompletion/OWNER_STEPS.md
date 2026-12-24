# SPIKE-006 owner steps (dev box, SSMS 22.9)

Goal: find out whether a VS async completion list (`IAsyncCompletionSource`) works in SSMS query windows next to native IntelliSense: double popup, Ctrl+Space, per-item Tab/Enter commit, filter latency, theming, Copilot.
The extension adds a list of 5,000 fake items (`Item0000`...`Item4999`) to T-SQL query windows, a no-op command filter, and a **Tools > Spike AsyncCompletion** menu. It changes no settings.
Time: about 40 minutes. You need one SQL Server you normally use (any version).

VSIX (already built): `C:\Claude\SSMS_Intelis\spikes\Spike.AsyncCompletion\bin\Release\Spike.AsyncCompletion.vsix`
VsixId: `SsmsIntelis.Spike.AsyncCompletion.1f8b6d4c-7e5a-4c93-a0b7-6a2c5d3f9e48`

**Menu** (Tools > Spike AsyncCompletion, mouse only; a check mark means on). Defaults after every SSMS start:

| Menu item | Default |
|---|---|
| No-op command filter attached (toggle) | on |
| Spike completion source active (toggle) | on |
| Ctrl+Space triggers async session (toggle, needs filter) | off |
| Disallowed Tab/Enter passes key through (toggle) | off |
| Dump state to log | (action) |

**Screenshots:** press Win+Shift+S, select the SSMS window area including the list, click the notification, **Save as** into `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-006\local-22.9\screenshots\` with the exact name given.

**Between typing cases**, to get a clean line: press **Esc** twice, then **End**, then **Enter**. (Enter with a list open would commit.)

## A. Prepare and install
1. Close every SSMS window. Open **Windows PowerShell** (not as admin) and keep this window open until step D.
2. Paste and run as-is. It installs the VSIX, starts SSMS, waits for the load marker, then closes SSMS by itself.
   ```powershell
   $root = 'C:\Claude\SSMS_Intelis'
   $out  = "$root\artifacts\spikes\SPIKE-006\local-22.9"
   $ssms = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release'
   $id   = 'SsmsIntelis.Spike.AsyncCompletion.1f8b6d4c-7e5a-4c93-a0b7-6a2c5d3f9e48'
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   New-Item -ItemType Directory -Force "$out\scenarios", "$out\screenshots" | Out-Null
   $log = "$env:LOCALAPPDATA\SsmsIntelis\spikes\Spike.AsyncCompletion.log"
   if (Test-Path $log) { Move-Item $log "$log.$(Get-Date -Format yyyyMMddHHmmss).old" }
   Copy-Item "$root\spikes\Spike.AsyncCompletion\observed.template.md" "$out\observed.md"
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixPath "$root\spikes\Spike.AsyncCompletion\bin\Release\Spike.AsyncCompletion.vsix" -VsixId $id -ComponentName Spike.AsyncCompletion -OutDir "$out\smoke-install"
   ```
   Expected: `STATUS: pass`. If not, stop and go to step D (uninstall).
3. Paste and run. It defines `Mark`, starts SSMS with an activity log, and opens the observation sheet.
   ```powershell
   $marks = "$out\scenarios\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   Mark 'start'
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\scenarios\ActivityLog.xml`""
   notepad "$out\observed.md"
   ```
4. In SSMS connect Object Explorer to your server. Fill the header lines of `observed.md` (server, Copilot, theme at start). Keep Notepad open and answer each section right after its scenario.

## B. Scenarios
Before each scenario run the `Mark` line in PowerShell, then do the steps in SSMS. Wait about 2 seconds whenever a list could appear.

| # | Mark | Do this in SSMS | Expected / what to look at |
|---|------|-----------------|----------------------------|
| 1 | `Mark '1'` | Click **New Query**. Type `Item` slowly | A list with `Item0000`, `Item0001`... with small icons and `tab+enter` / `tab` / `enter` on the right. Esc. Sheet section 1 |
| 2 | `Mark '2'` | New line: type `SELECT Item`, wait 2 s. Screenshot `s02-item-filter-on.png`. Press Down 3 times. Esc Esc, End, Enter. Type `SELECT * FROM sys.`, wait 2 s, screenshot `s02-sys-filter-on.png`. Esc Esc, End, Enter. Type `SELEC 1`, wait 3 s | Count popup windows; are native entries mixed into the spike list; which list moves on Down; red squiggle under `SELEC`. Delete the `SELEC 1` line. Sheet section 2 |
| 3 | `Mark '3'` | **Tools > Spike AsyncCompletion > No-op command filter attached** (check mark goes away). Repeat scenario 2 with screenshots `s03-item-filter-off.png`, `s03-sys-filter-off.png` (skip the `SELEC 1` part). Then click the same menu item again (check mark back) | Sheet section 3 |
| 4 | `Mark '4'` | **Tools > Spike AsyncCompletion > Spike completion source active** (check mark goes away). New line: `SELECT Item`, wait 2 s, Esc Esc, End, Enter. `SELECT * FROM sys.`, wait 2 s, screenshot `s04-sys-source-off.png`. Esc Esc, End, Enter. Click the menu item again (check mark back) | Native-only baseline. Sheet section 4 |
| 5 | `Mark '5'` | Empty line: press **Ctrl+Space**, screenshot `s05-ctrlspace-empty-forward.png`, Esc Esc. Type `Ite`, Esc, Ctrl+Space, screenshot `s05-ctrlspace-ite-forward.png`. Esc Esc, End, Enter | Which list(s) Ctrl+Space opens when the LS gets it. Sheet section 5 |
| 6 | `Mark '6'` | **Tools > Spike AsyncCompletion > Ctrl+Space triggers async session** (check mark on). Repeat scenario 5 with screenshots `s06-ctrlspace-empty-trigger.png`, `s06-ctrlspace-ite-trigger.png`. Click the menu item again (check mark off) | Sheet section 6 |
| 7 | `Mark '7'` | Commit cases 7a...7i from the sheet, each on a clean line. Type the text exactly (for `Item0000` type all 8 characters), wait 1 s so the list shows the item selected, then press the key. 7g: type `Item000` (Item0000 is selected), press Space. 7h: type `Item000`, press Down twice (Item0002 selected), press Space. 7i: type `Item000`, double-click `Item0001` | Fill the table in section 7 (final line text, list open or not) |
| 8 | `Mark '8'` | **Tools > Spike AsyncCompletion > Disallowed Tab/Enter passes key through** (check mark on). Cases 8a and 8b. Click the menu item again (check mark off) | Section 8 |
| 9 | `Mark '9'` | Latency run. Click **New Query** (fresh tab). Menu: filter on, source on, Ctrl+Space off (defaults). Repeat **25 times** at your normal typing speed: type `Item49`, press **Backspace**, press **Esc** twice, press **Enter**. Then run `Mark '9-end'` | Each repetition leaves `Item4` on its own line. Section 9 |
| 10 | `Mark '10'` | Theme. In the scenario 9 tab, new line, type `Item00`, wait until the list shows and the description tooltip of `Item0000` appears (wait 2 s, or press Down then Up). Screenshot `s10-theme-<Theme>.png` (for example `s10-theme-Dark.png`). Esc Esc. **Tools > Options**, search `theme`, pick Dark if you are on Light (or Light if you are on Dark), OK. Repeat the list + screenshot with the other name. Then **set the theme back to the start value** and confirm it in the sheet | Section 10. The spike never changes the theme; you do, and you restore it |
| 11 | `Mark '11'` | Copilot, only if ghost text appears on your box. New line: type `SELECT * FROM sys.` and wait for grey ghost text; screenshot `s11-copilot-ghost.png`; press Tab (list closed). Undo with Ctrl+Z. Again wait for ghost text, then type ` Item` so the spike list opens while ghost text was shown; screenshot `s11-copilot-with-list.png`; press Tab | Section 11. Skip if no ghost text: write "no ghost text" |
| 12 | `Mark '12'` | **Tools > Spike AsyncCompletion > Dump state to log**. Then `Mark 'end'` | Nothing visible |

## C. Close, collect
13. In SSMS: **File > Exit**. Answer **No** to every save prompt. Wait until SSMS is gone. Save and close `observed.md`.
14. Paste and run as-is. It copies the logs.
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Copy-Item $log "$out\scenarios\Spike.AsyncCompletion.log" -Force
   Copy-Item "$env:LOCALAPPDATA\SsmsIntelis\logs\load.log" "$out\scenarios\load.log" -Force
   Get-ChildItem "$out\screenshots" | Select-Object Name
   ```
   Expected: the screenshot names from section B.

## D. Uninstall (always, even after a failure)
15. SSMS must be closed. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixId $id -ComponentName Spike.AsyncCompletion -Mode Uninstall -OutDir "$out\smoke-uninstall"
   ```
   Expected: `STATUS: pass`. If you opened a new PowerShell window, first re-run the four `$root/$out/$ssms/$id` lines from step 2.

## Artifact list (all under `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-006\local-22.9\`)
- `smoke-install\result.json`
- `smoke-install\VSIXInstaller.log`
- `smoke-install\ActivityLog.xml`
- `scenarios\marks.log`
- `scenarios\Spike.AsyncCompletion.log` (the agent computes latency from it with `spikes\Spike.AsyncCompletion\Get-CompletionLatency.ps1` into `latency.txt`)
- `scenarios\load.log`
- `scenarios\ActivityLog.xml`
- `screenshots\s02-item-filter-on.png`, `s02-sys-filter-on.png`, `s03-item-filter-off.png`, `s03-sys-filter-off.png`, `s04-sys-source-off.png`, `s05-ctrlspace-empty-forward.png`, `s05-ctrlspace-ite-forward.png`, `s06-ctrlspace-empty-trigger.png`, `s06-ctrlspace-ite-trigger.png`, `s10-theme-Dark.png`, `s10-theme-Light.png` (use your theme names), optional `s11-copilot-ghost.png`, `s11-copilot-with-list.png`
- `observed.md`
- `smoke-uninstall\result.json`

Then tell the main session "SPIKE-006 owner run done".
