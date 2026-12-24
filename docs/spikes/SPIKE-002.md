# SPIKE-002 Command filter ahead of the SQL LS + native auto-list suppression with squiggles
Status: 22.3.3=NOT TESTED; latest=PENDING owner run (22.9.12105.275)
Tried-summary: DRAFT. Built filter with chain-order probe and re-attach, R1 (swallow + dismiss after forward), R2 (async trigger dismiss + silent legacy presenter), R3 behind switch.
Recommendation-summary: DRAFT, pending evidence. Hypothesis: R1 or R2 suffices; R3 stays last resort, unverified on 22.3, never shipped before 22.3 verification.
Gate: G-4=PENDING (provisional until 22.3.3 once decided)

## Question
1. Does an `IOleCommandTarget` added via `IVsTextView.AddCommandFilter` on T-SQL query views sit ahead of the SQL language service for `TYPECHAR`, `BACKSPACE`, `RETURN`, `TAB`, `COMPLETEWORD`, `SHOWMEMBERLIST`, `PARAMINFO`, `QUICKINFO`? Does the LS insert its own filter after ours, and if so, what is the re-attach strategy?
2. Which is the first D-003 rung (R1, R2, R3) that passes S1-S6 on local-22.9?
3. What is the filter's added `TYPECHAR` latency (median/p95, at least 200 keystrokes, no-op trigger logic)?

## Dependency
- **SPIKE-001 is not accepted yet.** The main session authorized an early start on a provisional view predicate: legacy SQL LS GUID `{c4d96929-a9b0-42cc-b3e0-adac0435d7f2}` via `IVsTextBuffer.GetLanguageServiceID` (Guid value compare), evaluated in an `IVsTextViewCreationListener` (`ContentType("any")`, roles Document/PrimaryDocument), re-checked once after 750 ms when the LS was not yet assigned. It is isolated in `spikes/Spike.Suppression/ViewPredicate.cs` (`IsSqlQueryView`). If SPIKE-001 picks a different predicate, only that method changes. Results here must be re-read against the accepted predicate (for example, split views and SQLCMD views).

## Tried
(Code is ready; owner run pending. Results per build are filled in from `artifacts/spikes/SPIKE-002/local-22.9/`.)
1. Chain-order probe (`ChainProbe.cs`): after attach and at +750 ms, +3 s, and from a menu command, add a throw-away filter. `AddCommandFilter` returns the current head. Compare its COM identity with our filter, then remove the probe. If we are not the head, re-attach (Remove + Add our filter), log it and probe again. Every Exec on the 8 commands logs the legacy/async completion state before and after -> [latest] pending.
2. R1 (`SuppressionFilter.cs`, `NativeCompletion.DismissAll`): swallow `COMPLETEWORD`/`SHOWMEMBERLIST` (S_OK, not forwarded, QueryStatus enabled). On `TYPECHAR` and `BACKSPACE`, forward first, then synchronously `IVsTextView.UpdateCompletionStatus(null, 0)`, `ICompletionBroker.DismissAllSessions` (if active) and `IAsyncCompletionBroker.GetSession(view).Dismiss()` (if active). A coalesced observation 700 ms after the last key (the SQL LS has `CodeSenseDelay`=500 ms) logs lists that open asynchronously after R1's dismissal -> [latest] pending.
3. R2 (`NativeCompletion.cs`): swallow as R1. `IAsyncCompletionBroker.CompletionTriggered` -> `session.Dismiss()` for tracked SQL views (before items or UI). A legacy `IIntellisensePresenterProvider` with `[Order(Before="Default Completion Presenter")]` returns a presenter without UI for `ICompletionSession` on tracked views and dismisses it on the next UI turn. Quick info and signature help sessions are untouched -> [latest] pending.
4. R3 (`R3Settings.cs`, off by default, `enableR3=true` in `%LOCALAPPDATA%\SsmsIntelis\spikes\Spike.Suppression.config`): swallow as R1, plus set the T-SQL auto-list preference off. Version switch from `SSMS.isolation.ini` `InstallationVersion` (SPIKE-007): < 22.6 classic `IVsTextManager2.Get/SetUserPreferences2` `LANGPREFERENCES2.fAutoListMembers` (guidLang = SQL LS). >= 22.6 Unified Settings `ISettingsManager` (service GUID `e3684f31-344e-42ea-9047-b620fdc7ac25`) key `languages.sql.general.showCompletionOnTyping.autoListMembers`. Config `r3Branch=classic|unified` overrides the switch. The current value is written to `Spike.Suppression.r3-snapshot.txt` before any change. Restore runs on leaving R3 (menu), at `DTEEvents.OnBeginShutdown`, and at the next package start if the file is still there (skipped if the value already matches). Each restore logs `RESTORE_OK=` -> [latest] session 2 only if R1 and R2 fail.
5. Latency: every `TYPECHAR` logs Stopwatch ticks (`pre`, `fwd`, `post`, `diagTicks`), formatted after the measured window. `Get-TypecharLatency.ps1` computes the overhead `pre+post-diagTicks` offline (nearest-rank median/p95 per mode, diagnostics off for the verdict) -> [latest] pending.

## Findings
- [latest] Static, read-only inspection of the 22.9 install: `RadLangSvc.pkgdef` `Languages\Language Services\SQL` has `EnableAsyncCompletion`=1, `CodeSenseDelay`=500, `ShowCompletion`=1. Which completion stack shows the T-SQL list (legacy shim or async) is unknown until the run, so R1 and R2 cover both.
- [latest] R3 setting location, 22.6+ (from files): `Common7\IDE\CommonExtensions\Microsoft\Editor\UnifiedSettings\registration.json` defines the per-language template `languages.defaults.general.showCompletionOnTyping.autoListMembers` ("$lang$ is replaced with the individual language moniker"), default true, migration `pass` from SettingsManager `TextEditor.$lang$.Auto List Members`. `Extensions\Application\RadLangSvc.registration.json` (SettingsManifests entry in `RadLangSvc.pkgdef`) uses the moniker `languages.sql.*`. The SQL copy is inferred as `languages.sql.general.showCompletionOnTyping.autoListMembers`. The spike reads 5 candidate monikers read-only at startup to confirm it.
- [latest] `RadLangSvc.registration.json` T-SQL IntelliSense page keys: `enableIntellisense`, `underlineErrors`, `autoOutlining`, `maxScriptSize`, `textCasing`. None of them is auto-list; the spike never writes them (P-24).
- [22.3.3] R3 classic branch (`LANGPREFERENCES2.fAutoListMembers`, storage `Text Editor\SQL\Auto List Members` in the private registry, inferred from the migration path) is **unverified**. Unknown whether 22.3's shell (VS 18.3) already routes the per-language General page through Unified Settings; if so, the switch boundary for this key is not 22.6.
- [latest] Unified Settings service type `SVsUnifiedSettingsManager` is in `Microsoft.Internal.VisualStudio.Interop` (PrivateAssemblies, not in the public SDK). The spike uses a local type with the same GUID.
- [latest] No reset API (checked by reflection over `Microsoft.VisualStudio.Utilities` 17.14.40264 metadata and its XML docs, read-only). `ISettingsWriter` has only `EnqueueChange<T>(key, value[, SettingWriteOptions])`, `EnqueueArrayChange<T>`, `RequestCommit`, `Commit`. `SettingWriteOptions` has only `None`/`ApplyMigration`, and a null value throws. So when the snapshot says the option was not persisted (`persisted=0`, value came from the default), the restore brings back the effective value but leaves an explicitly persisted value. The user's setting is then pinned and no longer follows future SSMS defaults. `RESTORE_OK` requires the effective value **and** the persisted state to match the snapshot. This case logs `RESTORE_OK=0 reason=persisted-state-not-restorable` (menu restore, shutdown restore and startup recovery). The classic branch can't observe the persisted state and logs `RESTORE_OK=UNVERIFIED reason=persisted-state-unobservable-classic`. The snapshot file is deleted once the effective value is back, because retrying cannot fix the persisted state.
- [latest] Build: Release VSIX contains only `Spike.Suppression.dll`, manifest, pkgdef (with `BindingPaths`, D-011, and `Menus`). `build\Check-VsixContent.ps1` exit 0. AnyCPU.

### Chain-order evidence
| View | Build | ours head at +0 / +750 ms / +3 s / menu | nextType at attach | LS filter inserted after ours? | Re-attach count | COMPLETEWORD seen by our filter when Ctrl+Space pressed |
|---|---|---|---|---|---|---|
| New Query | local-22.9 | | | | | |
| Opened .sql | local-22.9 | | | | | |
| (all) | vm-a-22.3.3 | NOT TESTED | | | | |

### Rung x build x checks
| Rung | Build | S1 | S2 | S3 | S4 | S5 | S6 | Note |
|---|---|---|---|---|---|---|---|---|
| R1 | local-22.9 | | | | | | | |
| R2 | local-22.9 | | | | | | | |
| R3 | local-22.9 | NOT RUN | | | | | | Only if R1 and R2 fail |
| R1-R3 | vm-a-22.3.3 | NOT TESTED | | | | | | Optional in Phase 0 (D-010) |

### TYPECHAR latency (diagnostics off, nearest rank)
| Mode | Build | n | median ms | p95 ms | S6 (p95 <= 1 ms) |
|---|---|---|---|---|---|
| Passthrough | local-22.9 | | | | |
| R1 | local-22.9 | | | | |
| R2 | local-22.9 | | | | |

Scope of these numbers: "filter overhead" = `pre + post - diagTicks` inside `Exec`. It does **not** include the spike's own `tc-lat` log line. That line is built (string concatenation, allocations) and enqueued on the UI thread for every `TYPECHAR`, even with diagnostics off, after the measured window closes. So the total per-keystroke cost of the spike build is higher than the filter overhead. Phase 3 must not read the overhead figure as the cost of this spike build, and must not ship per-keystroke string logging on the hot path.

## Recommendation
Pending owner evidence (`spikes/Spike.Suppression/OWNER_STEPS.md`, session 1: P0 baseline, R1, R2; session 2: R3 on request). The final text will state for Phase 3 `NativeSuppression`: interfaces, call site (filter Exec position relative to forwarding, or MEF event/presenter), timing, the re-attach rule if the LS is inserted after us, and per-build switches. If R3 wins, it is provisional and must not ship before verification on 22.3 (classic branch) per D-003/D-010.

## Evidence
Expected under `artifacts/spikes/SPIKE-002/local-22.9/`:
- `smoke-install-session1/`, `smoke-uninstall-session1/` (and `-session2` for R3)
- `session1/`: `Spike.Suppression.log`, `marks.log`, `load.log`, `ActivityLog.xml`, `s5-before.txt`, `s5-after.txt`, `s5-diff.txt`, `latency.txt`
- Recordings index (`recordings/`): `P0-baseline-scenarios.mp4`, `R1-scenarios.mp4`, `R1-S4-toggle.mp4`, `R2-scenarios.mp4`, `R2-S4-toggle.mp4`, (`R3-scenarios.mp4`, `R3-S4-toggle.mp4`)
- `screenshots/`: `options-before/after.png`, `S2-<rung>.png`, `S3-<rung>-quickinfo.png`, `S3-<rung>-paraminfo.png`, (`R3-options-before/during/after-restore/after-restart.png`)
- `checklist.md` (owner S1 per scenario, S1-S6 per rung)
Log events to read: `attach`, `chain-probe`, `chain-reattach`, `list-cmd`, `observed-cmd`, `typechar`, `late-check`, `async-triggered`, `async-items-first`, `legacy-presenter-request`, `mode-changed`, `settings-readback`, `r3-*`, `tc-lat`, `error`.

## Open risks
- Provisional predicate (SPIKE-001 pending): views that get the SQL LS later than 750 ms after creation are not hooked; the log shows them as `not-target`.
- R1's synchronous dismissal cannot catch a list opened asynchronously after `CodeSenseDelay`; `late-check` will show it. The fix would be R2 (event-based), not polling.
- R2 relies on the name `Default Completion Presenter` for ordering; if the real name differs, the legacy provider may never be asked (`legacy-presenter-request` missing while a list is visible).
- The SQL LS may draw its list with its own UI, bypassing both brokers. Then both brokers report inactive while the recording shows a list, and R3/R4 are needed.
- R3 classic writes run on the UI thread (the COM API requires it) and may touch the registry: this conflicts with the no-UI-I/O rule. The shutdown restore is synchronous on the UI thread.
- R3 cannot fully restore an option that was never set: Unified Settings has no reset/remove API, so a default value ends up explicitly persisted (`RESTORE_OK=0 reason=persisted-state-not-restorable`). That breaks "never leave a user setting changed" (S5) for users on the default. If R3 is chosen, this needs an owner decision, or a restore that edits the settings store outside the API (not attempted). On the classic branch the persisted state is not observable at all.
- R3 depends on `SVsUnifiedSettingsManager`, declared locally by its GUID `e3684f31-344e-42ea-9047-b620fdc7ac25` from `Microsoft.Internal.VisualStudio.Interop`. That is an internal, non-SDK contract that SSMS/VS may change or remove in any minor (P-23 breakage risk). If R3 ends up as the chosen rung, Phase 3 needs a guarded lookup, fallback to R4, and a per-minor smoke check.
- Owner judgement of "flash" at 60 fps: a list visible for under 100 ms is an owner decision (D-003 S1).
