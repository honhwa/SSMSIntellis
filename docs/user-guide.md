# SSMSIntellis user guide

Minimum version: SSMS 22.3.

## Install

1. Close SSMS.
2. Check that the file is unchanged. The `.sha256` file next to the VSIX holds the expected checksum. In PowerShell:
   `(Get-FileHash .\SSMSIntellis-<version>.vsix -Algorithm SHA256).Hash`
   The result must match the first word in `SSMSIntellis-<version>.vsix.sha256`. If it doesn't, don't install the file.
3. Double-click the VSIX and follow the installer.

SSMSIntellis connects only to the servers your query windows use, with the same login and encryption settings, and only reads system catalog views. It sends nothing anywhere else.

## Shortcuts

| Action | Keys |
|---|---|
| Show suggestions | Ctrl+Space |
| Refresh suggestions | Ctrl+Shift+Alt+D |
| Enable/disable suggestions | Ctrl+Shift+Alt+E |

Both commands are also under Tools > SSMSIntellis, with Write diagnostics and Clear usage history.

If a shortcut does not work, a saved user shortcut may own it. Reassign it under Tools > Options > Environment > Keyboard. The log line `chord-conflict` names the owner.

## Inserting code

- **E1 Alias:** adds an alias after table-like names, for example `Orders o`.
- **E2 Column qualification:** puts the table alias in front of column names in SELECT, WHERE, ON, GROUP BY, HAVING and ORDER BY when the name is ambiguous.
- **E3 Function parentheses:** adds `()` after functions. `GETDATE` + Tab gives `GETDATE()` with the caret after it. Functions with parameters, such as `ISNULL`, put the caret inside the parentheses. Typing `)` steps over the auto-inserted `)`. In the first argument of `DATEADD`, `DATEDIFF`, `DATEDIFF_BIG`, `DATEPART`, `DATENAME`, `DATETRUNC` and `DATE_BUCKET` the list offers date parts (`year`, `month`, `day`, ...); abbreviations such as `mm` or `dd` find them too.
- **E4 Star expansion:** typing `*` and pressing Tab expands it to the column list.
- **E5 INSERT columns:** fills the column list and VALUES with placeholders. Tab moves between them.
- **E6 EXEC parameters:** fills the parameter list with placeholders. Tab moves between them.
- **JOIN ON:** suggests join conditions from foreign keys and from matching column names.
- **GROUP BY:** suggests all non-aggregated columns.

Alias examples:

| Object | Alias |
|---|---|
| `TBL_Contact` (no prefixes) | `tc` |
| `TBL_Contact` (with prefix `tbl`) | `c` |
| `SalesOrderHeader` | `soh` |
| `Orders` when `o` already exists | `o1` |
| `[Common.PaymentGroup.PaymentCalculation]` | `cpgpc` |
| `Approved.[PaymentGroup.Item]` | `apgi` |
| `MiddleLayer.[PaymentGroup.Item]` | `mpgi` |

Aliases start with the schema's first letter, except for `dbo` (option *Alias schema prefix*).

## Snippets

Snippets are defined in JSON files as an array of objects with `name`, `description` and `body`. Names are 1 to 32 characters, letters, digits and underscores only. Invalid entries are skipped.

Snippets commit with Tab only. Enter never commits a snippet.

Placeholders in a snippet body:

| Placeholder | Meaning |
|---|---|
| `$CURSOR$` | Final caret position (first occurrence; default is the end of the text) |
| `$SELECTEDTEXT$` | Empty in this version (surround-with is planned for v1.x) |
| `$DATE$` | Current date, `yyyy-MM-dd` |
| `$TIME$` | Current time, `HH:mm:ss` |
| `$USER$` | Windows user name |
| `$MACHINE$` | Computer name |
| `$DBNAME$` | Current database |
| `$name$` or `$name:default$` | Tab stop with an optional default text |
| `$$` | A literal `$` |

Layers, from low to high: the built-in defaults, the team folder, then the user folder `%LOCALAPPDATA%\SsmsIntelis\Snippets`. A higher layer replaces a snippet with the same name. You create the user folder yourself; the extension never creates folders.

Owner rule: `ssf` + Tab gives `SELECT * FROM ` with the caret at the end, then the table list opens.

## Default snippets

| Name | Description |
|---|---|
| ssf | SELECT * FROM |
| st100 | SELECT TOP 100 * FROM |
| scf | SELECT COUNT(*) FROM |
| ii | INSERT INTO |
| usw | UPDATE SET WHERE |
| df | DELETE FROM |
| be | BEGIN END |
| bt | BEGIN TRANSACTION COMMIT |
| btc | BEGIN TRY CATCH |
| ie | IF EXISTS |
| ine | IF NOT EXISTS |
| wl | WHILE loop |
| sno | SET NOCOUNT ON |
| ct | CREATE TABLE |
| ctt | CREATE TEMP TABLE |
| dtv | DECLARE TABLE VARIABLE |
| cp | CREATE PROCEDURE |
| cv | CREATE VIEW |
| csf | CREATE SCALAR FUNCTION |
| citf | CREATE INLINE TABLE FUNCTION |
| cte | Common table expression |

## Other databases

- To see the schemas of another database, type `OtherDb.` The schemas of that database are listed.
- To see its objects, type `OtherDb.Schema.`. The objects in that schema are listed. Choosing one adds only the object name (with an alias) after what you typed, e.g. `OtherDb.Subsidy.` + Tab → `OtherDb.Subsidy.Item i`.

The first time, the list can take a moment while that database loads. Refresh suggestions also reloads it.

## Most picked first

Tables, views, functions, procedures and columns you pick often from the list move to the top.

- **What counts:** only items you commit from the list (Tab, Enter, double click). Closing the list counts nothing. Keywords and snippets do not count.
- **Scope:** counts are kept per server and database. A pick in one database does not change the order in another.
- **Decay:** older picks count less. A pick loses half its weight every 14 days.
- **Option:** Tools > Options > SSMSIntellis > General > Behavior > Rank most picked first (on by default).
- **Clear:** Tools > SSMSIntellis > Clear usage history removes all counts for all servers and databases, after a confirmation.
- **Privacy:** only object and column names and their counts are stored, never query text. The files are in `%LOCALAPPDATA%\SsmsIntelis\usage`.

## Uppercase keywords

Type `select` and a space, and it becomes `SELECT `. The same works for `from`, `where`, `inner join`, `order by` and the other reserved keywords.

- **When:** when you type a space, `(`, `;`, `,` or `)` right after the word, or press Enter while no list is open.
- **What:** only reserved keywords. Names such as `name`, `type` or `date`, data types, `[bracketed]` names, `dbo.select`, `@select`, strings and comments stay as typed.
- **Undo:** Ctrl+Z first gives back the lower-case word, then undoes your typing.
- **Option:** Tools > Options > SSMSIntellis > General > Behavior > Uppercase keywords (on by default).

## Options

Find these under Tools > Options > SSMSIntellis > General. Connection options apply after a restart.

### Behavior

| Option | Description | Default |
|---|---|---|
| Enable suggestions | Master switch. Off = SSMS's own IntelliSense works untouched. | On |
| Commit keys | Keys that insert the selected item (Tab only, Enter only, or Tab and Enter). | Tab and Enter |
| Commit on space | Space also inserts the selected item. | Off |
| Maximum items | Maximum rows per list (1 to 5000). | 500 |
| Auto-show delay (ms) | Delay before the list opens while typing (0 to 1000). | 0 |
| Rank most picked first | Objects and columns you pick often from the list are shown first (per server and database). Older picks count less over time. | On |
| Uppercase keywords | Typing a space, (, ;, , or ) after a reserved keyword makes it upper case. | On |

### Connections (applied after restart)

| Option | Description | Default |
|---|---|---|
| Server include | Load metadata only for these servers (patterns separated by `;`). | Empty (all) |
| Server exclude | Never load metadata for these servers. | Empty |
| Database include | Load metadata only for these databases. | Empty (all) |
| Database exclude | Never load metadata for these databases. | Empty |
| Referenced databases kept | Other databases kept loaded per server and login (1 to 32). | 8 |

### Expansions

| Option | Description | Default |
|---|---|---|
| Add table aliases | Append an alias after a table, view or synonym in FROM/JOIN. | On |
| Alias with AS | Write AS before the alias. | Off |
| Alias case | Letter case of generated aliases: Lower (`soh`) or Upper (`SOH`). Custom aliases are used as typed. | Lower |
| Alias schema prefix | Start the alias with the schema's first letter (`Approved.Item` → `ai`). Not used for `dbo`. | On |
| Alias ignore prefixes | Name prefixes skipped when building an alias, separated by `;`. | `tbl;vw` |
| Custom aliases | Fixed aliases: `schema.name=alias;name=alias`. Invalid entries are ignored. | Empty |
| Qualify columns | When suggested columns carry their table alias: Never, WhenAmbiguous or Always. | WhenAmbiguous |
| Add function parentheses | Insert `()` after a function name with the caret inside. | On |
| Expand * | After SELECT * offer the column list. | On |
| Expand INSERT | INSERT INTO table + Tab writes the column list and VALUES placeholders. | On |
| INSERT includes identity | Include identity columns in the INSERT expansion. | Off |
| Expand EXEC | EXEC procedure + Tab writes its parameters with placeholders. | On |
| Join conditions | Sources for JOIN ... ON suggestions: ForeignKeys, SameNamePk, NamePattern, All or None. | All |

### Snippets

| Option | Description | Default |
|---|---|---|
| Enable snippets | Offer snippets (for example `ssf` + Tab). | On |
| User snippet folder | Folder with your `*.json` snippet files. Empty = `%LOCALAPPDATA%\SsmsIntelis\Snippets`. Never created by SSMSIntellis. | Empty |
| Team snippet folder | Shared folder with `*.json` snippet files. User snippets win on the same name. Use a folder only trusted people can change: its snippet text goes into your scripts. | Empty (none) |

### Cross-database

| Option | Description | Default |
|---|---|---|
| Cross-database names | Offer schemas, objects and columns of other databases on the same server (`OtherDb.schema.object`). | On |

### Diagnostics

| Option | Description | Default |
|---|---|---|
| File log | Write the diagnostics log to `%LOCALAPPDATA%\SsmsIntelis`. | Off |
