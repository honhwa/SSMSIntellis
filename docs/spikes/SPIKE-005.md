# SPIKE-005 Copilot ghost text / NES detection and Tab ownership
Status: 22.3.3=NOT TESTED; latest=PENDING owner run (22.9.12105.275)
Tried-summary: Metadata/IL inspection of the 22.9 editor and Copilot assemblies; spike VSIX with SuggestionServiceBase event tracking, command filter Tab/Enter probe, fake popup toggle.
Recommendation-summary: DRAFT, pending evidence. Hypothesis: detect via public SuggestionServiceBase events (O(1) flag); take TAB and Tab-originated Edit.AcceptSuggestion in our filter when our popup is open.
Gate: G-7=PENDING (GO | GO-DEGRADED (commit-key option only); provisional until 22.3.3)

## Question
On T-SQL query views, can we detect a visible Copilot inline completion or NES without per-keystroke work, how does Tab reach Copilot relative to an `AddCommandFilter` filter, and can our filter own Tab (and dismiss the ghost) only while our popup is open? Does Enter as commit key interfere, and does rebinding the 22.5+ accept shortcut change routing?

## Tried
1. Read-only metadata dump (System.Reflection.Metadata, no load) and ildasm of SSMS 22.9 assemblies -> [latest] done, see Findings. [22.3.3] not inspected.
2. `spikes/Spike.Copilot` VSIX (Release build clean, `build\Check-VsixContent.ps1` exit 0, pkgdef has `BindingPaths`): -> [latest] pending owner run.
   - Attach: MEF `IVsTextViewCreationListener` + provisional predicate (see Open risks).
   - D1 detection: `[Import(AllowDefault=true)] SuggestionServiceBase`; subscribe once to `ProposalDisplayed`, `SuggestionAccepted`, `SuggestionDismissed`, `ProposalRejected`; handler = CWT view lookup + `Volatile` writes of `GhostVisible`, kind, provider. Proposal shape logged without text (edit count, lengths, caret delta, flags, runtime type/assembly via `GetType()`).
   - D2 cross-check: per-view `IEditorOptions.OptionChanged` for `IntelliCodeGrayTextDisplayedOption` / `IntelliCodeSuggestionServiceSuggestionDisplayedOpt`.
   - D3 validation (diagnostics only): `GetDisplayedProposal(view)` at command time, ticks logged.
   - Filter: watches VSStd2K TAB/RETURN/BACKTAB/CANCEL and editor cmd set `{160961B3-909D-4B28-9353-A1BEF587B4A6}` 99/100/101/93/94. Popup flag on: TAB taken (commit key Tab), `AcceptSuggestion` taken only if `Keyboard.IsKeyDown(Tab)`, RETURN taken (commit key Enter); then `DismissProposalAsync(view, DismissedAfterCompletionItemCommitted)`. Flag off: forward untouched. +400 ms outcome line (`tabWentTo`, `dismissed`).
   - Key-route probe (spike only, toggleable): raw WM_KEYDOWN (ComponentDispatcher) + WPF PreProcessInput for Tab/Enter -> did a watched command reach our filter, or was the accept done without one (`BYPASSED`).
   - Chain probe (head check + one re-attach), GitHub sign-in / Copilot activation UIContexts, Copilot assembly load events.

## Findings
- [latest] Public SDK API: `Microsoft.VisualStudio.Language.Suggestions.SuggestionServiceBase` (asm Microsoft.VisualStudio.Language 18.0.0.0 in 22.9; also in SDK package 17.14.249 with the same events, `GetDisplayedProposal`, `DismissProposalAsync`). Exported by internal `Microsoft.VisualStudio.Editor.Implementation.SuggestionService.SuggestionService`. `DismissAndBlockProposalsAsync` is 18.x only (not used). Enum values used (`DismissedAfterCompletionItemCommitted`=131074) are identical in 17.14 and 18.0.
- [latest] Copilot: `Microsoft.VisualStudio.Completions` 18.9.0.0 (`Common7\IDE\Extensions\Microsoft\Copilot`), package `{c32293e2-628f-4083-9b40-f229fff2a09e}`; plugs into the editor as `ProposalSourceProviderBase`/`ProposalManagerProviderBase` (internal types), proposal type `InlineCompletionItemAndProposal : Proposal` (public), NES service `INextEditSuggestionsService` (Copilot-specific, not referenced). Providers `copilot-completions` and `copilot-nes` (`CompletionsProviders.pkgdef`, OnByDefault=1 registry default; SSMS user default off from 22.5.2). SSMS adds `Microsoft.SqlServer.Management.Copilot.Completions` (context providers for content type `SQL`).
- [latest] Tab path (IL): Tab arrives as VSStd2K TAB -> `TabKeyCommandArgs` -> `IntelliCodeTypeCharCommandHandler` (modern handler, `SuggestionBroker.Get(view).Session.HandleChainedCommand`). Separately `Edit.AcceptSuggestion` = editor cmd set id 99 -> `AcceptSuggestionCommandHandler`; SSMS docs: Tab is bound to it in scope "Inline Suggestion Active" and rebinding is done there (22.5+). Both modern handlers run behind the `IVsTextView` command chain, so an `AddCommandFilter` filter at the head should see either command first. To be confirmed by the run.
- [latest] `CopilotPreemptingCommandFilter` (editor impl) only stubs a Copilot command (`{39b0dede-...}` 0x500) when signed out; not Tab-related. Sign-in UIContext `{2352AFAA-C01B-4293-A775-722D982DB9E2}`.
- [latest] Detection cost (design): 0 work on TYPECHAR; one event per suggestion display/accept/dismiss (CWT lookup + field writes); Tab time = one `Volatile.Read` plus flag reads (`decisionTicks` logged). D3 call cost measured in run.
- [22.3.3] Unverified: completions default on, no customizable accept shortcut (§0.1); whether `SuggestionServiceBase` events fire for Copilot on 18.3.

| Scenario | Build | Ghost detected | Tab went to | Dismissed | Notes |
|---|---|---|---|---|---|
| Ghost, popup closed, Tab (6a) | local-22.9 | | | n/a | |
| Ghost, popup open, commit Tab, Tab (7) | local-22.9 | | | | |
| Ghost, popup open, commit Tab, Enter (8) | local-22.9 | | | | |
| Ghost, popup open, commit Enter, Tab / Enter (9a/9b) | local-22.9 | | | | |
| Ghost, popup open, commit both (10a/10b) | local-22.9 | | | | |
| Ghost, popup closed, Enter (11) | local-22.9 | | | | |
| NES, popup closed, Tab Tab (12) | local-22.9 | | | | |
| NES, popup open, Tab (13) | local-22.9 | | | | |
| API dismiss (14) | local-22.9 | | n/a | | |
| Accept rebound, Tab / chord, popup closed (22a/22b) | local-22.9 | | | | |
| Accept rebound, Tab / chord, popup open (23a/23b) | local-22.9 | | | | |
| Restored binding, Tab (25) | local-22.9 | | | | |
| Signed out, popup closed / open (27a/27b) | local-22.9 | must be none | | | no ActivityLog errors |
| (all) | vm-a-22.3.3 | NOT TESTED | | | |

## Recommendation
Pending owner evidence (`spikes/Spike.Copilot/OWNER_STEPS.md`). Decide G-7 from: D1 events fire for Copilot completions and NES; `key-route` shows Tab reaching our filter (TAB or AcceptSuggestion) before Copilot; `key-outcome` shows dismissal after our commit; signed-out run has no `error` lines. If Tab bypasses the filter, G-7 = GO-DEGRADED (commit-key option only).

## Evidence
- Static (done): `artifacts/spikes/SPIKE-005/local-22.9/metadata/` (`members-Language-Suggestions-22.9.txt`, `members-Language-Suggestions-sdk17.14.249.txt`, `members-Editor.Implementation-SuggestionService.txt`, `members-Microsoft.VisualStudio.Editor.Implementation-all.txt`, `types-Microsoft.VisualStudio.Completions.txt`, `types-Microsoft.SqlServer.Management.Copilot.Completions.txt`, `il-excerpts.txt`, `CompletionsProviders.pkgdef.txt`).
- Run (expected): `smoke-install/`, `scenarios/` (Spike.Copilot.log, marks.log, load.log, ActivityLog.xml), `screenshots/`, `observed.md`, `smoke-uninstall/`.
- Log events to read: `suggestion-service`, `ghost-displayed|accepted|dismissed|rejected`, `key-cmd`, `key-outcome`, `key-down`, `key-route`, `cmd-in-key-window`, `chain-probe`, `dismiss`, `uicontext`, `asm-loaded`, `error`.

## Open risks
- Depends on SPIKE-001 (not accepted): view predicate is provisional (legacy SQL LS GUID `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}` via `IVsTextBuffer.GetLanguageServiceID`, ordinal Guid compare), isolated in `ViewPredicate.IsSqlQueryView`. Early start authorized by the main session.
- The SQL language service filter may sit ahead of ours; the chain probe re-attaches once and logs it, so Tab routing may differ before/after re-attach.
- `SuggestionServiceBase` events may not fire for every provider or for NES; D2/D3 are the fallbacks. Option ids in D2 are internal strings (no compile-time reference, but not a contract).
- `Keyboard.IsKeyDown(Tab)` as "accept came from Tab" is a heuristic for the rebound-shortcut case.
- Menu clicks move focus and may dismiss the ghost (lost-focus option); scenario 14 notes it.
- Owner changes settings (sign-in, inline suggestion options, one key binding); OWNER_STEPS section F restores the binding with a screenshot comparison.
