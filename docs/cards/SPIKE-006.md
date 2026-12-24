# SPIKE-006  IAsyncCompletionSource prototype vs custom popup (spike f)

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading, hot-path
- **Context (read only these):** PLAN.md §7 Phase 3 exit criteria (p95 ≤ 30 ms), §5.3 item 1–2, §5.4; `docs/decisions.md` D-003 (G-3); `docs/spikes/SPIKE-001.md`; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.AsyncCompletion/`.
- **Task:** Build a strictly time-boxed `IAsyncCompletionSourceProvider` + `IAsyncCompletionCommitManagerProvider` for the SPIKE-001 SQL content type, returning a static list of 5,000 items (mixed glyphs via `KnownMonikers`). Answer: does it activate at all on the legacy SQL LS buffer; does it produce a double popup with the native list (with and without a no-op command filter); can Ctrl+Space open it when the LS handles `COMPLETEWORD`; can commit be Tab / Enter / both per item; filter latency (keystroke → list updated, median/p95 over ≥ 100 keystrokes); theming in Dark/Light; interplay with Copilot ghost text if present. Evaluate against G-3 in D-003.
- **Inputs / examples:** Items `Item0000`…`Item4999`; filter scenario: type `Item4` then `9` then Backspace.
- **Acceptance:**
  - `docs/spikes/SPIKE-006.md` in spike note format with `Gate: G-3=<custom popup|async completion presenter>`; table `question × build → result`; latency numbers.
  - Delivered before any SSMS run (D-010): `spikes/Spike.AsyncCompletion/OWNER_STEPS.md` targeting the dev box SSMS 22.9, with scenarios, screenshot names, an observation sheet (`artifacts/spikes/SPIKE-006/local-22.9/observed.md`), and the latency log file the agent collects.
  - Required evidence column: `local-22.9`. 22.3.3 is optional; G-3 is "provisional until 22.3.3".
- **Out of scope:** Production popup, real completion data, `src/` changes. Stop at the time box even if incomplete; report what is unknown.
- **Owner action:** Perform the UI scenarios in `spikes/Spike.AsyncCompletion/OWNER_STEPS.md` on the dev box (SSMS 22.9).
- **Depends on:** SPIKE-001 (accepted). **Parallel group:** P4 (folder `spikes/Spike.AsyncCompletion/`).
- **Time box:** 1 day agent work (hard) + 1 owner VM session.
- **PLAN rules:** §5.4, P-24 (no IntelliSense disable), no UI-thread I/O, guarded entry points, ordinal comparisons.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **prep accepted** 2026-09-14 (code + OWNER_STEPS; provisional LS-GUID predicate pending SPIKE-001). Card stays open for the owner run and G-3.
- Reviewed: providers on "any" return null unless the LS GUID matches (positive result cached per buffer, no COM call off UI thread); 5,000 items built once, one shared CompletionContext; VSIX holds only Spike.AsyncCompletion.dll; latency script only validated on synthetic log.
- Notes: registering on "any" means the broker instantiates our providers for every editor (returns null); acceptable for the spike, not for production — G-3 must name the real content type from SPIKE-001.
