# CORE-010  Statement coverage: trigger names, ALTER INDEX, BACKUP/RESTORE/DBCC (stretch)

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** analyzer, P-03, P-01
- **Context (read only these):** `docs/design/phase4.md` §3 (Analyzer part); `docs/design/context-analyzer.md` §§ on keyword sets and R0c; `docs/design/statement-locator.md` rule 2; files `src/SsmsIntelis.Core/Analysis/*`, `Statements/*`, `Lexing/{KeywordTable,Keyword}.cs`.
- **Task:** implement the §3 analyzer positions. Trigger positions set Allowed = Triggers (+ the listed keywords); `schema.|` there → Member with Allowed = Triggers. Add the new words to the keyword table as **non-reserved**. The ENABLE/DISABLE statement-start support from the M4 build stays as is. Stretch block (BACKUP/RESTORE/DBCC) is done last and may be cut; report which parts were done.
- **Inputs / examples:** `DISABLE TRIGGER |` → Triggers + ALL; `ENABLE TRIGGER t1, |` → Triggers; `ENABLE TRIGGER t1 ON |` → Tables, Views, DATABASE, ALL; `;ENABLE TRIGGER ALL ON Approved.|` → Approved tables/views (owner case, unchanged); `DROP TRIGGER dbo.|` → dbo triggers; `CREATE TRIGGER |` → None; `ALTER INDEX |` → ALL; `ALTER INDEX IX_a ON |` → Tables, Views; `ALTER INDEX ALL ON dbo.T |` → REBUILD REORGANIZE DISABLE SET RESUME PAUSE ABORT; `ALTER INDEX ALL ON dbo.T REBUILD WITH (ONLINE = ON, |` → the REBUILD option list; `... REORGANIZE WITH (|` → LOB_COMPACTION, COMPRESS_ALL_ROW_GROUPS; `SELECT Rebuild, Stats FROM dbo.T` inserts/keeps `Rebuild`/`Stats` without brackets. Stretch: `BACKUP DATABASE |` → databases; `RESTORE |` → its list; `DBCC |` → its list; `BACKUP DATABASE x TO DISK = N'a' WITH |` → BACKUP options.
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Phase4/Coverage/` ≥ 35 caret tests (≥ 25 for the non-stretch part); all existing tests green; corpus fuzz (`tests/SsmsIntelis.Corpus`) clean; `dotnet test` on Core.Tests and Corpus with `--artifacts-path artifacts/build/CORE-010`.
- **Out of scope:** candidate code (`CandidateProvider*`, CORE-009 owns it this round), index names (v1.x), loading triggers (META-005).
- **Depends on:** CORE-008. **Parallel group:** G1 (with CORE-009, META-005, HOST-003). **Owns:** files in Context, `tests/SsmsIntelis.Core.Tests/Phase4/Coverage/`.
- **PLAN rules:** §5.5 ContextAnalyzer, P-01, P-03, P-13, P-15.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
