<#
.SYNOPSIS
  Local replacement for CI (D-023: the project stays local, no git/GitHub).
  Same steps as .github/workflows/ci.yml, plus the benchmark budget check.
.EXAMPLE
  powershell -File eng\Build-Local.ps1            # tests + VSIX (if present)
  powershell -File eng\Build-Local.ps1 -Perf      # also run the net48 benchmark --check (~2 min)
  powershell -File eng\Build-Local.ps1 -FullCorpus # unsampled system corpus (slow)
#>
param([switch]$Perf, [switch]$FullCorpus, [switch]$NoSql)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$failed = @()

function Invoke-Step([string]$name, [scriptblock]$body) {
    Write-Host "==> $name" -ForegroundColor Cyan
    & $body
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $name" -ForegroundColor Red; $script:failed += $name }
    else { Write-Host "ok: $name" -ForegroundColor Green }
}

# Live SQL tests/benchmarks (read-only, localhost, Windows auth) run when the META-002 test DBs exist.
$hasTestDbs = $false
if (-not $NoSql) { try { $hasTestDbs = (sqlcmd -E -S localhost -C -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'IntelisMeta_100k'" 2>$null | Select-Object -First 1) -eq '1' } catch { } }
if ($hasTestDbs) { $env:INTELIS_SQL_TESTS = '1'; Write-Host 'live SQL tests: on (IntelisMeta_* found on localhost)' -ForegroundColor DarkGray }
else {
    Write-Host 'live SQL tests: off (run tests\SsmsIntelis.Metadata.Tests\Sql\setup-testdbs.sql to enable)' -ForegroundColor DarkGray
    if ($Perf) { Write-Host 'FAILED: -Perf needs the IntelisMeta_* test DBs for the live metadata budgets' -ForegroundColor Red; $failed += 'Perf prerequisites' }
}

if ($FullCorpus) { $env:INTELIS_CORPUS_MAX_FILES = '0'; $env:INTELIS_CORPUS_MAX_OFFSETS = '0' }

Invoke-Step 'Engine tests (net10.0 + net48)' { dotnet test SsmsIntelis.Engine.slnf -c Release }
$env:INTELIS_TEST_INCREMENTAL = '1'
Invoke-Step 'Engine tests, incremental typing mode' { dotnet test SsmsIntelis.Engine.slnf -c Release }
Remove-Item Env:INTELIS_TEST_INCREMENTAL

if (Test-Path 'src\SsmsIntelis.Vsix') {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $msbuild = & $vswhere -latest -prerelease -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
    Invoke-Step 'Build full solution (MSBuild)' { & $msbuild SsmsIntelis.sln /restore /p:Configuration=Release /v:m }
    $vsix = Get-ChildItem src\SsmsIntelis.Vsix -Recurse -Filter *.vsix | Where-Object { $_.FullName -match '\\Release\\' } | Select-Object -First 1
    if ($vsix) { Invoke-Step 'Check VSIX content' { & "$root\build\Check-VsixContent.ps1" -VsixPath $vsix.FullName } }
    else { Write-Host 'FAILED: no Release .vsix found' -ForegroundColor Red; $failed += 'VSIX output' }
} else { Write-Host 'skip: no VSIX project yet (Phase 3)' -ForegroundColor DarkGray }

Invoke-Step 'VSIX content check tests' { powershell -NoProfile -File "$root\build\tests\Check-VsixContent.Tests.ps1" }

if ($Perf) {
    Invoke-Step 'Benchmark budgets (net48 --check)' { dotnet run -c Release --project tests\SsmsIntelis.Benchmarks -f net48 -- --check }
}

if ($failed.Count) { Write-Host "`nLOCAL BUILD FAILED: $($failed -join ', ')" -ForegroundColor Red; exit 1 }
Write-Host "`nLOCAL BUILD PASSED" -ForegroundColor Green; exit 0
