<#
.SYNOPSIS
    Offline filter-latency report for Spike.AsyncCompletion (SPIKE-006, G-3: p95 <= 30 ms on 5,000 items).
.DESCRIPTION
    Reads Spike.AsyncCompletion.log (tab-separated: ISO-UTC, seq, tid, ui|bg, event, key=value...).
      key            sw = Stopwatch at no-op command filter entry (TYPECHAR / BACKSPACE), view, ch, sessBefore
      items-updated  sw = IAsyncCompletionSession.ItemsUpdated (filter+sort finished, worker thread), view, upd
      ui-idle        sw = Background-priority dispatcher callback queued from that ItemsUpdated (after Render), upd
    Pairing: each items-updated is attributed to the latest key in the same view with key.sw < update.sw.
    The first update attributed to a key gives that key's latency. Keys with no update are counted as "no-update"
    (outside a session, or superseded by a faster next key). Only keys typed while a session was open (sessBefore=1)
    count toward the "filter" verdict; session-start keys (sessBefore=0) are reported separately.
    Median and p95 use the nearest-rank method. Verdict needs n >= 100.
.EXAMPLE
    .\Get-CompletionLatency.ps1 -LogPath C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-006\local-22.9\latency\Spike.AsyncCompletion.log -OutFile ...\latency.txt
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$LogPath,
    [string]$OutFile,
    [double]$BudgetMs = 30.0,
    [int]$MinN = 100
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

function Parse-Kv([string[]]$f) {
    $kv = @{}
    for ($i = 5; $i -lt $f.Count; $i++) {
        $eq = $f[$i].IndexOf('=')
        if ($eq -gt 0) { $kv[$f[$i].Substring(0, $eq)] = $f[$i].Substring($eq + 1) }
    }
    return $kv
}

$freq = $null
$keys = New-Object System.Collections.Generic.List[object]
$updates = New-Object System.Collections.Generic.List[object]
$idle = @{}

foreach ($line in [IO.File]::ReadLines($LogPath)) {
    $f = $line.Split("`t")
    if ($f.Count -lt 6) { continue }
    $evt = $f[4]
    if ($null -eq $freq) {
        $m = [regex]::Match($line, 'swFreq=(\d+)')
        if ($m.Success) { $freq = [double]$m.Groups[1].Value }
    }
    if ($evt -ceq 'key') {
        $kv = Parse-Kv $f
        $keys.Add([pscustomobject]@{ View = $kv['view']; K = [long]$kv['k']; Ch = $kv['ch']; SessBefore = $kv['sessBefore']; Sw = [long]$kv['sw']; Upd = $null })
    }
    elseif ($evt -ceq 'items-updated') {
        $kv = Parse-Kv $f
        $updates.Add([pscustomobject]@{ View = $kv['view']; Upd = $kv['upd']; Sw = [long]$kv['sw']; Count = $kv['count'] })
    }
    elseif ($evt -ceq 'ui-idle') {
        $kv = Parse-Kv $f
        $idle[$kv['upd']] = [long]$kv['sw']
    }
}

if ($null -eq $freq) { $freq = 10000000.0; Write-Warning 'swFreq not found in log; assuming 10,000,000 ticks/s' }

# Attribute updates to keys (per view, both lists sorted by sw).
foreach ($vg in ($keys | Group-Object View)) {
    $vk = @($vg.Group | Sort-Object Sw)
    $vu = @($updates | Where-Object { $_.View -ceq $vg.Name } | Sort-Object Sw)
    $ki = -1
    foreach ($u in $vu) {
        while (($ki + 1) -lt $vk.Count -and $vk[$ki + 1].Sw -lt $u.Sw) { $ki++ }
        if ($ki -ge 0 -and $null -eq $vk[$ki].Upd) { $vk[$ki].Upd = $u }
    }
}

$out = New-Object System.Collections.Generic.List[string]
$out.Add("Source: $LogPath")
$out.Add("swFreq: $freq ticks/s; key lines: $($keys.Count); items-updated: $($updates.Count); ui-idle: $($idle.Count)")
$out.Add("Budget: p95 <= $BudgetMs ms, n >= $MinN (G-3). Nearest-rank percentiles.")
$out.Add('')
$out.Add(('{0,-22} {1,6} {2,9} {3,11} {4,11} {5,11} {6,11} {7,11} {8,9}' -f 'group', 'keys', 'noUpdate', 'upd_med', 'upd_p95', 'upd_max', 'idle_med', 'idle_p95', 'verdict'))

function Add-Row([string]$name, $groupIn) {
    $group = @($groupIn)
    $withUpd = @($group | Where-Object { $null -ne $_.Upd })
    $noUpd = $group.Count - $withUpd.Count
    $u = [double[]]@($withUpd | ForEach-Object { ($_.Upd.Sw - $_.Sw) / $freq * 1000.0 } | Sort-Object)
    $i = [double[]]@($withUpd | Where-Object { $idle.ContainsKey($_.Upd.Upd) } | ForEach-Object { ($idle[$_.Upd.Upd] - $_.Sw) / $freq * 1000.0 } | Sort-Object)
    $p95 = Get-Rank $u 0.95
    $verdict = if ($u.Count -lt $MinN) { "n<$MinN" } elseif ($p95 -le $BudgetMs) { 'PASS' } else { 'FAIL' }
    $max = if ($u.Count -gt 0) { $u[$u.Count - 1] } else { [double]::NaN }
    $script:out.Add(('{0,-22} {1,6} {2,9} {3,11:N2} {4,11:N2} {5,11:N2} {6,11:N2} {7,11:N2} {8,9}' -f $name, $group.Count, $noUpd,
        (Get-Rank $u 0.5), $p95, $max, (Get-Rank $i 0.5), (Get-Rank $i 0.95), $verdict))
}

Add-Row 'all' $keys.ToArray()
Add-Row 'filter (sessBefore=1)' @($keys | Where-Object { $_.SessBefore -ceq '1' })
Add-Row 'start (sessBefore=0)' @($keys | Where-Object { $_.SessBefore -ceq '0' })
Add-Row 'filter: letters' @($keys | Where-Object { $_.SessBefore -ceq '1' -and $_.Ch -cmatch '^[A-Za-z]$' })
Add-Row 'filter: digits' @($keys | Where-Object { $_.SessBefore -ceq '1' -and $_.Ch -cmatch '^[0-9]$' })
Add-Row 'filter: backspace' @($keys | Where-Object { $_.SessBefore -ceq '1' -and $_.Ch -ceq '<bs>' })
$out.Add('')
$out.Add('upd_* = key -> ItemsUpdated (ms); idle_* = key -> Background dispatcher callback after that update (ms, upper bound for list visible).')
$out.Add('The G-3 verdict uses the "filter (sessBefore=1)" row, upd_p95.')

$out | ForEach-Object { Write-Host $_ }
if ($OutFile) { $out | Set-Content -Encoding UTF8 -Path $OutFile }
