#requires -Version 5.1
<#
.SYNOPSIS
    Deploys (or removes) the built SsmsIntelis VSIX into an SSMS 22 hive for the dev loop.
    Default target is the experimental hive used by "SSMS.exe /rootsuffix Exp".

.DESCRIPTION
    Why a script: the VSSDK F5 deploy (DeployExtension=true) resolves the SSMS instance as a VS instance
    and writes to %LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<id>Exp, which SSMS never reads.
    SSMS uses %LOCALAPPDATA%\Microsoft\SSMS\22.0_<id><suffix>.

    Steps: refuse if any SSMS.exe runs -> VSIXInstaller /u (same suffix) -> VSIXInstaller install ->
    copy the PDB next to the installed DLL -> touch <hive>\Extensions\extensions.configurationchanged.
    The touch is required: on 22.9, VSIXInstaller /rootSuffix:Exp touches the marker of the default
    hive, not of the Exp hive, so the Exp instance keeps its stale extension cache and never loads the package.

.PARAMETER SsmsRoot
    SSMS installation root (folder containing Common7\IDE).

.PARAMETER Configuration
    Build configuration whose VSIX is deployed (Debug or Release). Default Debug.

.PARAMETER RootSuffix
    Hive suffix. Default 'Exp'. Pass '' for the normal hive.

.PARAMETER Uninstall
    Only remove the extension from the hive.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\dev\Deploy-Dev.ps1
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\dev\Deploy-Dev.ps1 -Uninstall
#>
param(
    [string]$SsmsRoot = 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release',
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$RootSuffix = 'Exp',
    [string]$VsixPath,
    [string]$VsixId = 'SsmsIntelis.7c1d5e9a-3f2b-4a86-b0d4-5e2c8f6a91d3',
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Fail([string]$msg, [int]$code) { Write-Output "ERROR: $msg"; exit $code }

$running = @(Get-Process -Name SSMS -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Fail "SSMS.exe is running (PIDs $(($running | ForEach-Object Id) -join ',')). Close it first; this script never stops SSMS." 10
}

$ide = Join-Path $SsmsRoot 'Common7\IDE'
$installer = Join-Path $ide 'VSIXInstaller.exe'
$iniPath = Join-Path $ide 'SSMS.isolation.ini'
if (-not (Test-Path -LiteralPath $installer) -or -not (Test-Path -LiteralPath $iniPath)) {
    Fail "VSIXInstaller.exe or SSMS.isolation.ini not found under $ide" 3
}

$idLine = @([IO.File]::ReadAllLines($iniPath) | Where-Object { $_.StartsWith('InstallationID=', [StringComparison]::Ordinal) })
if ($idLine.Count -eq 0) { Fail "InstallationID missing in $iniPath" 3 }
$instanceId = $idLine[0].Substring('InstallationID='.Length).Trim()
$hive = Join-Path $env:LOCALAPPDATA ("Microsoft\SSMS\22.0_{0}{1}" -f $instanceId, $RootSuffix)
$extRoot = Join-Path $hive 'Extensions'

if (-not (Test-Path -LiteralPath $extRoot)) {
    $suffixArg = if ($RootSuffix) { " /rootsuffix $RootSuffix" } else { '' }
    Fail "Hive not initialized: $extRoot. Start `"$ide\SSMS.exe`"$suffixArg once, close it, then re-run." 4
}

$suffixSwitch = if ($RootSuffix) { "/rootSuffix:$RootSuffix " } else { '' }
$stamp = Get-Date -Format 'yyyyMMddHHmmss'

function Invoke-Installer([string]$arguments, [string]$logName) {
    $p = Start-Process -FilePath $installer -ArgumentList "/quiet $suffixSwitch/logFile:$logName $arguments" -PassThru -Wait
    Write-Host ("VSIXInstaller {0} -> exit {1} (log: {2})" -f $arguments, $p.ExitCode, (Join-Path $env:TEMP $logName))
    return $p.ExitCode
}

function Find-Installed {
    @(Get-ChildItem -LiteralPath $extRoot -Directory -ErrorAction SilentlyContinue | Where-Object {
        $m = Join-Path $_.FullName 'extension.vsixmanifest'
        (Test-Path -LiteralPath $m) -and ([IO.File]::ReadAllText($m).Contains("Id=`"$VsixId`""))
    })
}

function Touch-ConfigurationChanged {
    $marker = Join-Path $extRoot 'extensions.configurationchanged'
    if (-not (Test-Path -LiteralPath $marker)) { [IO.File]::WriteAllBytes($marker, [byte[]]@()) }
    (Get-Item -LiteralPath $marker).LastWriteTime = Get-Date
    Write-Output "Touched $marker"
}

# 1. Remove any previous copy (VSIXInstaller refuses to re-install the same version)
if (@(Find-Installed).Count -gt 0) {
    $null = Invoke-Installer "/u:$VsixId" "SsmsIntelis_devdeploy_u_$stamp.log"
    $left = @(Find-Installed)
    if ($left.Count -gt 0) {
        Write-Output "WARN: extension folder still present after /u: $($left.FullName -join ', ')"
    }
}

if ($Uninstall) {
    Touch-ConfigurationChanged
    Write-Output "Uninstalled from $hive"
    exit 0
}

# 2. Install
if (-not $VsixPath) {
    $repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)   # tools\dev -> repo root
    $VsixPath = Join-Path $repo "src\SsmsIntelis.Vsix\bin\$Configuration\SsmsIntelis.vsix"
}
if (-not (Test-Path -LiteralPath $VsixPath)) { Fail "VSIX not found: $VsixPath (build $Configuration first)" 2 }
$VsixPath = (Resolve-Path -LiteralPath $VsixPath).Path

$code = Invoke-Installer "`"$VsixPath`"" "SsmsIntelis_devdeploy_i_$stamp.log"
if ($code -ne 0) { Fail "VSIXInstaller install failed with exit $code" 5 }

$installed = @(Find-Installed)
if ($installed.Count -ne 1) { Fail "Expected exactly one installed folder for $VsixId under $extRoot, found $($installed.Count)" 6 }
$target = $installed[0].FullName

# 3. PDB next to the DLL (the VSIX container excludes symbols)
$pdb = [IO.Path]::ChangeExtension($VsixPath, '.pdb')
if (Test-Path -LiteralPath $pdb) {
    Copy-Item -LiteralPath $pdb -Destination $target -Force
    Write-Output "Copied $(Split-Path -Leaf $pdb) -> $target"
}

# 4. Force the hive to rescan extensions on next start
Touch-ConfigurationChanged

Write-Output "Deployed to $target"
$suffixText = if ($RootSuffix) { " /rootsuffix $RootSuffix" } else { '' }
Write-Output "Start: `"$ide\SSMS.exe`"$suffixText"
exit 0
