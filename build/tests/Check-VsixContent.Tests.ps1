#Requires -Version 5.0
<#
.SYNOPSIS
    Test suite for Check-VsixContent.ps1
.DESCRIPTION
    Builds test fixtures and validates the checker script against various scenarios.
#>

Add-Type -AssemblyName System.IO.Compression.FileSystem

# Setup
$tempBase = Join-Path $env:TEMP "SsmsIntelisVsixCheck"
$checkerPath = Join-Path (Split-Path -Parent $PSScriptRoot) "Check-VsixContent.ps1"

# Clean up before test
if (Test-Path -LiteralPath $tempBase) {
    Remove-Item -LiteralPath $tempBase -Recurse -Force
}
$null = New-Item -ItemType Directory -Path $tempBase -Force

# Helper to create a VSIX (ZIP) with specified entries
function New-TestVsix {
    param(
        [string]$Name,
        [hashtable]$Entries = @{},  # filename => content
        [string]$ManifestContent = $null
    )

    $vsixPath = Join-Path $tempBase "$Name.vsix"

    # Create the ZIP file
    # ZipArchiveMode.Create = 1
    $zip = [System.IO.Compression.ZipFile]::Open($vsixPath, 1)

    try {
        # Add manifest if provided
        if ($ManifestContent -ne $null) {
            $manifestEntry = $zip.CreateEntry("extension.vsixmanifest")
            $writer = New-Object System.IO.StreamWriter($manifestEntry.Open())
            $writer.Write($ManifestContent)
            $writer.Dispose()
        }

        # Add other entries
        foreach ($filename in $Entries.Keys) {
            $content = $Entries[$filename]
            $entry = $zip.CreateEntry($filename)
            $writer = New-Object System.IO.StreamWriter($entry.Open())
            $writer.Write($content)
            $writer.Dispose()
        }
    }
    finally {
        $zip.Dispose()
    }

    return $vsixPath
}

# The "good" manifest
$goodManifest = @'
<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Id="SsmsIntelis.550e8400-e29b-41d4-a716-446655440000" Version="1.0.0.0" Language="en-US" Publisher="Test" />
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.3,)">
      <ProductArchitecture>amd64</ProductArchitecture>
    </InstallationTarget>
    <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.3,)">
      <ProductArchitecture>arm64</ProductArchitecture>
    </InstallationTarget>
  </Installation>
  <Prerequisites>
    <Prerequisite Id="Microsoft.VisualStudio.Component.CoreEditor" Version="[18.0,)" DisplayName="Visual Studio core editor" />
  </Prerequisites>
</PackageManifest>
'@

# Payload that satisfies the BUILD-005 allow-list
$goodPayload = @{ "SsmsIntelis.dll" = "dummy"; "SsmsIntelis.Core.dll" = "dummy"; "SsmsIntelis.Metadata.dll" = "dummy"; "SsmsIntelis.Host.dll" = "dummy"; "SsmsIntelis.pkgdef" = "dummy" }
function Add-Payload([hashtable]$extra) { $h = $goodPayload.Clone(); foreach ($k in $extra.Keys) { $h[$k] = $extra[$k] }; return $h }

# Test cases
$testCases = @(
    @{
        Name = "good"
        Manifest = $goodManifest
        Entries = $goodPayload
        ExpectedExit = 0
    },
    @{
        Name = "sqlclient"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "Microsoft.Data.SqlClient.dll" = "dummy" })
        ExpectedExit = 1
    },
    @{
        Name = "smo-subfolder"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "lib/Microsoft.SqlServer.Smo.dll" = "dummy" })
        ExpectedExit = 1
    },
    @{
        Name = "vs-sdk"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "Microsoft.VisualStudio.Shell.15.0.dll" = "dummy" })
        ExpectedExit = 1
    },
    @{
        Name = "messagepack"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "MessagePack.dll" = "dummy" })
        ExpectedExit = 1
    },
    @{
        Name = "workbench"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "SqlWorkbench.Interfaces.dll" = "dummy" })
        ExpectedExit = 1
    },
    @{
        Name = "wrong-range"
        Manifest = @'
<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Id="SsmsIntelis.550e8400-e29b-41d4-a716-446655440000" Version="1.0.0.0" Language="en-US" Publisher="Test" />
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.0,)">
      <ProductArchitecture>amd64</ProductArchitecture>
    </InstallationTarget>
    <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.0,)">
      <ProductArchitecture>arm64</ProductArchitecture>
    </InstallationTarget>
  </Installation>
</PackageManifest>
'@
        Entries = $goodPayload
        ExpectedExit = 1
    },
    @{
        Name = "amd64-only"
        Manifest = @'
<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011">
  <Metadata>
    <Identity Id="SsmsIntelis.550e8400-e29b-41d4-a716-446655440000" Version="1.0.0.0" Language="en-US" Publisher="Test" />
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Ssms" Version="[22.3,)">
      <ProductArchitecture>amd64</ProductArchitecture>
    </InstallationTarget>
  </Installation>
</PackageManifest>
'@
        Entries = $goodPayload
        ExpectedExit = 1
    },
    @{
        Name = "no-manifest"
        Manifest = $null
        Entries = @{ "SsmsIntelis.dll" = "dummy" }
        ExpectedExit = 1
    },
    @{
        Name = "not-zip"
        Manifest = $null
        Entries = $null
        ExpectedExit = 2
        IsTextFile = $true
    },
    @{ Name = "system-memory"; Manifest = $goodManifest; Entries = (Add-Payload @{ "System.Memory.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "system-buffers"; Manifest = $goodManifest; Entries = (Add-Payload @{ "System.Buffers.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "unsafe"; Manifest = $goodManifest; Entries = (Add-Payload @{ "System.Runtime.CompilerServices.Unsafe.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "vectors"; Manifest = $goodManifest; Entries = (Add-Payload @{ "System.Numerics.Vectors.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "scriptdom"; Manifest = $goodManifest; Entries = (Add-Payload @{ "Microsoft.SqlServer.TransactSql.ScriptDom.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "unexpected-dll"; Manifest = $goodManifest; Entries = (Add-Payload @{ "Newtonsoft.Json.dll" = "dummy" }); ExpectedExit = 1 },
    @{ Name = "missing-host"; Manifest = $goodManifest; Entries = @{ "SsmsIntelis.dll" = "dummy"; "SsmsIntelis.Core.dll" = "dummy"; "SsmsIntelis.Metadata.dll" = "dummy" }; ExpectedExit = 1 },
    @{
        Name = "pkgdef-name-ok"
        Manifest = $goodManifest
        Entries = (Add-Payload @{ "Microsoft.VisualStudio.Foo.pkgdef" = "dummy" })
        ExpectedExit = 0
    }
)

# Track results
$passCount = 0
$failCount = 0
$results = @()

# Run each test case
foreach ($testCase in $testCases) {
    $caseName = $testCase.Name
    $expectedExit = $testCase.ExpectedExit

    try {
        $vsixPath = $null

        if ($testCase.IsTextFile) {
            # Create a text file, not a valid ZIP
            $vsixPath = Join-Path $tempBase "$caseName.vsix"
            Set-Content -LiteralPath $vsixPath -Value "This is not a ZIP file" -NoNewline
        }
        else {
            # Create a valid VSIX
            $vsixPath = New-TestVsix -Name $caseName -Entries $testCase.Entries -ManifestContent $testCase.Manifest
        }

        # Run the checker
        $output = & powershell -NoProfile -File $checkerPath -VsixPath $vsixPath 2>&1
        $actualExit = $LASTEXITCODE

        # Verify result
        if ($actualExit -eq $expectedExit) {
            Write-Output "PASS $caseName"
            $passCount++
            $results += "PASS $caseName"
        }
        else {
            Write-Output "FAIL $caseName expected $expectedExit got $actualExit"
            Write-Output "  Output: $output"
            $failCount++
            $results += "FAIL $caseName expected $expectedExit got $actualExit"
        }
    }
    catch {
        Write-Output "FAIL $caseName (exception: $_)"
        $failCount++
        $results += "FAIL $caseName (exception)"
    }
}

# Clean up
Remove-Item -LiteralPath $tempBase -Recurse -Force

# Report summary
Write-Output ""
Write-Output "=========================================="
Write-Output "Test Results: $passCount passed, $failCount failed"
Write-Output "=========================================="

# Exit with appropriate code
if ($failCount -gt 0) {
    exit 1
}
else {
    exit 0
}
