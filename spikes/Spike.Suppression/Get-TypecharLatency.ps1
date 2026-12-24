<#
.SYNOPSIS
    Offline TYPECHAR latency report for Spike.Suppression (SPIKE-002, check S6).
.DESCRIPTION
    Reads "tc-lat" lines from Spike.Suppression.log. Each line carries raw Stopwatch ticks:
      pre  = filter entry .. forward to next target
      fwd  = downstream chain (SQL LS + editor), NOT our overhead
      post = after forward .. filter exit (R1 dismissal lives here)
      diagTicks = time inside pre+post spent in spike-only diagnostics
    Filter overhead per keystroke = (pre + post - diagTicks) / swFreq * 1000 ms.
    Groups by mode (Passthrough/R1/R2/R3) and diag (0/1). Median and p95 use the nearest-rank method.
    S6 threshold: p95 overhead <= 1 ms with n >= 200. Use the diag=0 rows for the verdict.
.EXAMPLE
    .\Get-TypecharLatency.ps1 -LogPath "C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-002\local-22.9\session1\Spike.Suppression.log" -OutFile ...\latency.txt
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$LogPath,
    [string]$OutFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture

function Get-Rank([double[]]$sorted, [double]$q) {
    if ($sorted.Count -eq 0) { return [double]::NaN }
    $rank = [Math]::Ceiling($q * $sorted.Count)
    if ($rank -lt 1) { $rank = 1 }
    return $sorted[[int]$rank - 1]
}

$freq = $null
$rows = New-Object System.Collections.Generic.List[object]

foreach ($line in [IO.File]::ReadLines($LogPath)) {
    $f = $line.Split("`t")
    if ($f.Count -lt 6) { continue }
    if ($null -eq $freq) {
        $m = [regex]::Match($line, 'swFreq=(\d+)')
        if ($m.Success) { $freq = [double]$m.Groups[1].Value }
    }
    if ($f[4] -cne 'tc-lat') { continue }

    $kv = @{}
    for ($i = 5; $i -lt $f.Count; $i++) {
        $eq = $f[$i].IndexOf('=')
        if ($eq -gt 0) { $kv[$f[$i].Substring(0, $eq)] = $f[$i].Substring($eq + 1) }
    }
    $rows.Add([pscustomobject]@{
        Mode = $kv['mode']; Diag = $kv['diag']
        Pre = [double]$kv['pre']; Fwd = [double]$kv['fwd']; Post = [double]$kv['post']; DiagTicks = [double]$kv['diagTicks']
    })
}

if ($null -eq $freq) { $freq = 10000000.0; Write-Warning 'swFreq not found in log; assuming 10,000,000 ticks/s' }

$out = New-Object System.Collections.Generic.List[string]
$out.Add("Source: $LogPath")
$out.Add("swFreq: $freq ticks/s; tc-lat lines: $($rows.Count)")
$out.Add('')
$out.Add(('{0,-12} {1,4} {2,6} {3,12} {4,12} {5,12} {6,12} {7,10}' -f 'mode', 'diag', 'n', 'ovh_med_ms', 'ovh_p95_ms', 'ovh_max_ms', 'fwd_med_ms', 'S6(p95<=1)'))

foreach ($g in ($rows | Group-Object Mode, Diag | Sort-Object Name)) {
    $ovh = [double[]]($g.Group | ForEach-Object { ($_.Pre + $_.Post - $_.DiagTicks) / $freq * 1000.0 } | Sort-Object)
    $fwd = [double[]]($g.Group | ForEach-Object { $_.Fwd / $freq * 1000.0 } | Sort-Object)
    $p95 = Get-Rank $ovh 0.95
    $verdict = if ($ovh.Count -lt 200) { 'n<200' } elseif ($p95 -le 1.0) { 'PASS' } else { 'FAIL' }
    $first = $g.Group[0]
    $out.Add(('{0,-12} {1,4} {2,6} {3,12:N4} {4,12:N4} {5,12:N4} {6,12:N4} {7,10}' -f $first.Mode, $first.Diag, $ovh.Count,
        (Get-Rank $ovh 0.5), $p95, $ovh[$ovh.Count - 1], (Get-Rank $fwd 0.5), $verdict))
}

$out | ForEach-Object { Write-Host $_ }
if ($OutFile) { $out | Set-Content -Encoding UTF8 -Path $OutFile }
