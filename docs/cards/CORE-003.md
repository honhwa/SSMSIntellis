# CORE-003  Matcher and TopK

- **Agent / Tier:** core-engine / T2
- **Labels:** hot-path
- **Context (read only these):** `docs/design/matcher-ranker.md` §1 and §6 (ordering rules); `docs/design/core-contracts.md` §1 (E3, E4, E7) and `CharFold`; folder `src/SsmsIntelis.Core/Matching/`.
- **Task:** Implement `MatchKind`, `Matcher.Match/Score` and `TopK<T>` exactly as specified. A standalone component with no dependency on the lexer or analyzer.
- **Inputs / examples:** (candidate, filter → kind) `Orders, Orders → Exact`; `Orders, orders → ExactIgnoreCase`; `OrderLines, Order → Prefix`; `OrderLines, order → PrefixIgnoreCase`; `BusinessEntityAddress, bea → CamelHump`; `BusinessEntity, BusEnt → CamelHump`; `TBL_Contact, tc → CamelHump`; `SalesOrderHeader, sohe → CamelHump`; `XMLParser, xp → CamelHump`; `BusinessEntity, en → WordStart`; `CustomerId, Id → WordStart`; `Customers, stome → Substring`; `Customers, xyz → None`; `Straße, STRASSE → None`; `Straße, straße → ExactIgnoreCase`; `Invoices, i → PrefixIgnoreCase` under `tr-TR`; any candidate with an empty filter → PrefixIgnoreCase. Score: `Orders`/`Ord` > `OrderLines`/`Ord` (shorter wins within a kind); any Prefix > any CamelHump.
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Matching/MatcherTests.cs` and `TopKTests.cs` (write them yourself from the examples; ≥ 40 cases) green on net10.0 and net48. Allocation test: 10,000 `Score` calls + `TopK.Offer` → 0 bytes after construction (net10.0). TopK keeps the K best with deterministic ties (via the supplied comparer).
- **Out of scope:** CandidateProvider, ranker weights, CompletionItem creation (CORE-007).
- **Depends on:** CORE-001. **Parallel group:** PH1-C (folder `src/SsmsIntelis.Core/Matching/`, `tests/.../Matching/`).
- **PLAN rules:** §5.5 Matcher/Ranker, §1.1 matching, P-13, E3, E4, E7.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
