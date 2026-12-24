# GATE-001  Phase 0 go/no-go

- **Agent / Tier:** lead-architect / T3
- **Labels:** docs
- **Context (read only these):** `docs/decisions.md` D-003, D-015, D-017, D-018a/b; the notes in `docs/spikes/*.md` directly (DOCS-001 dropped, D-017); PLAN.md §7 Phase 0 row.
- **Task:** Evaluate G-1…G-8 from D-003 against the spike results. Record the outcome as a new decision (accepted popup approach, accepted suppression rung, degraded paths for connection/Entra/Copilot/dev loop) and list follow-up cards for Phase 3. Present go/no-go to the owner. After the main session accepts all Phase 0 cards and the owner approves, update PLAN.md §7 Phase 0 status.
- **Inputs / examples:** Phase GO requires G-1, G-2, G-3 decided and G-4 at R1 or R2 (or R4 with explicit owner approval). R3 is excluded (D-018a). `local-22.10` evidence from the main session's computer-use runs (D-015) fills the latest column. The G-5 result must state the ServiceCache access path (reflection vs a second compile-time reference, D-018b) and list the PLAN §5.1/§5.7 fix as a follow-up. The gate is a decision record plus the owner's OK (D-017). G-5…G-8 never block; they set degraded modes. A latest cell of `NOT TESTED` is decided per D-003: record "GO (22.3.3 only)" and list the latest re-runs as mandatory follow-ups. Refusal below 22.3 = runtime guard (D-007). G-6 and G-7 are recorded as "NOT TESTED – deferred by owner" (D-012); do not wait for SPIKE-004/005.
- **Acceptance:** New decision entry in `docs/decisions.md` referencing D-003 with a per-gate result line; owner approval recorded; PLAN.md §7 Phase 0 status updated only after approval.
- **Out of scope:** Code, reviews of spike code, Phase 1 cards.
- **Owner action:** Approve or reject the gate (and R4 if proposed).
- **Depends on:** SPIKE-002, SPIKE-006, SPIKE-003 (accepted). **Parallel group:** P6.
- **PLAN rules:** §7 Phase 0 exit criteria, §8 suppression fallback ladder, P-24.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
