# SPIKE-006 local-22.9 observations

- Date/time:
- SQL Server name and version (SELECT @@VERSION, first line):
- Copilot in SSMS signed in and showing ghost text? yes / no / don't know:
- Theme at start (Dark / Light / Blue / other):
- Scenarios skipped or failed (number + why):
- Anything unexpected (dialogs, error bars, SSMS hang, gold "extension caused a problem" bar):

Write answers after the arrow. "list A" = the spike list (items `Item0000`...; right column shows `tab+enter`, `tab` or `enter`). "native list" = SSMS IntelliSense entries (keywords, `sys.objects`, ...).

## 1 Activation
- Typing `Item` shows list A? yes/no ->
- Glyphs visible left of the items? yes/no ->
- Filter buttons (6 icons) visible at the bottom of the list? yes/no ->

## 2 Double popup, filter ON
- `SELECT Item`: how many popup windows? (0/1/2) ->
- Are native entries mixed into list A (one window, both kinds)? yes/no ->
- `sys.`: which list(s) appear? (A / native / both in one window / two windows) ->
- Down arrow x3: which list moved? Did the editor caret move instead? ->
- Flicker: did any list appear and vanish within a moment? ->
- `SELEC 1` still gets a red squiggle? yes/no ->

## 3 Double popup, filter OFF
- `SELECT Item`: popup windows (0/1/2) ->
- Mixed in one window? yes/no ->
- `sys.`: which list(s) ->
- Down arrow x3: which list moved ->

## 4 Source OFF (native baseline)
- `SELECT Item`: any list? which? ->
- `sys.`: which list? Does it look the same as in 2? ->

## 5 Ctrl+Space, forwarded to the LS
- Empty line, Ctrl+Space: which list(s)? ->
- `Ite` + Esc + Ctrl+Space: which list(s)? ->

## 6 Ctrl+Space, spike triggers the async session
- Empty line, Ctrl+Space: which list(s)? ->
- `Ite` + Esc + Ctrl+Space: which list(s)? ->

## 7 Commit per item (disallowed key = cancel)
Write for each row: the final line text (e.g. `Item0001`, `Item000`, `Item0002<TAB>`), and whether the list was still open afterwards.

| Case | Expected | Result text | List open after? |
|---|---|---|---|
| 7a `Item0000` + Tab | `Item0000`, closed | | |
| 7b `Item0000` + Enter | `Item0000`, closed, no new line | | |
| 7c `Item0001` + Tab | `Item0001`, closed | | |
| 7d `Item0001` + Enter | not committed, nothing happens, list stays open | | |
| 7e `Item0002` + Tab | not committed, nothing happens, list stays open | | |
| 7f `Item0002` + Enter | `Item0002`, closed | | |
| 7g `Item000` (select Item0000) + Space | `Item0000 ` (commit, then space) | | |
| 7h `Item000` (select Item0002) + Space | `Item000 ` no commit | | |
| 7i `Item000` + double click Item0001 | `Item0001` | | |

## 8 Commit per item (disallowed key = pass through)
| Case | Expected | Result text | List open after? |
|---|---|---|---|
| 8a `Item0001` + Enter | `Item0001` then a new line, list closed | | |
| 8b `Item0002` + Tab | `Item0002` then a tab, list closed | | |

## 9 Latency run
- Repetitions typed (target 25) ->
- Did a native list pop up during the run? often / sometimes / never ->
- Did list A feel laggy? yes/no ->

## 10 Theme
- Screenshot 1 theme name ->
- Screenshot 2 theme name ->
- List A readable in both (text, glyphs, selection)? yes/no ->
- Theme restored to the start value? yes/no ->

## 11 Copilot (skip if no ghost text)
- Ghost text visible, list A closed, Tab: Copilot accepted? yes/no ->
- Ghost text visible, then list A opened by typing: did ghost text stay, vanish, or move? ->
- List A open over ghost text, Tab: what was inserted? ->
