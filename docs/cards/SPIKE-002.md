# SPIKE-002  Command filter ahead of the SQL LS + native auto-list suppression with squiggles (spike c)

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading, hot-path
- **Context (read only these):** PLAN.md §0.1 (rows "Suppress native completion via settings", "22.6.0" timeline), §5.3 items 1–3, §8 row "Can't cleanly suppress native completion"; rules P-22, P-23, P-24, P-26; `docs/decisions.md` D-003 (rungs R1–R4, checks S1–S6); `docs/spikes/SPIKE-001.md`; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.Suppression/`.
- **Task:** (1) Attach an `IOleCommandTarget` via `IVsTextView.AddCommandFilter` on views matching the SPIKE-001 predicate and prove it sits ahead of the SQL language service for `TYPECHAR`, `BACKSPACE`, `RETURN`, `TAB`, `COMPLETEWORD`, `SHOWMEMBERLIST`, `PARAMINFO`, `QUICKINFO` (including whether the LS inserts its own filter after ours, and a re-attach strategy if it does). (2) Walk the suppression ladder in D-003 in order (R1 command-level + dismiss native completion set after forwarding `TYPECHAR`; R2 MEF presenter/broker interception; R3 per-language auto-list preference with a 22.3–22.5 vs 22.6+ version switch and guaranteed restore), stopping at the first rung that passes checks S1–S6 on local-22.9 (D-010; 22.3.3 optional in Phase 0). Record every rung tried and why it failed. A spike toggle command switches passthrough on/off for S4. Never leave a user setting changed after the spike exits.
- **Inputs / examples:** Keystroke scenarios for S1 (write them into `OWNER_STEPS.md`, the owner replays them and screen-records at 60 fps): `SELECT * FROM dbo.` (dot trigger), `SELECT * FROM Sy` (letter trigger), `EXEC sp_`, `USE ` then letter, Ctrl+Space mid-identifier, Ctrl+J on empty line, Backspace over a dot, typing fast (≥ 10 chars/s) through a member list trigger; 20 scenarios total. S2 script: `SELEC 1;` and `SELECT * FROM dbo.NoSuchTable;` must show error squiggles.
- **Acceptance:**
  - `docs/spikes/SPIKE-002.md` in spike note format with `Gate: G-4=<GO R1|GO R2|GO R3|GO-DEGRADED R4|NO-GO>`, a table `rung × build × S1..S6 → pass/fail + note`, and the chain-order evidence for (1).
  - Recommendation states the exact mechanism (interfaces, call site, timing relative to forwarding) the Phase 3 `NativeSuppression` should implement, plus per-build switches if any.
  - Measured added latency of our filter on `TYPECHAR` (median/p95 over ≥ 200 keystrokes, no-op trigger logic).
  - Evidence (recordings index, logs) under `artifacts/spikes/SPIKE-002/<vm-label>/`.
  - Delivered before any SSMS run (D-010): `spikes/Spike.Suppression/OWNER_STEPS.md` targeting the dev box SSMS 22.9, with one section per rung, the 20 scenarios, an S1–S6 checklist the owner fills in (`artifacts/spikes/SPIKE-002/local-22.9/checklist.md`), recording file names, and a restore-verification step for S5.
  - Required evidence column: `local-22.9` (≥ 22.6, so it covers Unified Settings). 22.3.3 is optional. G-4 is then "provisional until 22.3.3", and R3's 22.3–22.5 classic-settings branch is recorded as unverified: R3 must not ship until verified on 22.3 (D-003).
- **Out of scope:** Our popup UI, Copilot (SPIKE-005), connection, `src/` changes, disabling IntelliSense as a whole (forbidden by P-24).
- **Owner action:** Perform the scenarios in `spikes/Spike.Suppression/OWNER_STEPS.md` on the dev box (SSMS 22.9) with screen recording; fill the checklist; return artifacts. Owner decides on R4 if R1–R3 fail.
- **Depends on:** SPIKE-001 (accepted). **Parallel group:** P4 (folder `spikes/Spike.Suppression/`).
- **Time box:** 3 days agent work + 2 owner VM sessions. If R1 and R2 both fail by end of day 2, report early to lead-architect.
- **PLAN rules:** P-22, P-23, P-24, P-26; §5.3; no UI-thread I/O; guarded entry points; ordinal comparisons.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **prep accepted** 2026-09-14 (code + OWNER_STEPS; started early on provisional LS-GUID predicate pending SPIKE-001). Card stays open for the owner run and G-4.
- Findings (prep round 1, fixed): R3 restore ignored persisted state; now RESTORE_OK checks value + persisted. No Unified Settings reset API exists (ISettingsWriter: EnqueueChange/EnqueueArrayChange/RequestCommit/Commit only), so R3 cannot restore a never-set option cleanly → weighs against R3 at G-4.
- Notes: tc-lat logging cost on UI thread is outside the measured window; R3 uses internal SVsUnifiedSettingsManager GUID (non-SDK, P-23 risk); predicate must be swapped to SPIKE-001's result before G-4 is final.
