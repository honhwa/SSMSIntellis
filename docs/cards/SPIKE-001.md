# SPIKE-001  Attach to SQL query views: content type, LS GUID, attach path (spike b)

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading
- **Context (read only these):** PLAN.md §0.1 (rows "Legacy SQL language service", "Arm64"), §5.2, §5.1 reference policy; rule P-26; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.Attach/`.
- **Task:** Find a deterministic predicate that identifies SSMS T-SQL query editor views, and the attach path to use. Log, for every text view created in SSMS: content type name + base-type chain, text view roles, `IVsTextBuffer.GetLanguageServiceID`, document moniker, window caption, and whether a DTE `WindowActivated` path sees the same view. Cover these window kinds on both builds: New Query, opened `.sql` file, OE "Script As → New Query Editor Window", SQLCMD-mode query, split window (same doc), float/re-dock tab, reopen after close, and non-query editors (XML plan `.sqlplan` open as XML, `.txt`, Output window, results-to-text) to prove they are excluded. Verify the MEF listener fires for each query view exactly once and that the DTE fallback with a registered-view set does not double-hook.
- **Inputs / examples:** Expected hypothesis (§5.2): content type derives from the legacy "SQL" language service; LS GUID `{c4d96929-…}` (record the full GUID). Logging must be queued from the UI thread and written on a background thread.
- **Acceptance:**
  - `docs/spikes/SPIKE-001.md` in the spike note format with `Gate: G-2=<GO|NO-GO>`, a table `window kind × build → content type | base types | roles | LS GUID | MEF fired count | DTE seen`.
  - A recommended filter predicate (content type name and/or LS GUID, ordinal comparisons) and attach path (MEF primary / DTE fallback / both), with evidence it is identical on 22.3.3 and latest, or the per-build difference.
  - Evidence logs under `artifacts/spikes/SPIKE-001/<vm-label>/`. No exceptions from `Spike.Attach` in ActivityLog.
  - Delivered before any SSMS run (D-010): `spikes/Spike.Attach/OWNER_STEPS.md` per the index "Spike working rules" rule 3, targeting the dev box SSMS 22.9 (window-kind UI script for the owner, exact artifact list under `artifacts/spikes/SPIKE-001/local-22.9/`). The agent builds, installs, collects logs.
  - Required evidence column: `local-22.9`. The 22.3.3 column is optional (`NOT TESTED` allowed); G-2 is then "provisional until 22.3.3" (D-010).
- **Out of scope:** Command filters, suppression, connection, `src/` changes.
- **Owner action:** Perform the UI scenarios in `spikes/Spike.Attach/OWNER_STEPS.md` on the dev box (SSMS 22.9); 22.3.3 optional.
- **Depends on:** BUILD-003, COMPAT-002 (vm-a PASS + local-22.9 PASS). **Parallel group:** P3 (folder `spikes/Spike.Attach/`).
- **Time box:** 1 day agent work + 1 owner VM session.
- **PLAN rules:** P-26, §5.1 reference policy, no UI-thread I/O, guarded entry points.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** 2026-09-15. G-2=GO, provisional until 22.3.3 (D-010).
- Reviewer spot-check of scenarios\Spike.Attach.log `mef-vs-created`: every query view ct=SQL + LS {c4d96929-…} + PRIMARYDOCUMENT; non-query views differ in LS GUID (text/plaintext/Output {8239bec4-…}, XML {f6819a78-…}). No Spike.Attach errors.
- Predicate for Phase 3: `[ContentType("SQL")]` + PrimaryDocument role on IVsTextViewCreationListener, confirmed by LS GUID (ordinal). No DTE fallback.
- Decision (reviewer): SPIKE-002/005/006 keep their provisional LS-GUID-only predicate for the owner runs — on the observed 22.9 data it selects exactly the same views as the 3-term predicate, so no rebuild is needed. SPIKE-006 G-3 must still name ContentType "SQL" instead of "any".
- Notes for Phase 3 design: (1) Window > Remove Split closes the ORIGINAL view and keeps the new one — controllers must be per view and survive the first view closing while the buffer lives; (2) views are created in bursts when SSMS restores open tabs at startup — attach must be cheap; (3) re-dock NOT TESTED (Dock greyed out); scenario 13/14 attribution inferred; the owner skipped the final uninstall (main session ran it, pass).
