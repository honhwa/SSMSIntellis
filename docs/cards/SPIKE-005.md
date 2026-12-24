# SPIKE-005  Copilot ghost text / NES detection and Tab ownership (spike e)

**Status: deferred (D-012).** Prep code in `spikes\Spike.Copilot\` is kept (reviewed, builds). G-7 = "NOT TESTED – deferred by owner". Do not assign.

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading, hot-path
- **Context (read only these):** PLAN.md §0.1 (rows "22.2.1", "22.5.0", "22.5.2", "Copilot / Tab coexistence"), §5.1 reference policy, §5.3 "Copilot ghost text" bullet; rule P-23; `docs/spikes/SPIKE-001.md`; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.Copilot/`.
- **Task:** On SQL query views, detect when a Copilot inline completion (ghost text) or Next Edit Suggestion is visible, using VS 18 inline-suggestion MEF services from the VS SDK; any Copilot-specific assembly is accessed by reflection only. Determine how Tab reaches Copilot (command chain vs key processor, relative to an `AddCommandFilter` filter). With a spike command toggling a fake "our popup open" flag: flag on → our filter takes Tab and the ghost text is dismissed; flag off → Tab accepts Copilot's suggestion untouched. Check Enter as commit key does not interfere with Copilot. On latest, record the customizable accept shortcut (22.5.0+) and whether rebinding it changes routing.
- **Inputs / examples:** Owner scenarios: type `SELECT ` in a table-rich script until ghost text appears; press Tab with flag off (expect Copilot accept) and on (expect our handler + ghost dismissed); trigger an NES; repeat with Copilot signed out (detection must report "none" and never throw).
- **Acceptance:**
  - `docs/spikes/SPIKE-005.md` in spike note format with `Gate: G-7=<GO|GO-DEGRADED (commit-key option only)>`; table `scenario × build → ghost detected | Tab went to | dismissed | notes`.
  - Named services/types used, with availability per build and a detection cost estimate (must not add work on every keystroke beyond an O(1) state read).
  - No exceptions in ActivityLog with Copilot absent/signed-out.
  - Delivered before any SSMS run (D-010): `spikes/Spike.Copilot/OWNER_STEPS.md` targeting the dev box SSMS 22.9, with sign-in, enabling code completions (off by default from 22.5.2), the spike toggle command, each Tab scenario with the expected observation, an observation sheet (`artifacts/spikes/SPIKE-005/local-22.9/observed.md`), and the exact log files the agent collects.
  - Required evidence column: `local-22.9`. 22.3.3 is optional (its default-on completions and no customizable accept shortcut are marked unverified); G-7 is "provisional until 22.3.3".
- **Out of scope:** Native auto-list suppression (SPIKE-002), popup UI, `src/` changes.
- **Owner action:** O-8; on the dev box (SSMS 22.9) sign in to Copilot, enable code completions, and perform the scenarios in `spikes/Spike.Copilot/OWNER_STEPS.md`.
- **Depends on:** SPIKE-001 (accepted). **Parallel group:** P4 (folder `spikes/Spike.Copilot/`).
- **Time box:** 1.5 days agent work + 1 owner VM session.
- **PLAN rules:** P-23, §5.1 reference policy, §5.3 Copilot rule, no UI-thread I/O, guarded entry points.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **prep accepted** 2026-09-15 (resumed once after an API rate-limit stop; code + OWNER_STEPS; provisional LS-GUID predicate pending SPIKE-001). Card stays open for the owner run and G-7.
- Reviewed: detection via public SDK `SuggestionServiceBase` events → per-view flag (Volatile), O(1) read at Tab; Copilot assembly (Microsoft.VisualStudio.Completions 18.9) never referenced, type names only; logs lengths/flags only; view lookup thread-safe (ConditionalWeakTable) for events that may arrive off the UI thread; KeyRouteProbe is spike-only, observes Tab/Enter with O(1) early return and never sets `handled`.
- Notes: global message/input observers and static service subscriptions are acceptable only in the spike; production detection must be the event flag alone. Risk to confirm in the run: SQL LS filter may sit ahead of ours for Tab (ChainProbe covers it).
