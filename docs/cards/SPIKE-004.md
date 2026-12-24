# SPIKE-004  Entra ID / MFA metadata connection path + SqlClient binding (spike d, part 2)

**Status: deferred (D-012).** Never started. G-6 = "NOT TESTED – deferred by owner". Do not assign.

- **Agent / Tier:** ssms-integration / T3
- **Labels:** ssms-internal, threading
- **Context (read only these):** PLAN.md §0.1 (rows "Reference SSMS's Microsoft.Data.SqlClient", "22.3.0"), §5.1 reference policy, §5.7 "Auth", §8 row "Entra/MFA"; rule P-21; `docs/spikes/SPIKE-003.md`; `docs/cards/PHASE0_INDEX.md` ("Spike working rules", "Spike note format"); `spikes/Spike.Entra/`, `spikes/Spike.Entra.Sql/`.
- **Task:** For a query window connected with Entra MFA, determine in order: (A) does SSMS expose a reusable token or token provider (e.g. an access token on the connection info, `AdvancedOptions` keys, auth-type specific members) readable by reflection; (B) otherwise, does `Authentication=ActiveDirectoryInteractive` in `Spike.Entra.Sql` (SqlClient compile-time only, `Private=false`) work with the SqlClient token cache so the user signs in at most once per SSMS session; (C) otherwise, script-local mode with a visible status. Also record which `Microsoft.Data.SqlClient` assembly SSMS has loaded on each build (identity, path) and prove an `AppDomain.AssemblyResolve` fallback binds our library to it. All SQL work (`SELECT DB_NAME(), SUSER_SNAME()`) runs off the UI thread; the interactive prompt must not deadlock or block the UI thread (document which thread/owner window it needs).
- **Inputs / examples:** Owner scenario: sign in to Azure SQL DB with Entra MFA in SSMS; trigger spike query 3 times in one session; restart SSMS and trigger again; also one Windows-auth window to confirm no regression. Count interactive prompts per step.
- **Acceptance:**
  - `docs/spikes/SPIKE-004.md` in spike note format with `Gate: G-6=<GO A|GO B|GO-DEGRADED C>`; table `step × build → path used | prompts | result | thread`.
  - SqlClient loaded-identity table for both builds and AssemblyResolve outcome.
  - `build\Check-VsixContent.ps1` passes on the spike VSIX (no SqlClient shipped). No token or password values in any log or artifact.
  - Delivered before any SSMS run (D-010): `spikes/Spike.Entra/OWNER_STEPS.md` targeting the dev box SSMS 22.9, with each sign-in step, a prompt-count table the owner fills (`artifacts/spikes/SPIKE-004/local-22.9/prompts.md`), and the exact log files the agent collects (with a redaction check: no tokens/passwords).
  - Required evidence column: `local-22.9`. 22.3.3 is optional (its SqlClient 6.1.3 identity is marked unverified); G-6 is "provisional until 22.3.3".
- **Out of scope:** Metadata loading, caching, Windows/SQL-auth reading (SPIKE-003), `src/` changes.
- **Owner action:** O-7; perform every MFA sign-in in `spikes/Spike.Entra/OWNER_STEPS.md` on the dev box (SSMS 22.9).
- **Depends on:** SPIKE-003 (accepted). **Parallel group:** P4 (folders `spikes/Spike.Entra/`, `spikes/Spike.Entra.Sql/`).
- **Time box:** 1.5 days agent work + 1 owner VM session.
- **PLAN rules:** P-21, §5.1 reference policy (SqlClient only in the SQL library, AssemblyResolve fallback), no UI-thread I/O or SQL, guarded entry points.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
