# DOCS-002  User guide: shortcuts, expanders, snippets, cross-database

- **Agent / Tier:** docs / T1 (haiku)
- **Labels:** docs
- **Context (read only these):** PLAN.md §1.1 row "Refresh suggestions" (line starting `| Refresh suggestions`); `docs/design/phase4.md` §1 (CompletionOptions block only), §2 first two bullets of "Member rules", §4 E1–E6 first sentence each and the E1 examples, §5 whole; `src/SsmsIntelis.Core/Snippets/DefaultSnippets.json`.
- **Task:** create `docs/user-guide.md` with exactly these sections, in this order, plain Markdown, no emojis, sentences copied or shortened from the sources (no new behaviour):
  1. `# SSMS Intelis user guide`
  2. `## Shortcuts`: a 3-row table `Action | Keys` with Show suggestions = Ctrl+Space, Refresh suggestions and Enable/disable suggestions = the keys written in the PLAN §1.1 row; one sentence: "Both commands are also under Tools > SSMS Intelis."
  3. `## Inserting code`: one bullet per expander E1–E6 (name + first sentence of its rule in plain words) and the E1 examples as a 2-column table `Object | Alias`.
  4. `## Snippets`: the file format paragraph of §5; the placeholder list of §5 as a table `Placeholder | Meaning`; the folders (layers) sentence; the owner rule sentence about `ssf`.
  5. `## Default snippets`: a table `Name | Description` with all 21 entries of `DefaultSnippets.json`, in file order.
  6. `## Other databases`: the two "Member rules" bullets rewritten as user steps (type `OtherDb.` → schemas; `OtherDb.Schema.` → objects), plus: "The first time, the list can take a moment while that database loads. Refresh suggestions also reloads it."
  7. `## Options`: a table `Option | Default` listing every property of the §1 CompletionOptions additions block with its default as written there.
- **Inputs / examples:** row example for section 5: `| ssf | SELECT * FROM |`.
- **Acceptance:** the file exists with sections 1–7 in order; table 5 has 21 rows matching the JSON names and descriptions exactly (check with `ConvertFrom-Json` and `Select-String`, one PASS line per name); no other file changed.
- **Out of scope:** README, CHANGELOG (Phase 5).
- **Depends on:** CAT-004 accepted; best run after SMOKE-001 so the shortcut row is final. **Parallel group:** G3 (docs only, no shared files). **Owns:** `docs/user-guide.md`.
- **PLAN rules:** §1.1, §1.2, §1.4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
