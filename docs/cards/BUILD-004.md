# BUILD-004  Engine solution scaffolding (Core, TestKit, Core.Tests, guards, CI)

- **Agent / Tier:** build-ci / T2
- **Labels:** scaffolding
- **Context (read only these):** PLAN.md §6; `docs/decisions.md` D-014, D-016, D-018d, D-019; `docs/design/core-contracts.md` §1–§2; `docs/design/test-kit.md` §1; existing `Directory.Build.props`, `SsmsIntelis.sln`, `.gitignore`.
- **Task:** Create the SDK-style engine projects and build plumbing so Phase 1 agents can work in parallel worktrees without touching project files.
  1. `src/SsmsIntelis.Core/SsmsIntelis.Core.csproj`: netstandard2.0, `Nullable=enable`, `TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`, PackageReference `System.Memory` (4.5.5). Empty folders with a `.gitkeep` per namespace from core-contracts §2. `InternalsVisibleTo` for Core.Tests, Benchmarks, Corpus. `EmbeddedResource Catalog/BuiltinCatalog.txt` with `LogicalName=SsmsIntelis.Core.Catalog.BuiltinCatalog.txt`; create a placeholder file containing exactly `@format\t1\n@servers\t\n`.
  2. `tests/SsmsIntelis.TestKit/` (netstandard2.0, refs Core + xunit.assert, embedded resource folder `Fixtures/`), `tests/SsmsIntelis.Core.Tests/` (xunit; `TargetFrameworks` = `net10.0` everywhere, plus `net48` when `$([MSBuild]::IsOSPlatform('Windows'))`; `Microsoft.NETFramework.ReferenceAssemblies` for net48), with the folders from test-kit §1 and one smoke test that references a Core type.
  3. Package versions in one place: `eng/Versions.props` (imported by the root `Directory.Build.props`), exact pinned versions, latest stable at time of work: xunit, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, xunit.assert, System.Memory 4.5.5, Microsoft.CodeAnalysis.BannedApiAnalyzers, Microsoft.NETFramework.ReferenceAssemblies. Don't enable Central Package Management (the classic VSIX csproj must keep building unchanged).
  4. **Ordinal guard (P-13, E3):** `eng/Engine.props` imported explicitly by Core (and later Metadata): BannedApiAnalyzers with `eng/BannedSymbols.txt` banning `string.ToUpper()`, `string.ToLower()`, `string.ToUpper(CultureInfo)`, `string.ToLower(CultureInfo)`, `char.ToUpper(char)`, `char.ToLower(char)`, `string.Compare(string,string)`, `string.Compare(string,string,bool)`, `StringComparer.CurrentCulture*`, `StringComparer.InvariantCulture*`, `System.Globalization.CultureInfo.CurrentCulture`; and CA1307, CA1309, CA1310, CA1304, CA1305, CA1311 as errors.
  5. **Host-dependency guard (D-014, E1):** `eng/Engine.targets`, a target after `ResolveAssemblyReferences` that fails the build with `SSMSI001: <file> is not allowed in an engine project` if any `@(ReferencePath)` file name matches `Microsoft.VisualStudio.*`, `Microsoft.SqlServer.*`, `SqlWorkbench.*`, `EnvDTE*` or `Microsoft.Data.SqlClient*` (the last is allowed only when the project sets `AllowSqlClient=true`, for Phase 2 Metadata).
  6. `SsmsIntelis.Engine.slnf` (solution filter over `SsmsIntelis.sln`) with Core, TestKit, Core.Tests. Add the three projects to `SsmsIntelis.sln` (solution folders `src`, `tests`). The VSIX project is unchanged.
  7. `.github/workflows/ci.yml` (git comes later; the file must still be correct): job `engine` on `ubuntu-latest` (setup-dotnet 10.x; `dotnet test SsmsIntelis.Engine.slnf -c Release -f net10.0`, run twice, the second time with env `INTELIS_TEST_INCREMENTAL=1`); job `vsix` on `windows-latest` (msbuild `SsmsIntelis.sln /restore /p:Configuration=Release`, then `build/Check-VsixContent.ps1`, plus `dotnet test SsmsIntelis.Engine.slnf -c Release -f net48`).
  8. `.gitignore`: add `artifacts/corpus/`, `artifacts/catalog/`, `BenchmarkDotNet.Artifacts/`, `TestResults/`.
- **Inputs / examples:** A deliberate `"a".ToUpper()` in a scratch Core file must fail the build with a banned-API error; a scratch PackageReference to `Microsoft.VisualStudio.Shell.Framework` must fail with SSMSI001. Remove both scratch changes afterwards and report the error lines.
- **Acceptance:**
  - `dotnet test SsmsIntelis.Engine.slnf -c Release` green on Windows (net10.0 + net48).
  - Linux check with Docker on the dev box: `docker run --rm -v C:\Claude\SSMS_Intelis:/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test SsmsIntelis.Engine.slnf -c Release -f net10.0` green.
  - `msbuild SsmsIntelis.sln /restore /p:Configuration=Release` still produces the VSIX, and `build/Check-VsixContent.ps1` exits 0 (no new binaries in the VSIX).
  - Both guard demos fail as described above.
- **Out of scope:** Any engine code beyond the smoke test, Benchmarks/Corpus/CatalogGen/Playground projects (their own cards), Metadata project (Phase 2).
- **Depends on:** none. **Parallel group:** PH1-A (folders: root build files, `eng/`, `.github/`, project files under `src/SsmsIntelis.Core/` and `tests/`).
- **PLAN rules:** §6, P-13, D-014 (no VS/SSMS refs), D-018d, §5.1 reference policy (VSIX content unchanged).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
