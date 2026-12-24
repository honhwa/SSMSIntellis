# SPIKE-003  Connection bridge via reflection + connection/DB change events (spike d, part 1)

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading
- **Context (read only these):** PLAN.md §0.1 (rows "ServiceCache.ScriptFactory…", "22.3.0", "22.4.1 DB dropdown fix"), §5.1 reference policy, §5.7; rule P-20; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.Connection/`.
- **Task:** From `ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo` (compile-time `SqlWorkbench.Interfaces` only), read `UIConnectionInfo` **by reflection** with cached delegates: `ServerName`, `UserName`, `AuthenticationType` (record all observed values and their meaning), `AdvancedOptions` keys (incl. `DATABASE`, encrypt/trust). Record the declaring assembly identity of `UIConnectionInfo` on each build (expected RegSvrEnum 17.100 vs 18.100). Map window frame/view → connection key. Find how to detect: DB dropdown change, `USE x` executed, Change Connection, Disconnect, new query from OE node, window with no connection. Candidates to try: ScriptFactory/editor events, `IVsMonitorSelection`/selection events, DTE window/command events around Execute and Change Connection; fallback = poll on focus + after execute (measure staleness). Measure cost and thread affinity of each read (must be callable without I/O; state whether it requires the UI thread). Never log password values (log `Password.Length` only).
- **Inputs / examples:** Owner scenario list (write into `OWNER_STEPS.md`): Windows auth to `SQLTEST` DB `IntelisA`; switch dropdown to `IntelisB`; run `USE IntelisA;`; Change Connection to SQL auth login `intelis_sql`; open second query window to another server/instance; disconnect; reconnect. Expected per step: logged (server, database, auth type) matches what the SSMS status bar shows.
- **Acceptance:**
  - `docs/spikes/SPIKE-003.md` in spike note format with `Gate: G-5=<GO|GO-DEGRADED (poll)|NO-GO>`; a table `scenario step × build → server | db | auth | detected by (event name / poll) | latency`.
  - Member list of `UIConnectionInfo` (name, type, declaring assembly) for both builds, and the minimal member set Phase 3 needs, flagged if any member differs by build.
  - No UI-thread I/O; no exceptions in ActivityLog; null connection handled.
  - Delivered before any SSMS run (D-010): `spikes/Spike.Connection/OWNER_STEPS.md` targeting the dev box SSMS 22.9, including a T-SQL setup script for `IntelisA`/`IntelisB`/`intelis_sql`, the UI scenario steps, what the owner notes from the status bar per step (`artifacts/spikes/SPIKE-003/local-22.9/observed.md`), and the exact log files the agent collects.
  - Required evidence column: `local-22.9`. 22.3.3 is optional. G-5 is "provisional until 22.3.3", and the RegSvrEnum 17.100 (22.3) member identity is marked unverified.
- **Out of scope:** Entra/MFA (SPIKE-004), opening SQL connections, SqlClient, `src/` changes.
- **Owner action:** O-6; perform the UI scenarios in `spikes/Spike.Connection/OWNER_STEPS.md` on the dev box (SSMS 22.9).
- **Depends on:** BUILD-003, COMPAT-002 (vm-a PASS + local-22.9 PASS). **Parallel group:** P3 (folder `spikes/Spike.Connection/`).
- **Time box:** 2 days agent work + 1 owner VM session.
- **PLAN rules:** P-20, §5.1 reference policy (no compile-time ConnectionInfo/RegSvrEnum), no UI-thread I/O, guarded entry points, ordinal comparisons.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
