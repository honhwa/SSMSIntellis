# Changelog

## 0.0.17 (2026-12-29)

### Fixed
- Suggestions no longer stop after a query window stays on the same database for 30 minutes. The metadata in use was dropped from memory as idle, because only a database switch counted as use; reading it now counts too. A window whose metadata was dropped reloads it (from the disk cache) on the next keystroke, focus, status bar update or Refresh, instead of staying at "Loading" (Refresh did nothing in that case).

### Added
- The log records when metadata is dropped from memory (`metadata-evict`, with the reason) and when a window reloads it (`window-reactivate`).

## 0.0.16 (2026-12-29)

### Changed
- Freeze diagnostics: gaps over 2 minutes (sleep, lock) are no longer reported as `ui-stall`. Opening a query window, focus changes and connection reads now log `ui-slow` when SSMSIntellis's own part takes more than 50 ms.

## 0.0.15 (2026-12-28)

### Added
- Freeze diagnostics: the log records when the SSMS UI is blocked for more than 1 second (`ui-stall`, with garbage collection count and memory), and when SSMSIntellis's own key handling takes more than 50 ms (`ui-slow`, split into our time and the rest of the editor chain). Milliseconds and command ids only.

## 0.0.14 (2026-12-28)

### Fixed
- When the schema initial makes the alias a reserved word (`Approved.State` would give `AS`), the alias is used without the initial (`S`), and only then numbered.

### Added
- The log records when a query window switches database (database names only), to help diagnose empty suggestion lists.

## 0.0.13 (2026-12-28)

### Changed
- Table aliases start with the schema's first letter: `Approved.[PaymentGroup.Item] APGI`, `MiddleLayer.[PaymentGroup.Item] MPGI`, `Finances.Accounting FA`. Not used for `dbo`. Option: *Alias schema prefix* (on by default).

## 0.0.12 (2026-12-24)

### Fixed
- `DEFAULT` was missing for some procedure parameters when an earlier parameter name started with the last one's name (for example `@IdCustomer` before `@Id`). The last parameter is now matched by its whole name.

## 0.0.11 (2026-12-24)

First public preview build. Requires SSMS 22.3 or later.

### New
- **Uppercase keywords:** a keyword becomes uppercase when you type a space, `(`, `,`, `;`, `)` or Enter after it. Ctrl+Z undoes it. Option: *Uppercase keywords*.
- **Faster cross-database loading:** on a first load without a cache, suggestions appear after a quick pass. Procedure parameter defaults load right after in the background. Much less procedure text is sent over the network.
- **Install check:** each release has a `.sha256` file to verify the download (see the user guide).

### Fixed
- `ssf` and other snippets did not expand on the line after `USE database`.
- Enter after `from` did not uppercase it while the suggestion list was open.
- After `ON`, foreign-key join conditions are listed above frequently used columns again.
- A database name was missing from the list when many suggestions matched (`INNER JOIN Agri`), and after backspacing.
- The metadata connection now keeps **Encrypt = Strict** and *Host name in certificate* from the query window. Before, Strict was used as Mandatory.
- The column-encryption setting no longer changes the connection encryption setting.
- Log files stop at 1 MB, and one older copy is kept.

### Renamed
- The extension is now called **SSMSIntellis**. The extension ID is unchanged, so it installs over earlier builds.
