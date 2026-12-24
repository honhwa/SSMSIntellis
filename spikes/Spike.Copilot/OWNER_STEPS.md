# SPIKE-005 owner steps (dev box, SSMS 22.9)

Goal: find out whether the extension can see Copilot ghost text and Next Edit Suggestions (NES) in a T-SQL query window, and who gets the Tab key. When our (fake) popup is open, we take Tab and hide the ghost text. When it is closed, Tab must reach Copilot untouched.
The extension hooks commands only in T-SQL query windows. It starts with **our popup closed**, so SSMS and Copilot behave normally until you use its menu. It changes no settings. **You** change three settings in this run (Copilot sign-in, inline suggestion options, one keyboard shortcut). Section F puts the shortcut back.
The spike log never contains suggestion text or your code. It only holds lengths, counts and flags.
You need: a GitHub account with Copilot, one SQL Server you normally use (any database is fine), and the Snipping Tool.
Time: about 45 minutes.

VSIX (already built): `C:\Claude\SSMS_Intelis\spikes\Spike.Copilot\bin\Release\Spike.Copilot.vsix`
VsixId: `SsmsIntelis.Spike.Copilot.9c6e4a2b-5d3f-4b71-8c95-4e8a3b1d7f26`
Spike menu (mouse only, no shortcuts): **Tools > Spike Copilot >** `Our popup open (toggle)`, `Commit key: Tab`, `Commit key: Enter`, `Commit key: Tab and Enter`, `Key-route diagnostics (toggle)`, `Dismiss suggestion in active query (API test)`, `Probe command chain now`, `Dump state to log`.
After each click the status bar shows `Spike.Copilot: popup OPEN|closed, commit Tab|Enter|Both`. Other messages may overwrite it later. That is normal.

Never open the spike menu with the keyboard. Clicking a menu moves focus away from the editor, so **always click back into the query window** before you type.

---

## A. Install and start
1. Close every SSMS window. Open **Windows PowerShell** (not as admin) and keep it open until section H.
2. Paste and run as-is. It moves an old spike log aside, installs the VSIX, starts SSMS, waits for the load marker, then closes SSMS by itself.
   ```powershell
   $root = 'C:\Claude\SSMS_Intelis'
   $out  = "$root\artifacts\spikes\SPIKE-005\local-22.9"
   $ssms = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release'
   $id   = 'SsmsIntelis.Spike.Copilot.9c6e4a2b-5d3f-4b71-8c95-4e8a3b1d7f26'
   $log  = "$env:LOCALAPPDATA\SsmsIntelis\spikes\Spike.Copilot.log"
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   New-Item -ItemType Directory -Force "$out\scenarios", "$out\screenshots" | Out-Null
   if (Test-Path $log) { Move-Item $log "$log.$(Get-Date -Format yyyyMMddHHmmss).old" }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixPath "$root\spikes\Spike.Copilot\bin\Release\Spike.Copilot.vsix" -VsixId $id -ComponentName Spike.Copilot -OutDir "$out\smoke-install"
   ```
   Expected: `STATUS: pass`. If not, stop and go to section H (uninstall).
3. Paste and run. It defines `Mark`, creates the observation sheet and starts SSMS with an activity log.
   ```powershell
   $marks = "$out\scenarios\marks.log"
   function Mark([string]$s) { Add-Content -Path $marks -Value ("{0:o}`t{1}" -f [DateTime]::UtcNow, $s); "marked: $s" }
   @('# SPIKE-005 local-22.9 observations',
     '- Date/time:',
     '- Copilot plan (Free / Pro / Business / Enterprise):',
     '- Inline Suggestions settings BEFORE step 5 (what was checked, Invocation value):',
     '- Edit.AcceptSuggestion bindings BEFORE step 21 (shortcut + scope, as shown):',
     '- Chord used in step 21 (default Ctrl+Shift+Alt+A):',
     '',
     '| # | Ghost/NES visible before the key? (y/n) | What happened after the key | Text inserted? | Ghost gone after? | Notes |',
     '|---|---|---|---|---|---|',
     '| 6a |  |  |  |  |  |', '| 6b |  |  |  |  |  |',
     '| 7 |  |  |  |  |  |', '| 8 |  |  |  |  |  |',
     '| 9a |  |  |  |  |  |', '| 9b |  |  |  |  |  |',
     '| 10a |  |  |  |  |  |', '| 10b |  |  |  |  |  |',
     '| 11 |  |  |  |  |  |',
     '| 12 (NES jump) |  |  |  |  |  |', '| 12 (NES accept) |  |  |  |  |  |',
     '| 13 (NES, popup open) |  |  |  |  |  |',
     '| 14 (API dismiss) |  |  |  |  |  |',
     '| 22a (Tab, rebound) |  |  |  |  |  |', '| 22b (chord, rebound) |  |  |  |  |  |',
     '| 23a (Tab, rebound, popup open) |  |  |  |  |  |', '| 23b (chord, rebound, popup open) |  |  |  |  |  |',
     '| 25 (restored, Tab) |  |  |  |  |  |',
     '| 27a (signed out, Tab) |  |  |  |  |  |', '| 27b (signed out, popup open, Tab) |  |  |  |  |  |',
     '',
     '- Restore check (step 24): bindings match the BEFORE screenshot? yes/no',
     '- Anything unexpected (error dialogs, gold bars, SSMS hangs):') | Set-Content -Encoding UTF8 "$out\observed.md"
   Mark 'start'
   Start-Process "$ssms\Common7\IDE\SSMS.exe" -ArgumentList "/log `"$out\scenarios\ActivityLog.xml`""
   ```

## B. Copilot setup (you sign in yourself; never paste a token anywhere for the spike)
4. In SSMS, sign in to GitHub Copilot with your account: click the **GitHub Copilot badge** at the top right of the SSMS window and follow the sign-in prompts in the browser. Wait until the badge shows you are signed in.
5. **Tools > Options > Text Editor > Inline Suggestions > General** (in some builds the page is **Text Editor > Code Completions > General**). Take a screenshot `screenshots\inline-options-before.png` and write what is checked in `observed.md` (open it with `notepad "$out\observed.md"`).
   Then check **Copilot completions** and **Copilot Next Edit Suggestions**, and set **Invocation** to **Automatic**. Click **OK**. (22.5.2 and later ship with completions off, so this is expected.)
6. **File > Open > File** `C:\Claude\SSMS_Intelis\spikes\Spike.Copilot\samples\copilot-scenarios.sql`. Connect to your server when asked (any database). Don't execute the script.
   Check that **Tools > Spike Copilot** exists. The status bar should show `Spike.Copilot: popup closed, commit Tab` after you click **Tools > Spike Copilot > Dump state to log** once.

## How to get ghost text ("trigger G")
Click on the next **empty** line under `-- ===== scenario area` (don't press Enter to make lines). Type `SELECT TOP (10) c.CustomerName, o.` and wait up to 5 s for grey ghost text after the caret. If none appears, press **Alt+.** and wait 3 s. If still none, delete the line with **Ctrl+Z** until empty, try once more, then write "no ghost" in the sheet and continue.
When the ghost text is visible, **don't move the mouse or the caret**; press the key the scenario says.

## C. Tab and Enter scenarios
Before each scenario, run `Mark '<number>'` in PowerShell, then click into the query window.

| # | Mark | Spike menu first (mouse) | Do this | Expected |
|---|---|---|---|---|
| 6a | `Mark '6a'` | none (popup closed) | Trigger G, press **Tab** | Copilot inserts the ghost text (normal Copilot) |
| 6b | `Mark '6b'` | none | Trigger G, press **Esc** | Ghost disappears, nothing inserted |
| 7 | `Mark '7'` | **Our popup open (toggle)** (status: popup OPEN), **Commit key: Tab** | Click into the editor. Trigger G, press **Tab** | Nothing inserted (no tab, no ghost text), ghost disappears within a second |
| 8 | `Mark '8'` | none (popup still OPEN, commit Tab) | Trigger G, press **Enter** | A new line is made as usual (Enter is not our commit key here). Note what happened to the ghost |
| 9a | `Mark '9a'` | **Commit key: Enter** (popup still OPEN) | Trigger G, press **Tab** | Copilot inserts the ghost text (Tab is not ours now) |
| 9b | `Mark '9b'` | none | Trigger G, press **Enter** | No new line, nothing inserted, ghost disappears |
| 10a | `Mark '10a'` | **Commit key: Tab and Enter** | Trigger G, press **Tab** | Nothing inserted, ghost disappears |
| 10b | `Mark '10b'` | none | Trigger G, press **Enter** | No new line, nothing inserted, ghost disappears |
| 11 | `Mark '11'` | **Our popup open (toggle)** (status: popup closed), **Commit key: Tab** | Trigger G, press **Enter** | New line as usual. Note whether the ghost text was accepted, kept or dropped |

## D. Next Edit Suggestions
| # | Mark | Spike menu first | Do this | Expected |
|---|---|---|---|---|
| 12 | `Mark '12'` | none (popup closed) | In the `-- NES area` query, double-click the alias `p` in `FROM dbo.Products AS p` and type `prd`. Wait up to 5 s. An arrow appears in the left margin and/or a suggestion to change `p.` to `prd.` shows. Press **Tab** once (jump), note it, then **Tab** again (accept). If no NES appears in 5 s, move the caret one line down and wait 5 s more; if still none, write "no NES" | 1st Tab moves to the suggestion, 2nd Tab applies it |
| 13 | `Mark '13'` | **Our popup open (toggle)** (status: popup OPEN, commit Tab) | Press **Ctrl+Z** until the query shows alias `p` again. Repeat the 12 rename (`p` to `prd`) and wait for the NES. Press **Tab** | Nothing jumps, nothing applied, suggestion/arrow disappears |
| 14 | `Mark '14'` | **Our popup open (toggle)** (status: popup closed) | Trigger G. With the ghost visible, click **Tools > Spike Copilot > Dismiss suggestion in active query (API test)** | Ghost gone (it may already disappear when the menu opens; write which) |

15. Click **Tools > Spike Copilot > Probe command chain now**, then **Dump state to log**. Run `Mark 'C-D-end'`.
16. Press **Ctrl+Z** until the scenario area is empty again (or close the tab without saving and reopen the file as in step 6).

## E. Accept shortcut rebinding (22.5+ feature)
17. `Mark 'E-begin'`. **Tools > Options > Environment > Keyboard**. In **Show commands containing** type `Edit.AcceptSuggestion`. Select `Edit.AcceptSuggestion`. Take a screenshot `screenshots\keyboard-before.png` showing **Shortcuts for selected command**. Write the bindings in `observed.md`. Do the same for `Edit.AcceptNextWordInSuggestion` and `Edit.AcceptNextLineInSuggestion` (screenshots `keyboard-before-word.png`, `keyboard-before-line.png`). Don't change anything yet.
18. Select `Edit.AcceptSuggestion` again. In **Shortcuts for selected command** select the `Tab (Inline Suggestion Active)` entry and click **Remove**. (If Tab is listed with a different scope name, remove only the Tab entry and write the scope name in the sheet.)
19. In **Use new shortcut in** pick **Inline Suggestion Active**. Click into **Press shortcut keys** and press **Ctrl+Shift+Alt+A**. If **Shortcut currently used by** shows another command, clear the box and use **Ctrl+Shift+Alt+Q** instead (write the chord in the sheet).
20. Click **Assign**, then **OK**. Take no other action in this dialog.
21. Screenshot: open the dialog again, select `Edit.AcceptSuggestion`, screenshot `screenshots\keyboard-rebound.png`, click **Cancel**.

| # | Mark | Spike menu first | Do this | Expected (unknown, that is what we test) |
|---|---|---|---|---|
| 22a | `Mark '22a'` | none (popup closed, commit Tab) | Trigger G, press **Tab** | Write what happens: ghost accepted, or a tab inserted |
| 22b | `Mark '22b'` | none | Trigger G, press your chord (**Ctrl+Shift+Alt+A**) | Ghost accepted |
| 23a | `Mark '23a'` | **Our popup open (toggle)** (status: popup OPEN, commit Tab) | Trigger G, press **Tab** | Nothing inserted, ghost disappears |
| 23b | `Mark '23b'` | none | Trigger G, press your chord | Ghost accepted (a rebound accept key is not our commit key) |

## F. Restore the shortcut (always, even if E went wrong)
24. `Mark 'F-restore'`. Click **Tools > Spike Copilot > Our popup open (toggle)** so the status is popup closed. **Tools > Options > Environment > Keyboard**, select `Edit.AcceptSuggestion`. Select your chord entry and click **Remove**. In **Use new shortcut in** pick **Inline Suggestion Active**, click into **Press shortcut keys**, press **Tab**, click **Assign**, **OK**. Open the dialog again, select `Edit.AcceptSuggestion`, screenshot `screenshots\keyboard-restored.png`, compare with `keyboard-before.png`, **Cancel**. Write "Restore check" in the sheet. If they don't match, fix it the same way until they do.
25. `Mark '25'`. Trigger G, press **Tab**. Expected: Copilot accepts, as in 6a. Press **Ctrl+Z** to undo.

## G. Signed out
26. `Mark 'G-signout'`. Sign out of GitHub in SSMS: click the **GitHub Copilot badge** and choose the sign-out option (if it has none: **File > Account Settings**, remove the GitHub account). Wait 5 s.
27. `Mark '27a'`: popup closed. Click on an empty line, type `SELECT TOP (10) c.CustomerName, o.`, wait 5 s, press **Tab**. Expected: no ghost text, a normal tab is inserted, no error dialog.
    `Mark '27b'`: click **Our popup open (toggle)** (popup OPEN, commit Tab). Click into the editor, press **Tab**. Expected: nothing inserted (our fake commit), no error dialog.
28. Click **Our popup open (toggle)** again (popup closed). **Dump state to log**. `Mark 'end'`.
29. Optional: sign in again, and put the Inline Suggestions options back to what you wrote in step 5 (or keep Copilot on if you prefer). Screenshot `screenshots\inline-options-after.png`.
30. **File > Exit**. Answer **No** to every save prompt. Wait until SSMS is gone. Fill in `observed.md` now, save, close Notepad.

## Collect
31. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'SSMS still running, wait and retry' }
   Copy-Item $log "$out\scenarios\Spike.Copilot.log" -Force
   Copy-Item "$env:LOCALAPPDATA\SsmsIntelis\logs\load.log" "$out\scenarios\load.log" -Force
   Get-ChildItem "$out" -Recurse -File | Select-Object FullName, Length
   ```

## H. Uninstall (always, even after a failure)
32. SSMS must be closed. Paste and run as-is:
   ```powershell
   if (Get-Process SSMS -ErrorAction SilentlyContinue) { throw 'Close SSMS first' }
   & "$root\tools\compat\Invoke-SmokeInstall.ps1" -SsmsRoot $ssms -VsixId $id -ComponentName Spike.Copilot -Mode Uninstall -OutDir "$out\smoke-uninstall"
   ```
   Expected: `STATUS: pass`. If you opened a new PowerShell window, first re-run the five `$root/$out/$ssms/$id/$log` lines from step 2.

## Artifact list (all under `C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-005\local-22.9\`)
- `smoke-install\result.json`, `smoke-install\VSIXInstaller.log`, `smoke-install\ActivityLog.xml`
- `scenarios\marks.log`, `scenarios\Spike.Copilot.log`, `scenarios\load.log`, `scenarios\ActivityLog.xml`
- `screenshots\inline-options-before.png`, `screenshots\keyboard-before.png`, `screenshots\keyboard-before-word.png`, `screenshots\keyboard-before-line.png`, `screenshots\keyboard-rebound.png`, `screenshots\keyboard-restored.png` (optional `screenshots\inline-options-after.png`)
- `observed.md`
- `smoke-uninstall\result.json`

Then tell the main session "SPIKE-005 owner run done".
