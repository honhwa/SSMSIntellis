# BUILD-003  Spike project skeletons (spikes/Spikes.sln)

- **Agent / Tier:** build-ci / T1
- **Labels:** scaffolding
- **Context (read only these):** this card; `docs/cards/BUILD-001.md` (template to copy); `src\SsmsIntelis.Vsix\` (as built by BUILD-001); `docs/decisions.md` D-004.
- **Task:** Create one empty VSIX project per spike by copying the BUILD-001 project with the substitutions below, plus one netstandard2.0 library for SqlClient usage, in a separate solution. Spike agents then add code only inside their own folder.
- **Inputs / examples:**
  1. For each row: copy `src\SsmsIntelis.Vsix\` files (`.csproj`, `source.extension.vsixmanifest`, `Properties\AssemblyInfo.cs`, `LoadMarker.cs`, `IntelisPackage.cs`) into `C:\Claude\SSMS_Intelis\spikes\<Project>\`. Then: rename the `.csproj` to `<Project>.csproj`; set `AssemblyName` and `RootNamespace` = `<Project>`; project GUID as given; rename `IntelisPackage.cs` → `SpikePackage.cs`, class `SpikePackage`, namespace `<Project>`, `PackageGuidString` = package GUID; the `LoadMarker.Write` component argument and ActivityLog source = `<Project>`; manifest Identity `Id` = identity, DisplayName = `SSMS Intelis <Project>`, Description = `Phase 0 spike, never shipped`. Everything else identical to BUILD-001 (manifest Installation block unchanged).

     | Project | Project GUID | Package GUID | Identity Id |
     |---|---|---|---|
     | Spike.Attach | `{11A2B3C4-D5E6-4F70-8192-A3B4C5D6E7F8}` | `a41c7e2d-5b93-4f68-9d0e-3c7f1b5a8e26` | `SsmsIntelis.Spike.Attach.2b8e4f61-7a3c-4d95-8e1f-c6b2a0d4e7f3` |
     | Spike.Suppression | `{22B3C4D5-E6F7-4081-92A3-B4C5D6E7F809}` | `b72e5d18-3c4a-4f9b-8e61-0d5c9a7f3b42` | `SsmsIntelis.Spike.Suppression.4d7a1c3e-9b2f-4e85-a6c0-7f3e2d1b9a54` |
     | Spike.Connection | `{33C4D5E6-F708-4192-A3B4-C5D6E7F8091A}` | `c93f6e27-4d5b-4a0c-9f72-1e6d0b8a4c53` | `SsmsIntelis.Spike.Connection.6e2f8b4a-1d7c-4a39-b5e2-9c4a0f6d3e71` |
     | Spike.Entra | `{44D5E6F7-0819-42A3-B4C5-D6E7F8091A2B}` | `d14a7f38-5e6c-4b1d-8a83-2f7e1c9b5d64` | `SsmsIntelis.Spike.Entra.8a4c2e6f-3b1d-4f57-9a83-2d6e1c7b5f09` |
     | Spike.Copilot | `{66F70819-2A3B-44C5-D6E7-F8091A2B3C4D}` | `e25b8a49-6f7d-4c2e-9b94-3a8f2d0c6e75` | `SsmsIntelis.Spike.Copilot.9c6e4a2b-5d3f-4b71-8c95-4e8a3b1d7f26` |
     | Spike.AsyncCompletion | `{7708192A-3B4C-45D6-E7F8-091A2B3C4D5E}` | `f36c9b5a-7a8e-4d3f-8ca5-4b9a3e1d7f86` | `SsmsIntelis.Spike.AsyncCompletion.1f8b6d4c-7e5a-4c93-a0b7-6a2c5d3f9e48` |
  2. In `Spike.Connection.csproj` and `Spike.Entra.csproj` only, add: `<Reference Include="SqlWorkbench.Interfaces"><HintPath>$(SsmsRefDir)SqlWorkbench.Interfaces.dll</HintPath><Private>False</Private><SpecificVersion>False</SpecificVersion></Reference>` and a target `<Target Name="CheckSsmsRef" BeforeTargets="ResolveAssemblyReferences" Condition="!Exists('$(SsmsRefDir)SqlWorkbench.Interfaces.dll')"><Error Text="SqlWorkbench.Interfaces.dll not found in $(SsmsRefDir). See docs/cards/PHASE0_INDEX.md owner action O-3." /></Target>`.
  3. Create `spikes\Spike.Entra.Sql\Spike.Entra.Sql.csproj`: SDK-style `Microsoft.NET.Sdk`, `TargetFramework=netstandard2.0`, `AssemblyName=Spike.Entra.Sql`, project GUID `{55E6F708-192A-43B4-C5D6-E7F8091A2B3C}`, `<PackageReference Include="Microsoft.Data.SqlClient" Version="6.1.3" ExcludeAssets="runtime" PrivateAssets="all" />`, one file `Placeholder.cs` containing only `namespace Spike.Entra.Sql { internal static class Placeholder { } }`. In `Spike.Entra.csproj` add `<ProjectReference Include="..\Spike.Entra.Sql\Spike.Entra.Sql.csproj"><Project>{55E6F708-192A-43B4-C5D6-E7F8091A2B3C}</Project><Name>Spike.Entra.Sql</Name><IncludeOutputGroupsInVSIX>BuiltProjectOutputGroup</IncludeOutputGroupsInVSIX></ProjectReference>`.
  4. Create `spikes\Spikes.sln` containing the 7 projects (SDK-style type GUID `{9A19103F-16F7-4668-BE54-9A1E7A4F7556}` for Spike.Entra.Sql, classic C# type GUID for the rest). Configurations `Debug|Any CPU`, `Release|Any CPU`. Do **not** modify `SsmsIntelis.sln` or anything under `src/`.
- **Acceptance:**
  - `msbuild C:\Claude\SSMS_Intelis\spikes\Spikes.sln /restore /p:Configuration=Release /m "/p:SsmsRefDir=C:\Program Files\Microsoft SQL Server Management Studio 22\Release\Common7\IDE\\"` exits 0 (D-009; this is enough until O-3 exists, and the `Directory.Build.props` default stays `C:\SsmsRef\22.3.3\`) and produces 6 `.vsix` files under `spikes\<Project>\bin\Release\`.
  - Without the reference DLL: the build fails with exactly the `CheckSsmsRef` error text (verify once with `/p:SsmsRefDir=C:\DoesNotExist\`).
  - `build\Check-VsixContent.ps1` exits 0 for all 6 VSIX files. `Spike.Entra.vsix` contains `Spike.Entra.Sql.dll` and no `Microsoft.Data.SqlClient*.dll`.
  - The 6 package GUIDs and identity Ids in the built manifests/pkgdefs match the table.
- **Out of scope:** Any spike logic, MEF parts, `src/` changes.
- **Owner action:** none blocking. O-3 (22.3.3 copy to `C:\SsmsRef\22.3.3\`) comes later (D-009).
- **Depends on:** BUILD-001 (accepted), BUILD-002 (accepted). **Parallel group:** P2 (folder `spikes/`).
- **PLAN rules:** §5.1 reference policy (SqlWorkbench.Interfaces only, `Private=false`; SqlClient only in the SQL library, never shipped in a VSIX).
- **Report:** ≤ 150 words: status, files changed, results, open questions

## Review (main session)
- Verdict: **accept** (round 2, 2026-09-13; built against local 22.9 IDE folder per D-009; reviewer verified 6 VSIX pass Check-VsixContent and contents)
- Findings (round 1): (1) Spike.Connection.csproj missing SqlWorkbench.Interfaces reference — fixed.
- Notes for spike owners: Spike.Entra has 10 MSB3277 version-conflict warnings (SqlClient netstandard deps vs VS SDK) → SPIKE-004 to evaluate; Spike.Entra.vsix carries Spike.Entra.Sql.pdb (harmless for spikes). All spike packages inherit BUILD-001's package registration and so the missing-CodeBase load failure found in COMPAT-002 local-22.9 (fix via SPIKE-007).
