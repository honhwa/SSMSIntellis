# DOCS-001  Merge and format spike notes into docs/spikes.md

**Status: dropped (D-017).** GATE-001 reads `docs/spikes/*.md` directly. Do not assign.

- **Agent / Tier:** docs / T1
- **Labels:** docs
- **Context (read only these):** `docs/cards/PHASE0_INDEX.md` section "Spike note format"; `docs/spikes.md`; `docs/spikes/COMPAT-002.md`, `docs/spikes/SPIKE-001.md`, `SPIKE-002.md`, `SPIKE-003.md`, `SPIKE-006.md`, `SPIKE-007.md`. SPIKE-004/005 are deferred (D-012).
- **Task:** Fill the table rows a–g in `docs/spikes.md` by copying header lines from the spike notes, add a Details section with links, and fix Markdown formatting in the notes without changing their meaning.
- **Inputs / examples:**
  1. Row → source note(s): a ← COMPAT-002; b ← SPIKE-001; c ← SPIKE-002; d ← SPIKE-003; e ← none (deferred); f ← SPIKE-006; g ← SPIKE-007.
  2. Cell mapping per row (copy verbatim, no rewording): `Tried` ← `Tried-summary:` value; `22.3.3` ← the `22.3.3=` value of `Status:`; `Latest` ← the `latest=` value of `Status:` including the parenthesized version; `Recommendation` ← `Recommendation-summary:` value followed by ` (` + `Gate:` value + `)`.
  3. Row d: cells from SPIKE-003, with ` <br>Entra MFA: NOT TESTED – deferred by owner (D-012)` appended to the Recommendation cell. Row e: `Tried` = `—`, `22.3.3` and `Latest` = `NOT TESTED`, `Recommendation` = `NOT TESTED – deferred by owner (D-012) (G-7)`.
  4. Escape any `|` inside copied values as `\|`.
  5. Append to `docs/spikes.md` after the table: `## Details` then one bullet per note in ID order: `- [<ID> <Title>](spikes/<ID>.md)` where Title is the text after the ID in the note's `# ` heading.
  6. Formatting fixes allowed in the notes only: exactly one `# ` heading; section headings `## Question`, `## Tried`, `## Findings`, `## Recommendation`, `## Evidence`, `## Open risks` in that order; tables with a header separator row and equal column counts; no trailing spaces; one blank line between blocks; files end with a newline. Do not change any other text.
  7. If a note is missing, or misses a header line or a required section: do not invent content; leave the affected `docs/spikes.md` cells as `MISSING`, and list `<ID>: missing <line/section>` in the report.
  8. Example: note header `Status: 22.3.3=PASS; latest=PARTIAL (22.10.0)`, `Tried-summary: MEF listener and DTE fallback on 9 window kinds`, `Recommendation-summary: Filter on LS GUID; MEF primary.`, `Gate: G-2=GO` → row b cells `MEF listener and DTE fallback on 9 window kinds | PASS | PARTIAL (22.10.0) | Filter on LS GUID; MEF primary. (G-2=GO)`.
- **Acceptance:** Every row a–g filled or `MISSING`; every non-MISSING cell is a verbatim copy per mapping; Details section has 6 links (COMPAT-002, SPIKE-001, 002, 003, 006, 007) that resolve to existing files; `git diff`-style comparison of each note shows only the whitespace/heading/table fixes listed in item 6.
- **Out of scope:** Interpreting results, the go/no-go decision, editing cards or `docs/decisions.md`.
- **Owner action:** none.
- **Depends on:** COMPAT-002, SPIKE-001, SPIKE-002, SPIKE-003, SPIKE-006, SPIKE-007 (all accepted). **Parallel group:** P5 (folder `docs/spikes*`).
- **PLAN rules:** §7 Phase 0 exit ("Written findings in docs/spikes.md").
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
