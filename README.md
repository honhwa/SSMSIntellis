# SSMSIntellis

Fast, local T-SQL IntelliSense for **SQL Server Management Studio 22.3 and later**.

SSMSIntellis is a Visual Studio extension (VSIX) for SSMS. It replaces the built-in completion list with its own engine:
- The engine parses the script on your machine.
- It reads the schema once per database and caches it on disk.
- It answers every keystroke from memory, in a few milliseconds.

No query text leaves SSMS, and the logs record only lengths and counts, never SQL text.

> Status: early test builds (0.0.x). Expect rough edges and please report them.

## Features

- **Context-aware suggestions:**
  - tables, views, functions and procedures after `FROM` / `JOIN` / `EXEC`;
  - columns after an alias or table name;
  - variables, temp tables, CTEs and table variables from the script itself.
- **Join conditions:** after `ON`, FK-based conditions come first, then same-name keys and name patterns.
- **Automatic table aliases** (upper or lower case, your choice).
- **Other databases:** `OtherDb.schema.object` completion for up to 8 referenced databases on the same server.
- **Expansions:**
  - `*` expands to the column list;
  - INSERT column and VALUES lists;
  - `EXEC` with all parameters, using `DEFAULT` where a parameter has a default;
  - parentheses for function calls, with type-over of the closing `)`.
- **Snippets** with tab stops, e.g. `ssf` becomes `SELECT * FROM `. You can add your own snippet files.
- **Date parts** in `DATEADD`, `DATEDIFF`, `DATEPART`, `DATE_BUCKET` and the other date functions.
- **Most picked first:** objects and columns you pick often move to the top (stored locally, names and counts only).
- **Uppercase keywords** as you type.
- **Works alongside SQL Prompt.** GitHub Copilot in SSMS is handled (Tab yields to a visible Copilot suggestion), but this is not verified yet.

See the [user guide](docs/user-guide.md) for shortcuts and options.

## Install

1. Close SSMS.
2. Download `SSMSIntellis-<version>.vsix` and its `.sha256` file from the Releases page. Check the checksum: `(Get-FileHash .\SSMSIntellis-<version>.vsix -Algorithm SHA256).Hash` must match the `.sha256` file. Then double-click the VSIX.
3. Start SSMS and toggle suggestions with **Ctrl+Shift+Alt+E**, or use **Tools > SSMSIntellis > Enable suggestions**.

Refresh the schema with **Ctrl+Shift+Alt+D**. Options are under **Tools > Options > SSMSIntellis**.

## Build from source

Requirements:
- Windows;
- the .NET 10 SDK;
- Visual Studio 2022 (or Build Tools) with the *Visual Studio extension development* workload, which provides MSBuild and the VSSDK.

```powershell
# Builds everything, runs all tests and packages the VSIX
powershell -ExecutionPolicy Bypass -File eng\Build-Local.ps1 -NoSql
```

The VSIX ends up in `src\SsmsIntelis.Vsix\bin\Release\SsmsIntelis.vsix`.

Engine-only test run, which doesn't need Visual Studio:

```powershell
dotnet test SsmsIntelis.Engine.slnf -c Release
```

## Repository layout

| Path | What |
|---|---|
| `src/SsmsIntelis.Core` | Completion engine: lexer, statement index, context analysis, ranking, expanders, snippets (netstandard2.0, no VS dependencies) |
| `src/SsmsIntelis.Metadata` | Single round-trip schema loader, immutable snapshots, binary disk cache |
| `src/SsmsIntelis.Host` | Editor-independent policies: triggers, options, connections, usage ranking |
| `src/SsmsIntelis.Vsix` | The SSMS extension: command filter, async completion source, options pages |
| `tests/` | xUnit tests (net10.0 and net48), corpus tests, benchmarks |
| `tools/` | Catalog generator, corpus dump, WPF playground, SSMS compatibility scripts |
| `docs/` | User guide, design decisions, task cards, spike reports |
| `spikes/` | Phase 0 experiments against SSMS internals |
| `PLAN.md` | Architecture and project plan |

## License

[MIT](LICENSE)
