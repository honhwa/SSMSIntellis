#requires -Version 5.1
<#
.SYNOPSIS
    Dumps every candidate source for the SSMS InstallationVersion (PLAN 5.1 runtime guard, D-007)
    to <OutDir>\version-sources.txt. Read-only: no install, no SSMS launch, no settings touched.

.PARAMETER SsmsRoot
    SSMS installation root (the folder that contains Common7\IDE).

.PARAMETER OutDir
    Output folder, e.g. artifacts\spikes\SPIKE-007\vm-a-22.3.3

.PARAMETER ActivityLog
    Optional ActivityLog.xml from an SSMS run on the same install (shows the shell version that
    IVsShell/DTE-style APIs report).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\dev\Dump-VersionSources.ps1 `
        -SsmsRoot "C:\Program Files\Microsoft SQL Server Management Studio 22\Release" `
        -OutDir artifacts\spikes\SPIKE-007\vm-a-22.3.3
#>
param(
    [Parameter(Mandatory = $true)][string]$SsmsRoot,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$ActivityLog
)

$ErrorActionPreference = 'Continue'
Set-StrictMode -Version Latest

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$ide = Join-Path $SsmsRoot 'Common7\IDE'
$exe = Join-Path $ide 'SSMS.exe'
$lines = New-Object System.Collections.Generic.List[string]
function Add([string]$s) { $lines.Add($s) }

function Measure-Ms([scriptblock]$Block, [int]$Iterations = 20) {
    $sw = [Diagnostics.Stopwatch]::StartNew(); & $Block | Out-Null; $sw.Stop()
    $first = $sw.Elapsed.TotalMilliseconds
    $times = @()
    for ($i = 0; $i -lt $Iterations; $i++) {
        $sw.Restart(); & $Block | Out-Null; $sw.Stop(); $times += $sw.Elapsed.TotalMilliseconds
    }
    $sorted = @($times | Sort-Object)
    $p50 = $sorted[[int][Math]::Floor(($sorted.Count - 1) * 0.5)]
    $p95 = $sorted[[int][Math]::Floor(($sorted.Count - 1) * 0.95)]
    return ('first={0:N3} ms; warm p50={1:N3} ms; warm p95={2:N3} ms (PowerShell, upper bound for in-process C#)' -f $first, $p50, $p95)
}

Add "# SPIKE-007 version-source dump"
Add "timestampUtc=$([DateTime]::UtcNow.ToString('o'))"
Add "machine=$env:COMPUTERNAME osArch=$env:PROCESSOR_ARCHITECTURE"
Add "ssmsRoot=$SsmsRoot"
Add "ssmsExeExists=$(Test-Path -LiteralPath $exe)"
Add ""

# A. SSMS.isolation.ini next to SSMS.exe
Add "## A. SSMS.isolation.ini (Common7\IDE, next to SSMS.exe)"
$iniPath = Join-Path $ide 'SSMS.isolation.ini'
if (Test-Path -LiteralPath $iniPath) {
    $ini = [IO.File]::ReadAllLines($iniPath)
    foreach ($key in 'InstallationID', 'InstallationName', 'InstallationVersion', 'SemanticVersion', 'DisplayVersion', 'ChannelId', 'ProductArch', 'SetupFinished') {
        $hit = @($ini | Where-Object { $_.StartsWith("$key=", [StringComparison]::Ordinal) })
        Add ("{0}={1}" -f $key, $(if ($hit.Count -gt 0) { $hit[0].Substring($key.Length + 1) } else { '<missing>' }))
    }
    Add ("sizeBytes={0}" -f (Get-Item -LiteralPath $iniPath).Length)
    Add ("cost: " + (Measure-Ms {
        foreach ($l in [IO.File]::ReadAllLines($iniPath)) {
            if ($l.StartsWith('InstallationVersion=', [StringComparison]::Ordinal)) { [Version]::Parse($l.Substring(20).Trim()); break }
        }
    }))
} else {
    Add "<SSMS.isolation.ini not found at $iniPath>"
}
Add ""

# A2. devenv.isolation.ini (present on 22.9; check whether 22.3 has it and whether it agrees)
Add "## A2. devenv.isolation.ini (Common7\IDE)"
$devIni = Join-Path $ide 'devenv.isolation.ini'
if (Test-Path -LiteralPath $devIni) {
    $d = [IO.File]::ReadAllLines($devIni)
    foreach ($key in 'InstallationVersion', 'SetupFinished') {
        $hit = @($d | Where-Object { $_.StartsWith("$key=", [StringComparison]::Ordinal) })
        Add ("{0}={1}" -f $key, $(if ($hit.Count -gt 0) { $hit[0].Substring($key.Length + 1) } else { '<missing>' }))
    }
} else { Add "<not present>" }
Add ""

# B. FileVersionInfo of SSMS.exe (what LoadMarker already reads in-process from Process.MainModule)
Add "## B. SSMS.exe FileVersionInfo"
if (Test-Path -LiteralPath $exe) {
    $fv = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    Add "FileVersion=$($fv.FileVersion)"
    Add "ProductVersion=$($fv.ProductVersion)"
    Add "FileParts=$($fv.FileMajorPart).$($fv.FileMinorPart).$($fv.FileBuildPart).$($fv.FilePrivatePart)"
    Add "ProductParts=$($fv.ProductMajorPart).$($fv.ProductMinorPart).$($fv.ProductBuildPart).$($fv.ProductPrivatePart)"
    Add ("cost: " + (Measure-Ms { $v = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe); New-Object Version $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart, $v.FilePrivatePart }))
}
Add ""

# C. VS Setup Configuration API (same data as ISetupInstance.GetInstallationVersion), via vswhere
Add "## C. Setup Configuration API (via vswhere -path)"
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path -LiteralPath $vswhere) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $json = (& $vswhere -path $SsmsRoot -format json) | Out-String
    $sw.Stop()
    try {
        $inst = @($json | ConvertFrom-Json)
        if ($inst.Count -gt 0) {
            Add "instanceId=$($inst[0].instanceId)"
            Add "installationVersion=$($inst[0].installationVersion)"
            Add "productDisplayVersion=$($inst[0].catalog.productDisplayVersion)"
            Add "productSemanticVersion=$($inst[0].catalog.productSemanticVersion)"
        } else { Add "<vswhere returned no instance for this path>" }
    } catch { Add "<vswhere output not parseable: $($_.Exception.Message)>" }
    Add ("cost: vswhere process {0:N0} ms (in-process COM cost not measured here)" -f $sw.Elapsed.TotalMilliseconds)
} else { Add "<vswhere.exe not found>" }
Add ""

# D. Uninstall registry
Add "## D. Uninstall registry (HKLM ...\Uninstall\<InstallationID>)"
$found = $false
foreach ($hk in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall') {
    Get-ChildItem $hk -ErrorAction SilentlyContinue | ForEach-Object { Get-ItemProperty $_.PSPath } |
        Where-Object { $_.PSObject.Properties['InstallLocation'] -and $_.InstallLocation -and ([string]::Equals($_.InstallLocation.TrimEnd('\'), $SsmsRoot.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) } |
        ForEach-Object { $found = $true; Add "key=$($_.PSChildName) DisplayName=$($_.DisplayName) DisplayVersion=$($_.DisplayVersion)" }
}
if (-not $found) { Add "<no uninstall entry with InstallLocation=$SsmsRoot>" }
Add ""

# E. SqlWorkbench.Interfaces (compile reference) - shows why assembly identity is not a version source
Add "## E. SqlWorkbench.Interfaces.dll"
$swi = Join-Path $ide 'SqlWorkbench.Interfaces.dll'
if (Test-Path -LiteralPath $swi) {
    Add "AssemblyVersion=$([Reflection.AssemblyName]::GetAssemblyName($swi).Version)"
    Add "FileVersion=$([Diagnostics.FileVersionInfo]::GetVersionInfo($swi).FileVersion)"
} else { Add "<not found>" }
Add ""

# F. Shell version as seen in ActivityLog (what IVsShell / DTE-style APIs report)
Add "## F. ActivityLog shell version line"
if ($ActivityLog -and (Test-Path -LiteralPath $ActivityLog)) {
    try {
        $x = [xml](Get-Content -LiteralPath $ActivityLog -Raw)
        $e = @($x.activity.entry | Where-Object { $_.description -like '*version:*' } | Select-Object -First 2)
        foreach ($i in $e) { Add "[$($i.source)] $($i.description)" }
    } catch { Add "<ActivityLog not parseable>" }
} else { Add "<no -ActivityLog given>" }
Add ""

# G. In-process evidence: last load-marker line (field 5 = FileVersion read inside SSMS from Process.MainModule)
Add "## G. load.log (in-process FileVersion from LoadMarker)"
$loadLog = Join-Path $env:LOCALAPPDATA 'SsmsIntelis\logs\load.log'
if (Test-Path -LiteralPath $loadLog) {
    $last = @([IO.File]::ReadAllLines($loadLog) | Select-Object -Last 3)
    foreach ($l in $last) { Add $l }
} else { Add "<no load.log>" }

[IO.File]::WriteAllLines((Join-Path $OutDir 'version-sources.txt'), $lines, (New-Object Text.UTF8Encoding($false)))
Write-Output "Wrote $(Join-Path $OutDir 'version-sources.txt')"
