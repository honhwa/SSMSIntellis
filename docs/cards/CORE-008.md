# CORE-008  Phase 4 contracts: enums, InsertPlan, ICrossDatabaseCatalog, options, Triggers candidates

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** contracts, hot path, P-13
- **Context (read only these):** `docs/design/phase4.md` §1; `docs/design/core-contracts.md` §3; `docs/design/matcher-ranker.md` §1–§2, §6–§7; files `src/SsmsIntelis.Core/Catalog/{ObjectKinds,CatalogObject}.cs`, `Completion/{Enums,CompletionItem,CompletionOptions,CandidateProvider,Ranker}.cs`.
- **Task:** add exactly the §1 contract surface, no behaviour beyond it:
  1. `ObjectKinds.Trigger`, `CatalogObject.ParentName` (new ctor overload; old ctor unchanged), `CandidateKinds.Triggers/Snippets/StarExpansion`, `CompletionItemKind.Trigger/Snippet/StarExpansion` (appended).
  2. `ICrossDatabaseCatalog`, `InsertPlan` + `PlaceholderSpan` (validation, `NormalizeNewlines`), `CompletionItem` overload with `Plan`/`CommitTabOnly` (Plan set ⇒ InsertText == Plan.Text).
  3. `CompletionOptions` additions with the listed defaults (`AliasOptions`, `ColumnQualification`, `JoinRules` types in `Completion/`); options are copied, never mutated during a request.
  4. `Snippet`, `SnippetCatalog` skeleton (`Empty`, `Items`, `TryGet`) in `Core/Snippets/`.
  5. Triggers candidate source (unqualified and `schema.` member, filtered by Allowed) per §1; Ranker weight rows: Triggers 800 wherever Tables appear in a context table; Snippets = that context's Keywords weight − 1. Empty `CandidateProvider.Snippets.cs` hook called from `Collect`.
- **Inputs / examples:** `new InsertPlan("a\nb", [ (2,1,"x") ], 3).NormalizeNewlines("\r\n")` → Text `a\r\nb`, span (3,1), caret 4. Overlapping or out-of-range spans → `ArgumentException`. A fake catalog with trigger `dbo.trg_A` (ParentName `dbo.T`) and Allowed = Triggers, Filter `trg` → one item, Kind Trigger, Detail `dbo.T`.
- **Acceptance:** new tests in `tests/SsmsIntelis.Core.Tests/Phase4/Contracts/` (InsertPlan validation + newline table ≥ 10 rows, Triggers candidates ≥ 5 rows, options defaults). All existing Core tests unchanged and green: `dotnet test tests/SsmsIntelis.Core.Tests -c Release --artifacts-path artifacts/build/CORE-008` (net10.0 and net48). No change to existing item order or text for any existing test.
- **Out of scope:** any expander, snippet parsing, cross-db resolution, analyzer changes.
- **Depends on:** — (GATE-004). **Parallel group:** G0 (with CAT-004). **Owns:** the files listed in Context + `Core/Catalog/ICrossDatabaseCatalog.cs`, `Core/Completion/InsertPlan.cs`, `Core/Snippets/{Snippet,SnippetCatalog}.cs`, `Core/Completion/CandidateProvider.Snippets.cs`.
- **PLAN rules:** §5.5, P-13, P-19 (no allocation added to the match loop), core-contracts E-rules, reference policy (Core has no new package references).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
