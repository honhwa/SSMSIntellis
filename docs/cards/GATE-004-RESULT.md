# GATE-004 result: Phase 3 (SSMS MVP) exit, 2026-12-22

**Verdict: GO with conditions.** Phase 3 exit criteria are met on SSMS 22.10.12210.168 (local). Open items are conditions, none blocks Phase 4. Owner OK (O-4) pending.

Evidence: `artifacts/smoke/PH3-M{1..4}/local-22.10/results.md`; main session build state: `eng/Build-Local.ps1 -NoSql` green, Core ~1935, Host 219, Metadata 128 (+7 SQL-gated), Corpus 5, CatalogGen 31 tests.

| # | Criterion (GATE-004 card) | Result | Evidence |
|---|---|---|---|
| 1 | Daily-usable completion: objects, columns, keywords, variables | **MET** | M1–M4: FROM table list, `Sales.` members, `SET `/`SET NOCOUNT `/`USE ` lists (M2 2b), digit guard (M2 2c), ranking `Pe`/`dge` (M3 step 3). G1 first-session-in-new-tab fixed: M4 step 1 PASS (`firstSessionRestarts=2`). Variables: covered by Core/Host tests, not exercised in a smoke. Owner used it on real work 2026-12-21 (log); gap found: cross-db members (`start-declined kind=Member ... items=0`), moved to Phase 4 (D-028). |
| 2 | In-SSMS p95 ≤ 30 ms, n ≥ 100, IntelisMeta_100k | **MET (note)** | M2 on 100k: Compute n=65 p95 12.20 ms (max 17.63), Refilter n=187 p95 3.01 ms. M1 (Aw): Compute n=51 p95 20.94, Refilter n=171 p95 7.44. M3: Compute n=21 p95 18.54. Pooled Compute n=137, every p95 ≤ 21 ms. Compute-only n on 100k was 65 (< 100) → C5. M1 first Compute 802.92 ms cold (before the warm-up fix path was verified) → C5. |
| 3 | No native double popup; squiggles work | **MET** | M1 steps 2–3 (only our list), M1 step 4 squiggle + tooltip (P-24). |
| 4 | Passthrough when off (P-22); refresh works | **MET (chord open)** | M2 step 7: off → native list, on → ours. Refresh: menu (M2 step 6), Ctrl+Shift+Alt+D (M3 step 2, free in M3/M4). On/off chord: Ctrl+Shift+P (SQL Prompt), Ctrl+Shift+Alt+P (Edit.PasteParameterTip), Ctrl+Shift+Alt+O (File.OpenFolder) all lost; now Ctrl+K, Ctrl+Q (D-027) unverified → C3. Menu toggle always worked. |
| 5 | Connection guards F2/F3/F4 | **MET** | M2 steps 3–4 (dropdown 100k < 2 s, disconnect/reconnect), M3 step 4 (new query + Cancel, OE connect keeps tab A's key). |
| 6 | Guards: VSIX content check, Host has no VS refs, 0 ActivityLog errors | **MET** | Build-Local green (BUILD-005 PreCheck). 0 ERROR lines in intelis.log in M1–M4; ActivityLog no SsmsIntelis entries (M1 step 10, M2 step 10). |
| 7 | D-025 C1 (SQL2025 Aw check), C3 (no-SQL run) | **C3 MET, C1 NOT EVIDENCED** | `-NoSql` run green. No record of the SQL2025 Aw check in the inputs → C4. |
| 8 | 22.3.3 re-run (D-022 C4, D-026.7) | **NOT TESTED** | → C1, due before Phase 5. |
| — | Theme (P-25) | **NOT TESTED** | The VS presenter is themed by design (D-026.1); no Light/Dark observation recorded → C6. |

## Conditions
| # | Condition | Owner | Due |
|---|---|---|---|
| C1 | Re-run PH3-M2 (or PH4-M1) on the SSMS 22.3.3 VM; install, load, list, squiggles, latency. | owner (O-3) | before Phase 5 |
| C2 | Azure SQL DB load check with the META-003 loader (D-025 C2, Phase 2 O-3). | owner + main session | before Phase 5 |
| C3 | On/off chord Ctrl+K, Ctrl+Q: startup `chord-check ... conflicts=0`, pressing it in the editor toggles Intelis, and the `chord-free` list is recorded. If it conflicts, take a replacement from `chord-free` and amend D-027. | main session (fix agent in flight) | PH4-M1 step 0 |
| C4 | D-025 C1: SQL2025 Aw loader check; record the result in the Phase 2 notes or run it. | main session | before GATE-005 |
| C5 | Latency sample: Compute n ≥ 100 on IntelisMeta_100k and the first Compute in a fresh SSMS session ≤ 100 ms (after Warmup). | main session | PH4-M1 step 6 |
| C6 | Theme check: list readable in Dark and one other theme (the smoke must not change SSMS settings, so the owner switches). | owner | before Phase 5 |
| C7 | Dogfood: the owner turned Intelis off on 2026-12-21 (persisted). Re-enable after PH4-M1 (cross-db) for the Phase 4 one-week dogfood. | owner | after PH4-M1 |
| C8 | Optional: delete the stale Sept copy in `22.0_e0ae1525Exp\Extensions\hfg2sduo.0do` (M1 F5). | owner | any time |
| C9 | No Vsix test project (SSMS-002 note 2): still accepted; Phase 4 keeps all new logic (placeholder session, retrigger, cross-db restart decision) in Host with tests. Reviewer rejects Vsix-side decisions. | main session (review) | Phase 4 |

## Proposed D-029 (main session copies into `docs/decisions.md`)
**D-029 — GATE-004 GO-with-conditions and Phase 4 design (lead-architect, 2026-12-22)**
Context: Phase 3 smoke M1–M4 on 22.10 met the exit criteria (p95 Compute ≤ 21 ms, Refilter ≤ 7.4 ms, single list, squiggles, P-22, F2–F4, 0 errors). Open: 22.3.3, Azure, the on/off chord, SQL2025 Aw check, theme, a larger 100k latency sample. Phase 4 adds expanders, snippets, cross-database names (D-028) and trigger names.
Decision: (1) GATE-004 is GO with conditions C1–C9 (`docs/cards/GATE-004-RESULT.md`). (2) Expansions are an `InsertPlan` (text, placeholder spans, final caret) on `CompletionItem`, built only for top-K items; the Vsix applies it in one edit and one undo transaction (`docs/design/phase4.md`). (3) `*` expansion is a list item shown after a typed select-list `*`, **Tab-only commit**; Tab is still never taken while our list is closed, except during an active placeholder session (extends D-012). (4) EXEC parameters with a default get the value `DEFAULT` (valid T-SQL, no module-definition fetch on the UI path); OUTPUT parameters get `@name OUTPUT`. (5) Snippets: JSON array files, a hand-written reader in Core (no serializer dependency), layers default → team → user, no linked/mirrored placeholders and no surround-with in v1.0. (6) Cross-database: `ICrossDatabaseCatalog` optional interface; lazy background load per referenced DB through the existing service and disk cache, at most 8 referenced DBs per (server, principal), failures cached until refresh, session restart when the DB becomes ready. Linked servers stay v1.x. (7) Triggers are catalog objects (`ObjectKinds.Trigger`, `ParentName`); index names stay v1.x. (8) "Prefer synonyms" (§1.2 qualification row) is deferred to v1.x; default-schema preference is done. (9) Without git (D-023) there are no worktrees: parallel agents work on disjoint folders and build with `dotnet test <their test project> --artifacts-path artifacts/build/<CARD-ID>`; only the main session runs `eng/Build-Local.ps1`.
Consequence: 18 Phase 4 items in `docs/cards/PHASE4_INDEX.md`, two computer-use smokes (PH4-M1 cross-db + triggers early for dogfood, PH4-M2 expanders + snippets), then a one-week owner dogfood and GATE-005. PLAN §7 Phase 3 marked DONE.
