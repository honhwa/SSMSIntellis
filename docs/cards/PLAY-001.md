# PLAY-001  Playground skeleton (WPF + AvalonEdit + Core)

- **Agent / Tier:** ui-popup / T2
- **Labels:** threading (UI-thread only tool, guarded)
- **Context (read only these):** PLAN.md §6 (`tools/Playground`); `docs/decisions.md` D-019.9; `docs/design/core-contracts.md` §3 (DocumentState, CompletionEngine, CompletionResult, ITextSource, TextChange); `docs/design/test-kit.md` §5 (Fixture).
- **Why ui-popup:** the Playground becomes the host where the Phase 3 WPF popup is built and themed outside SSMS. It needs WPF skills, not engine skills, and it keeps core-engine on the hot path.
- **Task:** Create `tools/Playground/Playground.csproj` (SDK-style, `net48`, `UseWPF=true`, AnyCPU, AvalonEdit latest stable pinned in `eng/Versions.props`, references Core and TestKit), add it to `SsmsIntelis.sln` (not to the Engine filter: Windows-only). Window layout:
  1. Left: AvalonEdit editor (SQL highlighting via a small embedded `.xshd`; monospace font).
  2. Right, tabs: **Completions** (a list of DisplayText, Kind, Detail, Score for the current caret), **Context** (CompletionContext dump: Kind, Allowed, Clause, Filter, ReplaceSpan text, Qualifier, TargetObject, UsedNames), **Tokens** (the 40 tokens around the caret: index, Kind, Flags, Keyword, text), **Timings** (last ApplyChange µs, GetCompletions µs, rolling p50/p95 over the last 200 calls).
  3. Toolbar: catalog selector (IntelisTest fixture | Script-local), Ranked on/off, "Load file…", "Type file" (replays a file char by char through ApplyChange to exercise incremental relex and shows the total and max µs).
  4. Ctrl+Space or any typed char refreshes the panels. Enter/Tab in the Completions list replaces `ReplaceSpan` with `InsertText`.
- **Rules:** `ITextSource` adapter over `TextDocument.CreateSnapshot()`. Map AvalonEdit `DocumentChangeEventArgs` (Offset, RemovalLength, InsertionLength) to `TextChange`. Every engine call goes through `CompletionEngine` (never throws). The ErrorSink shows the exception in a status bar and a log tab. All work on the UI thread is fine for this dev tool, but wrap every event handler in try/catch so the tool never crashes. Until CORE-002/005/007 land, the panels show "not implemented" errors gracefully.
- **Acceptance:** `dotnet build tools/Playground -c Release` green. Launches; typing works; the Tokens tab shows tokens once CORE-002 is accepted (if it isn't yet, show the reported NotImplementedException). Screenshot of the running app (with the Tokens tab) saved to `artifacts/playground/PLAY-001.png`. No reference to any VS/SSMS assembly.
- **Out of scope:** The real suggestion popup (Phase 3), theming, snippets, engine logic.
- **Depends on:** CORE-001, TEST-001 (fixture). **Parallel group:** PH1-D (folder `tools/Playground/`; one line in `SsmsIntelis.sln`, one version entry in `eng/Versions.props`).
- **PLAN rules:** §6 Playground, D-014, E5.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
