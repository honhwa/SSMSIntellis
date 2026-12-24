# CORE-012  Expanders II: INSERT, EXEC, JOIN rules

- **Agent / Tier:** core-engine / T2 (sonnet)
- **Labels:** hot path, P-08, P-12, P-14
- **Context (read only these):** `docs/design/phase4.md` §4 common rules + E5–E7; `docs/design/matcher-ranker.md` §1 (Parameters), §4; files `src/SsmsIntelis.Core/Expanders/*`, `Completion/CandidateProvider*.cs` (not `.Snippets.cs`).
- **Task:** implement E5 (`InsertExpander`), E6 (`ExecExpander`), E7 (JoinRules flags + NamePattern rule) as specified, through `CatalogResolver` (cross-db owners). Placeholder defaults from the §4 type table.
- **Inputs / examples:** `INSERT INTO dbo.T|` with T(Id identity, Name nvarchar(50), Qty int, Ts rowversion, Calc computed) → `dbo.T (Name, Qty) VALUES (N'', 0)`, stops `Name`, `Qty`; with `InsertIncludeIdentity` → Id first, value `0`; 6 insertable columns → the multi-line form, indented by the caret line's whitespace; `INSERT INTO dbo.T|\nSELECT …` → `dbo.T (Name, Qty)`; `INSERT INTO dbo.T| (` → plain; `INSERT INTO #t|`/`@t` → from script symbols; `INSERT INTO OtherDb.dbo.T|` → owner columns. `EXEC dbo.p|` with `@a int, @b nvarchar(10) = default, @c int OUTPUT` → `dbo.p @a = 0, @b = DEFAULT, @c = @c OUTPUT`, stops at `0`, `DEFAULT`, `@c`; `EXEC @rc = dbo.p|` → same; `EXECUTE AS USER = …` → nothing (P-12); `EXEC dbo.p| @a = 1` → plain; `EXEC sys.sp_help|` → system parameters; no params → plain. JOIN: `FROM dbo.Orders o JOIN dbo.Customers c ON |` with `Orders.CustomersId` and no FK → `o.CustomersId = c.Id` Detail `name pattern`, Weight 920; flags None → no JoinConditions items; FK present → NamePattern not produced.
- **Acceptance:** `tests/SsmsIntelis.Core.Tests/Phase4/Expanders2/` ≥ 45 caret tests (INSERT ≥ 18, EXEC ≥ 15, JOIN ≥ 12); all existing tests green; INSERT expansion for a 1,000-column table ≤ 2 ms (net48, Benchmarks). `dotnet test` with `--artifacts-path artifacts/build/CORE-012`.
- **Out of scope:** module-definition default text (D-029.4: `DEFAULT`), ALTER scripting (✗), column picker (v1.x).
- **Depends on:** CORE-011. **Parallel group:** G3 (with HOST-004, DOCS-002). **Owns:** `Core/Expanders/` (E5–E7 files), CandidateProvider join-condition code, `tests/SsmsIntelis.Core.Tests/Phase4/Expanders2/`.
- **PLAN rules:** §1.2 (INSERT, EXEC, JOIN rows), §5.5 Expanders, P-08, P-12, P-13, P-14.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
