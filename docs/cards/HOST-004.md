# HOST-004  Host: Phase 4 options, trigger/commit policy, placeholder session, snippet library

- **Agent / Tier:** ui-popup / T2 (sonnet)
- **Labels:** hot path, threading, P-19, P-22, P-27
- **Context (read only these):** `docs/design/phase4.md` §1 (options), §5 (layers, variables), §6; HOST-001 card (existing APIs); files `src/SsmsIntelis.Host/{Options,Policy,Presentation,Completion}/`, new `Host/Editing/`, `Host/Snippets/`.
- **Task:**
  1. `IntelisOptions`: add every §1 option (+ `SnippetsEnabled`=true, `UserSnippetFolder` = `%LOCALAPPDATA%\SsmsIntelis\Snippets`, `TeamSnippetFolder` = "", `MaxReferencedDatabases` = 8 (1–32), `AliasIgnorePrefixes` "tbl;vw", `CustomAliases` "schema.name=alias;name=alias"); `Validate()` clamps/parses (bad entries dropped, ordinal); `ToCompletionOptions()` maps them.
  2. `TriggerPolicy`: typed `*` rule and `DecideAfterCommit` (§6). `CommitPolicy`: `CommitTabOnly`.
  3. `ItemPresenter`: carry `Plan` and `CommitTabOnly` to `PresentedItem`; GlyphId for Trigger, Snippet, StarExpansion (KnownMoniker names; the Vsix check validates them).
  4. `Editing/PlaceholderSession`: the §6 state machine over stop indexes (pure, no positions owned).
  5. `Snippets/SnippetLibrary`: layers default → team → user; reads `*.json` (non-recursive) on a background task only; `IFolderWatcher` abstraction, 500 ms debounce, reload; per-file errors → sink; publishes an immutable `SnippetCatalog` (volatile swap); never creates folders. Snippet variables provider (§5), DBNAME from the frame's connection.
  6. `CompletionController` passes snippets + variables in `CompletionOptions` per call.
- **Inputs / examples:** `SELECT *` typed `*` → Start; `COUNT(*` → Dismiss; after committing `ssf` → `DecideAfterCommit` = Start (ObjectRef); after a Keyword-only context → None; StarExpansion item + Enter → DismissAndPassThrough, + Tab → Commit; session with 3 stops: Tab,Tab,Tab → 1,2,0; Shift+Tab from 0 → 2; Enter on 2 → MoveCaretToFinal + End; Esc → End; no stops → no session. Library: user file overriding `ssf` wins; broken JSON in team folder → defaults + user still loaded; 5 rapid watcher events → one reload.
- **Acceptance:** `tests/SsmsIntelis.Host.Tests/Phase4/` ≥ 60 tests (policy tables extended by ≥ 15 rows each, session ≥ 15, library ≥ 12 with a fake file system and watcher, options ≥ 10); existing Host tests green; `Compute` budgets of HOST-001 unchanged (`INTELIS_PERF_ASSERT=1`); no file I/O on the calling thread of any public API (test with a fake that asserts the thread). `dotnet test tests/SsmsIntelis.Host.Tests --artifacts-path artifacts/build/HOST-004`.
- **Out of scope:** VS types, FileSystemWatcher itself (SSMS-004 adapter), options page UI.
- **Depends on:** CORE-008, CORE-013 (step 5), HOST-003 (shares Host project; sequential). **Parallel group:** G3 (with CORE-012, DOCS-002). **Owns:** `src/SsmsIntelis.Host/{Options,Policy,Presentation,Editing,Snippets}/`, `CompletionController` (except `ShouldRestartAfterLoad`), `tests/SsmsIntelis.Host.Tests/Phase4/`.
- **PLAN rules:** §1.1, §1.4, §5.5 Snippets, P-13, P-19, P-22, P-27, D-012, D-026.3–.4, Proposed D-029.3.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
