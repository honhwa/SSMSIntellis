#requires -Version 5.1
<#
.SYNOPSIS
    Installs or uninstalls a VSIX into one SSMS install, launches SSMS, waits for load marker,
    collects logs, and writes result.json.

.PARAMETER SsmsRoot
    Path to SSMS installation root (e.g. C:\Program Files\Microsoft SQL Server Management Studio 22\Release)

.PARAMETER VsixPath
    Path to the VSIX file (mandatory for Install mode)

.PARAMETER VsixId
    The VSIX extension ID (mandatory)

.PARAMETER ComponentName
    Component name for load marker (default: SsmsIntelis)

.PARAMETER Mode
    Install or Uninstall (default: Install)

.PARAMETER Expect
    Expected outcome: Load or Refuse (default: Load)

.PARAMETER OutDir
    Output directory for result.json and collected logs (mandatory)

.PARAMETER TimeoutSeconds
    Timeout for waiting on SSMS launch and load marker (default: 120)
#>

param(
    [Parameter(Mandatory=$true)]
    [string]$SsmsRoot,

    [string]$VsixPath,

    [Parameter(Mandatory=$true)]
    [string]$VsixId,

    [string]$ComponentName = 'SsmsIntelis',

    [ValidateSet('Install', 'Uninstall')]
    [string]$Mode = 'Install',

    [ValidateSet('Load', 'Refuse')]
    [string]$Expect = 'Load',

    [Parameter(Mandatory=$true)]
    [string]$OutDir,

    [int]$TimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Validate parameter combinations
if ($Mode -eq 'Uninstall' -and $Expect -eq 'Refuse') {
    Write-Host "ERROR: -Mode Uninstall cannot be combined with -Expect Refuse"
    exit 2
}

if ($Mode -eq 'Install' -and -not $VsixPath) {
    Write-Host "ERROR: -VsixPath is mandatory for -Mode Install"
    exit 2
}

# Create output directory if it doesn't exist (before tool check)
if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
}

# Initialize result object
$result = @{
    schemaVersion = 1
    timestampUtc = [DateTime]::UtcNow.ToString('o')
    machine = $env:COMPUTERNAME
    osArch = $env:PROCESSOR_ARCHITECTURE
    ssmsRoot = $SsmsRoot
    installationVersion = $null
    vsixPath = $VsixPath
    vsixId = $VsixId
    mode = $Mode
    expect = $Expect
    installerExitCode = $null
    extensionFolder = $null
    loadMarkerFound = $false
    loadMarkerLine = $null
    activityLogErrors = @()
    status = 'fail'
}

# Resolve IDE path
$ide = Join-Path $SsmsRoot 'Common7\IDE'
$ssmsExe = Join-Path $ide 'SSMS.exe'
$vsixInstallerExe = Join-Path $ide 'VSIXInstaller.exe'

# Check for required tools
if (-not (Test-Path $ssmsExe) -or -not (Test-Path $vsixInstallerExe)) {
    $result.status = 'tool-not-found'
    $result | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir 'result.json') -Encoding UTF8
    Write-Host "STATUS: tool-not-found"
    exit 3
}

# Get installation version from SSMS.isolation.ini
$isolationIni = Join-Path $ide 'SSMS.isolation.ini'
if (Test-Path $isolationIni) {
    $iniContent = Get-Content $isolationIni -Raw
    if ($iniContent -match 'InstallationVersion=([^\r\n]+)') {
        $result.installationVersion = $matches[1].Trim()
    }
} else {
    # Fallback: recursive search in SsmsRoot
    $foundIni = Get-ChildItem $SsmsRoot -Recurse -Filter 'SSMS.isolation.ini' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($foundIni) {
        $iniContent = Get-Content $foundIni.FullName -Raw
        if ($iniContent -match 'InstallationVersion=([^\r\n]+)') {
            $result.installationVersion = $matches[1].Trim()
        }
    }
}

# Generate log file names
$timestamp = Get-Date -Format 'yyyyMMddHHmmss'
$logBaseName = "SsmsIntelis_smoke_$timestamp.log"
$vsixInstallerLogPath = Join-Path $env:TEMP $logBaseName
$outputVsixLog = Join-Path $OutDir 'VSIXInstaller.log'

try {
    # Install or Uninstall
    if ($Mode -eq 'Install') {
        # Resolve VsixPath to absolute path
        $VsixPath = Resolve-Path $VsixPath -ErrorAction Stop | Select-Object -ExpandProperty Path

        # Run VSIXInstaller
        $proc = Start-Process -FilePath $vsixInstallerExe -ArgumentList "/quiet /logFile:$logBaseName `"$VsixPath`"" `
            -PassThru -Wait
        $result.installerExitCode = $proc.ExitCode
    } else {
        # Uninstall
        $proc = Start-Process -FilePath $vsixInstallerExe -ArgumentList "/quiet /u:$VsixId" `
            -PassThru -Wait
        $result.installerExitCode = $proc.ExitCode
    }

    # Copy VSIXInstaller log if it exists
    if (Test-Path $vsixInstallerLogPath) {
        Copy-Item $vsixInstallerLogPath -Destination $outputVsixLog -Force
    }

    # Check for extension folder
    $extensionsRoot = Join-Path $env:LOCALAPPDATA 'Microsoft\SSMS\22.0_*\Extensions'
    $extensionDirs = @()

    # Find all matching extension directories
    # Skip experimental hives (22.0_*Exp): normal SSMS never loads from them, and a stale debug deploy there is not ours to judge.
    foreach ($baseDir in Get-Item $extensionsRoot -ErrorAction SilentlyContinue | Where-Object { $_.Parent.Name -notlike '*Exp' }) {
        $manifestFiles = Get-ChildItem $baseDir -Recurse -Filter 'extension.vsixmanifest' -ErrorAction SilentlyContinue
        foreach ($manifestFile in $manifestFiles) {
            $manifestContent = Get-Content $manifestFile.FullName -Raw
            if ($manifestContent.Contains("Id=`"$VsixId`"")) {
                $extensionDirs += $manifestFile.Directory.FullName
            }
        }
    }

    if ($extensionDirs) {
        $result.extensionFolder = $extensionDirs[0]  # Use first match
    }

    # If Install mode, launch SSMS and wait for load marker
    if ($Mode -eq 'Install') {
        $launchUtc = [DateTime]::UtcNow

        # Prepare ActivityLog path
        $activityLogPath = Join-Path $OutDir 'ActivityLog.xml'

        # Launch SSMS
        $ssmsProc = Start-Process -FilePath $ssmsExe -ArgumentList "/log `"$activityLogPath`"" -PassThru

        # Poll for load marker
        $loadLogPath = Join-Path $env:LOCALAPPDATA 'SsmsIntelis\logs\load.log'
        $markerFound = $false
        $markerLine = $null
        $startTime = Get-Date
        $deadline = $startTime.AddSeconds($TimeoutSeconds)

        while ((Get-Date) -lt $deadline) {
            if (Test-Path $loadLogPath) {
                $lines = Get-Content $loadLogPath -ErrorAction SilentlyContinue
                if ($lines) {
                    if ($lines -is [string]) {
                        $lines = @($lines)
                    }

                    foreach ($line in $lines) {
                        $fields = $line -split "`t"
                        if ($fields.Length -ge 2) {
                            try {
                                $lineTime = [DateTime]::Parse($fields[0], $null, 'RoundtripKind')
                                if ([string]::Equals($fields[1], $ComponentName, [StringComparison]::Ordinal) -and $lineTime -ge $launchUtc) {
                                    $markerFound = $true
                                    $markerLine = [string]$line.ToString()  # drop Get-Content PS* note properties before ConvertTo-Json
                                    break
                                }
                            } catch {
                                # Ignore parse errors, try next line
                            }
                        }
                    }

                    if ($markerFound) { break }
                }
            }

            Start-Sleep -Milliseconds 2000
        }

        $result.loadMarkerFound = $markerFound
        if ($markerLine) {
            $result.loadMarkerLine = $markerLine
        }

        # Close SSMS gracefully, then forcefully if needed
        try {
            $ssmsProc.CloseMainWindow() | Out-Null
            $ssmsProc.WaitForExit(30000) | Out-Null
        } catch {
            # Ignore errors
        }

        if ($ssmsProc -and -not $ssmsProc.HasExited) {
            Stop-Process -Id $ssmsProc.Id -Force -ErrorAction SilentlyContinue
        }

        # Copy ActivityLog from APPDATA if OutDir doesn't have it yet
        if (-not (Test-Path $activityLogPath)) {
            $appDataActivityLog = Get-Item (Join-Path $env:APPDATA 'Microsoft\SSMS\22.0_*\ActivityLog.xml') `
                -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($appDataActivityLog) {
                Copy-Item $appDataActivityLog.FullName -Destination $activityLogPath -Force
            }
        }

        # Extract activity log errors
        if (Test-Path $activityLogPath) {
            try {
                [xml]$activityLog = Get-Content $activityLogPath
                $errorCount = 0
                foreach ($entry in $activityLog.SelectNodes('/activity/entry')) {
                    if ($errorCount -ge 20) { break }

                    # Use SelectSingleNode to safely read child elements
                    $typeNode = $entry.SelectSingleNode('type')
                    $type = if ($typeNode) { $typeNode.InnerText } else { "" }

                    $sourceNode = $entry.SelectSingleNode('source')
                    $source = if ($sourceNode) { $sourceNode.InnerText } else { "" }

                    $descriptionNode = $entry.SelectSingleNode('description')
                    $description = if ($descriptionNode) { $descriptionNode.InnerText } else { "" }

                    $guidNode = $entry.SelectSingleNode('guid')
                    $guid = if ($guidNode) { $guidNode.InnerText } else { "" }

                    # Check type = Error (ordinal ignore case)
                    if ([string]::Equals($type, "Error", [StringComparison]::OrdinalIgnoreCase)) {
                        # Check if source, description, or guid contains ComponentName or SsmsIntelis (ordinal ignore case, using -like)
                        if ($source -like "*$ComponentName*" -or $source -like "*SsmsIntelis*" `
                            -or $description -like "*$ComponentName*" -or $description -like "*SsmsIntelis*" `
                            -or $guid -like "*$ComponentName*" -or $guid -like "*SsmsIntelis*") {
                            $errorText = "$source`: $description"
                            if ($errorText.Length -gt 300) {
                                $errorText = $errorText.Substring(0, 297) + '...'
                            }
                            $result.activityLogErrors += $errorText
                            $errorCount++
                        }
                    }
                }
            } catch {
                # Ignore XML parsing errors
            }
        }
    }

    # Determine status
    if ($Mode -eq 'Install') {
        if ($Expect -eq 'Load') {
            if ($result.installerExitCode -eq 0 -and $result.extensionFolder -and $result.loadMarkerFound) {
                $result.status = 'pass'
            }
        } else {
            # Expect Refuse
            if ($result.installerExitCode -ne 0 -and -not $result.extensionFolder -and -not $result.loadMarkerFound) {
                $result.status = 'refused'
            }
        }
    } else {
        # Uninstall mode
        if ($result.installerExitCode -eq 0 -and -not $result.extensionFolder) {
            $result.status = 'pass'
        }
    }

} catch {
    $result.status = 'fail'
    Write-Host "ERROR: $($_.Exception.Message)"
}

# Write result JSON
$result | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir 'result.json') -Encoding UTF8

# Print status and exit
$exitCode = 0
if ($result.status -eq 'pass' -or $result.status -eq 'refused') {
    Write-Host "STATUS: $($result.status)"
    $exitCode = 0
} else {
    Write-Host "STATUS: $($result.status)"
    $exitCode = 1
}

exit $exitCode
