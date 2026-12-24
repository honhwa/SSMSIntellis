# CORE-013  Snippet engine: parser, catalog layers, placeholders, candidates

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** hot path, P-01, P-19, P-27
- **Context (read only these):** `docs/design/phase4.md` §1 (SnippetCatalog, InsertPlan), §4 indentation rule, §5; `docs/design/matcher-ranker.md` §6; files `src/SsmsIntelis.Core/Snippets/*`, `Completion/CandidateProvider.Snippets.cs`, `src/SsmsIntelis.Core/SsmsIntelis.Core.csproj` (EmbeddedResource item only).
- **Task:** implement `SnippetCatalog.Parse` (hand-written JSON reader for the §5 format: array of objects, string values with standard escapes incl. `\uXXXX`, unknown fields skipped, malformed file → empty catalog + one sink message), `Merge` (higher layer wins by name), `Default` (embedded `DefaultSnippets.json`, Lazy, ExecutionAndPublication), and `SnippetExpander.Build(Snippet, string lineIndent, Func<string,string>? variables) → InsertPlan` per §5. Fill the candidate hook: Snippets only when Allowed has Keywords and Filter is non-empty; exact name match +1500 bonus; Plan built for top-K items only. Matching uses the existing Matcher on the name.
- **Inputs / examples:** `ssf` at statement start + materialize → Text `SELECT * FROM `, no stops, caret 14; `se|` → keyword SELECT above snippets; `ssf|` → `ssf` first; `wl` → stop `condition` text `1 = 1`, caret inside BEGIN block; `ct` indented by `\t` on the caret line → every following line starts with `\t`; `$$` → `$`; `$name:a$ … $name$` → one stop, both texts `a`; `$9x$` and lone `$` literal; `<p, int, 1>` literal (P-27); `$DATE$` with a variables func → its value, null func → ""; `N'ss|'` and `-- ss|` → no snippets (P-01); JSON with a BOM, `\r\n`, trailing comma → sink message, rest parsed where possible; names `İ`-style and `ß` compared ordinal-ignore-case (P-13).
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Phase4/Snippets/` ≥ 45 tests (parser ≥ 20, expander ≥ 15, ranking ≥ 10) green; `Default` holds the 21 CAT-004 snippets; parsing a 1,000-snippet file ≤ 20 ms (net48); `GetCompletions` with 1,000 snippets loaded p95 within +0.5 ms of none (P-19). All existing tests green. `dotnet test` with `--artifacts-path artifacts/build/CORE-013`.
- **Out of scope:** file I/O and watching (HOST-004), placeholder navigation (HOST-004), surround-with (v1.x), mirrored placeholders (v1.x).
- **Depends on:** CORE-008, CAT-004. **Parallel group:** G2 (with SSMS-003, CORE-011; no shared files). **Owns:** files in Context, `tests/SsmsIntelis.Core.Tests/Phase4/Snippets/`.
- **PLAN rules:** §1.4, §5.5 Snippets (owner rule `ssf`), P-01, P-13, P-19, P-27, §0.1 (no serializer dependency).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
