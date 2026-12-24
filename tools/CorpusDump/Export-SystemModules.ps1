<#
.SYNOPSIS
    Exports the T-SQL definitions of system modules to a local corpus folder (TEST-005, D-019.8).
.DESCRIPTION
    For each server and database, reads sys.all_sql_modules and writes one file per module to
    <repo>\artifacts\corpus\<server>\<db>\<schema>.<name>.sql
    The folder is gitignored and must never be committed. Integrated Security only.
    PowerShell 5.1, System.Data.SqlClient.
.PARAMETER Servers
    Server names. Default: localhost and localhost\SQL2025.
.PARAMETER Databases
    Databases to read. Default: master and msdb.
.PARAMETER OutputRoot
    Output root. Default: <repo>\artifacts\corpus
#>
[CmdletBinding()]
param(
    [string[]]$Servers = @('localhost', 'localhost\SQL2025'),
    [string[]]$Databases = @('master', 'msdb'),
    [string]$OutputRoot
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

if (-not $OutputRoot) {
    $repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $OutputRoot = Join-Path $repoRoot 'artifacts\corpus'
}

Add-Type -AssemblyName System.Data

function ConvertTo-SafeFileName([string]$name) {
    $invalid = [System.IO.Path]::GetInvalidFileNameChars()
    $sb = New-Object System.Text.StringBuilder
    foreach ($ch in $name.ToCharArray()) {
        if ($invalid -contains $ch) { [void]$sb.Append('_') } else { [void]$sb.Append($ch) }
    }
    $s = $sb.ToString()
    if ($s.Length -gt 150) { $s = $s.Substring(0, 150) }
    return $s
}

$query = @'
SELECT OBJECT_SCHEMA_NAME(m.object_id) + '.' + OBJECT_NAME(m.object_id) AS full_name,
       m.object_id,
       m.definition
FROM sys.all_sql_modules AS m
WHERE m.definition IS NOT NULL
ORDER BY m.object_id;
'@

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$summary = @()

foreach ($server in $Servers) {
    $serverDir = ConvertTo-SafeFileName $server
    foreach ($db in $Databases) {
        $count = 0
        $status = 'ok'
        $connStr = 'Data Source={0};Initial Catalog={1};Integrated Security=SSPI;Connect Timeout=5;Application Name=Intelis.CorpusDump' -f $server, $db
        $conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
        try {
            $conn.Open()
            $outDir = Join-Path (Join-Path $OutputRoot $serverDir) (ConvertTo-SafeFileName $db)
            New-Item -ItemType Directory -Force -Path $outDir | Out-Null
            $cmd = $conn.CreateCommand()
            $cmd.CommandText = $query
            $cmd.CommandTimeout = 120
            $reader = $cmd.ExecuteReader()
            $used = @{}
            try {
                while ($reader.Read()) {
                    $full = if ($reader.IsDBNull(0)) { 'unnamed' } else { $reader.GetString(0) }
                    $objectId = $reader.GetInt32(1)
                    $def = $reader.GetString(2)
                    $file = ConvertTo-SafeFileName $full
                    if ($used.ContainsKey($file.ToLowerInvariant())) { $file = '{0}.{1}' -f $file, $objectId }
                    $used[$file.ToLowerInvariant()] = $true
                    [System.IO.File]::WriteAllText((Join-Path $outDir ($file + '.sql')), $def, $utf8NoBom)
                    $count++
                }
            }
            finally { $reader.Dispose() }
        }
        catch {
            $status = 'FAILED: ' + $_.Exception.Message
        }
        finally { $conn.Dispose() }
        $summary += [pscustomobject]@{ Server = $server; Database = $db; Files = $count; Status = $status }
    }
}

$summary | Format-Table -AutoSize | Out-String | Write-Host
Write-Host ('Total files: {0}' -f (($summary | Measure-Object -Property Files -Sum).Sum))
Write-Host ('Output: {0}' -f $OutputRoot)
