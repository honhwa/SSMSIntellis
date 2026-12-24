# BUILD-005  Host project, VSIX packaging of the engine, PreCheck boundary tests

- **Agent / Tier:** build-ci / T2
- **Labels:** build, reference policy, D-026.4, GATE-003 C4
- **Context (read only these):** PLAN §5.1 (reference policy), §6; D-019.5, D-023, D-025 finding (a) + C4, D-026; `eng/Build-Local.ps1`, `eng/Versions.props`, `build/Check-VsixContent.ps1`, `src/SsmsIntelis.Vsix/SsmsIntelis.Vsix.csproj`, the BUILD-004 guard tests.
- **Task:**
  1. New `src/SsmsIntelis.Host/` (netstandard2.0, nullable on, same analyzers as Core) referencing Core + Metadata. Empty except `AssemblyInfo` + `InternalsVisibleTo` for the tests.
  2. New `tests/SsmsIntelis.Host.Tests/` (xUnit, net10.0 + net48; net48 pins System.Memory `$(SystemMemoryHostVersion)` like Core.Tests). One placeholder test.
  3. Extend the BUILD-004 host-dependency guard to `SsmsIntelis.Host` (no `Microsoft.VisualStudio.*`, `Microsoft.SqlServer.*`, `SqlWorkbench.*`, `EnvDTE*`) and the SqlClient-only-in-`Metadata/Loading/` guard to Host.
  4. `SsmsIntelis.Vsix.csproj`: ProjectReference Core, Metadata, Host; add them to the VSIX payload. Compile-time `SqlWorkbench.Interfaces` reference taken from a 22.3.x install path variable (`$(SsmsInterfacesPath)`, documented in `eng/Versions.props`), `Private=false`. Add `Microsoft.VisualStudio.Language` (async completion, from the SDK, `ExcludeAssets=runtime`). AnyCPU, `Prefer32Bit=false` unchanged.
  5. `Check-VsixContent.ps1`: payload must contain exactly `SsmsIntelis.Vsix.dll`, `SsmsIntelis.Core.dll`, `SsmsIntelis.Metadata.dll`, `SsmsIntelis.Host.dll` plus manifest/pkgdef/vsct output. Additionally forbid `System.Memory*`, `System.Buffers*`, `System.Runtime.CompilerServices.Unsafe*`, `System.Numerics.Vectors*` (D-019.5). Update its Pester tests.
  6. Add Host + Host.Tests to the solution and the engine `.slnf`; `eng/Build-Local.ps1` runs Host.Tests on both frameworks and the VSIX content check.
  7. GATE-003 C4: `tests/SsmsIntelis.Core.Tests/Matching/PreCheckBoundaryTests.cs` for `Matcher.PreCheck`: empty text, empty pattern, pattern longer than text, pattern ending exactly at text end, text lengths 1/2/3/7/8/9/15/16/17 (odd and vectorization boundaries), non-ASCII (`ß`, Turkish `İ`/`ı`), surrogate pair at the end. Expected values follow the existing matcher doc; no exception, no read past the end.
- **Acceptance:**
  - `eng/Build-Local.ps1` green (net10.0 + net48, incremental mode, VSIX build, content check).
  - A negative test: dropping `System.Memory.dll` into a copy of the payload makes `Check-VsixContent.ps1` exit non-zero.
  - Guard tests fail when a test fixture adds a `Microsoft.VisualStudio.*` reference to Host (existing BUILD-004 pattern).
  - PreCheck tests ≥ 20 cases, green on both frameworks.
- **Budgets:** none (build only).
- **Computer-use smoke:** none.
- **Out of scope:** any Host or Vsix logic (HOST-001/002, SSMS-001/002).
- **Depends on:** — (first card). **Owns:** `src/SsmsIntelis.Host/*.csproj`, `tests/SsmsIntelis.Host.Tests/*.csproj`, `src/SsmsIntelis.Vsix/*.csproj`, `build/`, `eng/`, sln/slnf, `PreCheckBoundaryTests.cs`.
- **PLAN rules:** §5.1 reference policy, D-019.5, D-014 guard, D-024.1, D-026.4.
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: accept | changes requested | escalate
- Findings:
