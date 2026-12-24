# TEST-006  Phase 4 adversarial caret tests and corpus checks

- **Agent / Tier:** test-writer / T2 (sonnet)
- **Labels:** tests
- **Context (read only these):** PLAN §2 P-07, P-08, P-10, P-12, P-13, P-14, P-27; `docs/design/phase4.md` §2–§5; `docs/design/matcher-ranker.md` §5; `docs/design/test-kit.md`.
- **Task:** write tests only, in `tests/SsmsIntelis.Core.Tests/Phase4/Adversarial/` and one corpus check. Failing tests are findings: mark them `[Fact(Skip = "TEST-006 F<n>: …")]` and list them in the report (never edit `src/`).
- **Inputs / examples (minimum set):** P-10: GroupByAll with JSON_OBJECTAGG, JSON_ARRAYAGG, STRING_AGG, APPROX_COUNT_DISTINCT, GROUPING, a UDF aggregate, `SUM(x) OVER ()`, nested `(SELECT MAX…)`; P-12: EXEC variants from PLAN P-12 with expansion on; P-13: alias and snippet names with `İ`, `ı`, `ß`, under tr-TR current culture; P-14: `db..obj`, `[a]]b].[c.d].[e]`, database named like a schema and like an alias, 4-part names, `USE`-switched current DB; P-07: `*` over PIVOT and over a derived table with CASE; P-08: no `*` item in `COUNT(*)`, no columns in `VALUES (`; P-27: snippet body with `<a, int, 1>` and `$$`. Corpus: for every truncation point of every corpus script, every returned item with a Plan has valid spans and caret (no exception, < 10 ms).
- **Acceptance:** ≥ 60 tests; skips only with F-ids; `dotnet test tests/SsmsIntelis.Core.Tests tests/SsmsIntelis.Corpus --artifacts-path artifacts/build/TEST-006` green apart from documented skips.
- **Out of scope:** production code.
- **Depends on:** CORE-012, CORE-013. **Parallel group:** G4 (with SSMS-004, PERF-004). **Owns:** `tests/SsmsIntelis.Core.Tests/Phase4/Adversarial/`, the new corpus test file.
- **PLAN rules:** P-07, P-08, P-10, P-12, P-13, P-14, P-27.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
