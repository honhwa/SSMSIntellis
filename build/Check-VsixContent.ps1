#Requires -Version 5.0
<#
.SYNOPSIS
    Validates a VSIX package for forbidden binaries and correct manifest configuration.
.DESCRIPTION
    Inspects a .vsix (ZIP) file for forbidden assemblies and validates the extension manifest
    against SSMS 22.3+ requirements.
.PARAMETER VsixPath
    Mandatory path to the .vsix file to check.
.EXAMPLE
    .\Check-VsixContent.ps1 -VsixPath 'SsmsIntelis.vsix'
#>

param(
    [Parameter(Mandatory = $true)]
    [string]$VsixPath
)

# Load required assembly for ZIP handling
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Normalize and validate the path
$VsixPath = [System.IO.Path]::GetFullPath($VsixPath)

# Exit codes: 0 = OK, 1 = forbidden/manifest error, 2 = file/zip error
$script:ExitCode = 0

try {
    # Validate that file exists
    if (-not (Test-Path -LiteralPath $VsixPath -PathType Leaf)) {
        Write-Output "ERROR: File not found: $VsixPath"
        exit 2
    }

    # Try to open as a ZIP file
    $zipFile = $null
    try {
        $zipFile = [System.IO.Compression.ZipFile]::OpenRead($VsixPath)
    }
    catch {
        Write-Output "ERROR: Not a valid ZIP file: $VsixPath"
        exit 2
    }

    $forbiddenPatterns = @(
        'Microsoft.SqlServer.*',
        'Microsoft.Data.SqlClient*',
        'Microsoft.VisualStudio.*',
        'MessagePack*',
        'SqlWorkbench.*',
        '*ScriptDom*',
        'System.Memory*',
        'System.Buffers*',
        'System.Runtime.CompilerServices.Unsafe*',
        'System.Numerics.Vectors*'
    )

    # BUILD-005: the payload must contain exactly these binaries (SsmsIntelis.dll is the VSIX project output, AssemblyName SsmsIntelis).
    $allowedBinaries = @('SsmsIntelis.dll', 'SsmsIntelis.Vsix.dll', 'SsmsIntelis.Core.dll', 'SsmsIntelis.Metadata.dll', 'SsmsIntelis.Host.dll')
    $requiredBinaries = @('SsmsIntelis.Core.dll', 'SsmsIntelis.Metadata.dll', 'SsmsIntelis.Host.dll')

    $entriesChecked = 0
    $foundBinaries = @()
    $hasError = $false

    # Check for forbidden binaries
    foreach ($entry in $zipFile.Entries) {
        $fileName = [System.IO.Path]::GetFileName($entry.FullName)

        # Only check .dll and .exe files (case-insensitive)
        if ($fileName -match '\.(dll|exe)$' -and $fileName -ne '') {
            $entriesChecked++

            # Check against forbidden patterns
            $isForbidden = $false
            foreach ($pattern in $forbiddenPatterns) {
                if ($fileName -like $pattern) {
                    Write-Output "FORBIDDEN: $($entry.FullName)"
                    $hasError = $true
                    $isForbidden = $true
                    break
                }
            }
            if (-not $isForbidden -and ($allowedBinaries -notcontains $fileName)) {
                Write-Output "UNEXPECTED: $($entry.FullName)"
                $hasError = $true
            }
            if ($requiredBinaries -contains $fileName) { $foundBinaries += $fileName }
        }
    }

    foreach ($req in $requiredBinaries) {
        if ($foundBinaries -notcontains $req) {
            Write-Output "MISSING: $req"
            $hasError = $true
        }
    }

    # Check for manifest
    $manifestEntry = $zipFile.Entries | Where-Object { $_.Name -eq 'extension.vsixmanifest' } | Select-Object -First 1

    if ($null -eq $manifestEntry) {
        Write-Output "MANIFEST: extension.vsixmanifest not found"
        $hasError = $true
    }
    else {
        # Read and parse the manifest
        try {
            $manifestStream = $manifestEntry.Open()
            $streamReader = New-Object System.IO.StreamReader($manifestStream)
            $manifestContent = $streamReader.ReadToEnd()
            $streamReader.Dispose()
            $manifestStream.Dispose()

            # Parse XML
            $manifestXml = [xml]$manifestContent

            # Define namespace for elements
            $ns = @{ vs = "http://schemas.microsoft.com/developer/vsx-schema/2011" }

            # Find all InstallationTarget elements
            $installTargets = $manifestXml.GetElementsByTagName("InstallationTarget")

            # Validate count
            if ($installTargets.Count -ne 2) {
                Write-Output "MANIFEST: Expected exactly 2 InstallationTarget elements, found $($installTargets.Count)"
                $hasError = $true
            }
            else {
                # Check each target
                $architectures = @()
                $allValid = $true

                foreach ($target in $installTargets) {
                    $id = $target.GetAttribute("Id")
                    $version = $target.GetAttribute("Version")

                    # Validate Id
                    if ($id -ne "Microsoft.VisualStudio.Ssms") {
                        Write-Output "MANIFEST: InstallationTarget Id must be 'Microsoft.VisualStudio.Ssms', got '$id'"
                        $hasError = $true
                        $allValid = $false
                        break
                    }

                    # Validate Version
                    if ($version -ne "[22.3,)") {
                        Write-Output "MANIFEST: InstallationTarget Version must be '[22.3,)', got '$version'"
                        $hasError = $true
                        $allValid = $false
                        break
                    }

                    # Get ProductArchitecture - search child nodes regardless of namespace
                    $archElement = $null
                    foreach ($child in $target.ChildNodes) {
                        if ($child.LocalName -eq "ProductArchitecture") {
                            $archElement = $child
                            break
                        }
                    }

                    if ($archElement -eq $null) {
                        Write-Output "MANIFEST: InstallationTarget missing ProductArchitecture child element"
                        $hasError = $true
                        $allValid = $false
                        break
                    }

                    $arch = $archElement.InnerText.Trim()
                    if ($arch -eq '') {
                        Write-Output "MANIFEST: ProductArchitecture element is empty"
                        $hasError = $true
                        $allValid = $false
                        break
                    }

                    $architectures += $arch
                }

                if ($allValid -and $architectures.Count -eq 2) {
                    # Check that architectures are exactly {amd64, arm64}
                    $sortedArchs = @($architectures | Sort-Object)
                    $expectedArchs = @('amd64', 'arm64')

                    if ($sortedArchs[0] -ne 'amd64' -or $sortedArchs[1] -ne 'arm64') {
                        Write-Output "MANIFEST: ProductArchitecture values must be exactly 'amd64' and 'arm64', got '$($architectures -join "', '")"
                        $hasError = $true
                    }
                }
                elseif (-not $allValid) {
                    # Error already reported above
                    $hasError = $true
                }
            }
        }
        catch {
            Write-Output "MANIFEST: Failed to parse extension.vsixmanifest: $_"
            $hasError = $true
        }
    }

    # Output result and set exit code
    if ($hasError) {
        exit 1
    }
    else {
        Write-Output "OK: $entriesChecked entries checked"
        exit 0
    }
}
catch {
    Write-Output "ERROR: Unexpected error: $_"
    exit 2
}
finally {
    if ($zipFile -ne $null) {
        $zipFile.Dispose()
    }
}
