#requires -Version 5.1
<#
W2 driver: launches a --self-test executable, waits for STATE_B / STATE_A markers and takes
working-set page classification snapshots inside the stable window (at +2.0 s and +4.5 s after
each marker is first observed). No other probe runs concurrently so samples are not mixed.

Outputs (OutDir):
  <Tag>.<state><idx>.json          classification summary
  <Tag>.<state><idx>.regions.csv   per-region raw data (address, type, path, ws pages)
  <Tag>.<state><idx>.stdout.log / .stderr.log (run-level logs are <Tag>.stdout.log)
  <Tag>.capture.json               run-level manifest with timings and Get-Process gauges
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$Tag = "cap",
    [string]$Backend = "winit-femtovg",
    [string[]]$ExtraArgs = @(),
    [string]$EnvJson = "",
    [double[]]$SnapshotTimesMs = @(2000.0, 4500.0)
)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
. (Join-Path $PSScriptRoot "ws-pages-lib.ps1")

if (-not (Test-Path -LiteralPath $Exe)) { throw "Executable not found: $Exe" }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path

$procName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)
$exeLeaf = [System.IO.Path]::GetFileName($Exe)
$existing = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
if ($existing.Count -gt 0) { throw "Found an existing $procName process (PID $($existing[0].Id)); refusing to measure." }

$extraEnv = [ordered]@{}
if ($EnvJson) {
    $parsed = $EnvJson | ConvertFrom-Json
    foreach ($prop in $parsed.PSObject.Properties) { $extraEnv[$prop.Name] = [string]$prop.Value }
}

function Read-SharedText([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return "" }
    try {
        $fs = [System.IO.File]::Open($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        try {
            $sr = New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)
            try { return $sr.ReadToEnd() } finally { $sr.Dispose() }
        } finally { $fs.Dispose() }
    } catch { return "" }
}

$stdoutLog = Join-Path $OutDir ("{0}.stdout.log" -f $Tag)
$stderrLog = Join-Path $OutDir ("{0}.stderr.log" -f $Tag)
Remove-Item -LiteralPath $stdoutLog, $stderrLog -ErrorAction SilentlyContinue

$startArgs = @("--self-test") + $ExtraArgs
$saved = @{ SLINT_BACKEND = [Environment]::GetEnvironmentVariable("SLINT_BACKEND", "Process") }
if ($Backend) { $env:SLINT_BACKEND = $Backend } else { Remove-Item Env:SLINT_BACKEND -ErrorAction SilentlyContinue }
foreach ($k in $extraEnv.Keys) { Set-Item -Path ("Env:" + $k) -Value $extraEnv[$k] }

$p = $null
$snapshots = New-Object System.Collections.Generic.List[object]
$manifest = [ordered]@{
    tag = $Tag
    timestamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss.fff")
    exe = $Exe
    exe_sha256 = (Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash
    exe_bytes = (Get-Item -LiteralPath $Exe).Length
    backend_env = $Backend
    extra_args = $ExtraArgs
    extra_env = $extraEnv
    snapshot_times_ms = $SnapshotTimesMs
    os = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Caption)
    os_version = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Version)
    ps_version = $PSVersionTable.PSVersion.ToString()
    ps_is64bit = [Environment]::Is64BitProcess
    slint_version = "1.19.1"
    markers = [ordered]@{}
    snapshots = $null
    snap_errors = @()
}
$sw = [System.Diagnostics.Stopwatch]::StartNew()
try {
    $argLine = ($startArgs | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join " "
    $p = Start-Process -FilePath $Exe -ArgumentList $argLine -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru
    $null = $p.Handle
    $manifest["pid"] = $p.Id

    $state = "startup"
    $stateDetectedMs = 0.0
    $nextIdx = 0
    $pending = @()
    $timeoutMs = 75000.0

    while (-not $p.HasExited -and $sw.Elapsed.TotalMilliseconds -lt $timeoutMs) {
        $text = Read-SharedText $stdoutLog
        if ($state -eq "startup" -and $text -match "(?m)^STATE_B\b") {
            $state = "B"; $stateDetectedMs = $sw.Elapsed.TotalMilliseconds; $nextIdx = 0
            $m = [regex]::Match($text, "(?m)^STATE_B\b.*?t_ms=(\d+)")
            if ($m.Success) { $manifest.markers["B_t_ms"] = [int]$m.Groups[1].Value }
            $manifest.markers["B_detected_ms"] = [math]::Round($stateDetectedMs, 1)
        } elseif ($state -eq "B" -and $text -match "(?m)^STATE_A\b") {
            if ($pending.Count -gt 0) { throw "Snapshot still pending at STATE_A transition" }
            $state = "A"; $stateDetectedMs = $sw.Elapsed.TotalMilliseconds; $nextIdx = 0
            $m = [regex]::Match($text, "(?m)^STATE_A\b.*?t_ms=(\d+)")
            if ($m.Success) { $manifest.markers["A_t_ms"] = [int]$m.Groups[1].Value }
            $manifest.markers["A_detected_ms"] = [math]::Round($stateDetectedMs, 1)
        } elseif ($state -eq "A" -and $text -match "(?m)^STATE_END\b") {
            $state = "ending"
        }

        if (($state -eq "B" -or $state -eq "A") -and $nextIdx -lt $SnapshotTimesMs.Count) {
            $stateElapsed = $sw.Elapsed.TotalMilliseconds - $stateDetectedMs
            if ($stateElapsed -ge $SnapshotTimesMs[$nextIdx]) {
                $idx = $nextIdx + 1
                $nextIdx++
                $label = "{0}_{1}{2}" -f $Tag, $state, $idx
                $beforeElapsed = [math]::Round($stateElapsed, 1)
                $p.Refresh()
                $gaugeWs = [int64]$p.WorkingSet64
                $gaugeCommit = [int64]$p.PrivateMemorySize64
                $gaugeThreads = [int]$p.Threads.Count
                $gaugeHandles = [int]$p.HandleCount
                try {
                    $snap = Get-WsClassifiedSnapshot -ProcessId $p.Id -ExeName $exeLeaf -IncludeRegions
                    $afterElapsed = [math]::Round($sw.Elapsed.TotalMilliseconds - $stateDetectedMs, 1)
                    $regions = $snap["regions"]
                    $snap.Remove("regions")
                    $snap["label"] = $label
                    $snap["state"] = $state
                    $snap["state_elapsed_ms_before"] = $beforeElapsed
                    $snap["state_elapsed_ms_after"] = $afterElapsed
                    $snap["process_gauges"] = [ordered]@{
                        ws_bytes = $gaugeWs; commit_bytes = $gaugeCommit; threads = $gaugeThreads; handles = $gaugeHandles
                    }
                    $jsonPath = Join-Path $OutDir ($label + ".json")
                    $regCsvPath = Join-Path $OutDir ($label + ".regions.csv")
                    $snap | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $jsonPath -Encoding UTF8
                    $regions | Export-Csv -LiteralPath $regCsvPath -NoTypeInformation -Encoding UTF8
                    $snapshots.Add([ordered]@{
                        label = $label; state = $state; index = $idx
                        state_elapsed_ms_before = $beforeElapsed; state_elapsed_ms_after = $afterElapsed
                        working_set_mib = $snap["working_set_mib"]
                        page_total_from_pages_mib = $snap["page_total_from_pages_mib"]
                        reconciliation_diff_bytes = $snap["reconciliation_diff_bytes"]
                        json = $jsonPath; regions_csv = $regCsvPath
                    })
                    Write-Host ("  snapshot {0}: state_elapsed {1}->{2} ms  WS={3:N2} MiB  pages_total={4:N2} MiB  diff={5} B" -f `
                        $label, $beforeElapsed, $afterElapsed, $snap["working_set_mib"], $snap["page_total_from_pages_mib"], $snap["reconciliation_diff_bytes"])
                } catch {
                    $manifest.snap_errors += ("{0}: {1}" -f $label, $_.Exception.Message)
                    Write-Warning ("snapshot {0} failed: {1}" -f $label, $_.Exception.Message)
                }
            }
        }
        Start-Sleep -Milliseconds 25
    }
    if (-not $p.HasExited) {
        try { $p.Kill() } catch { }
        throw "Capture run timed out after $timeoutMs ms; process killed."
    }
    try { $null = $p.WaitForExit(3000) } catch { }
    $p.Refresh()
    $exitCode = $null
    try { $exitCode = $p.ExitCode } catch { }
    $manifest.markers["exit_code"] = $exitCode
    $sw.Stop()
    $manifest["total_ms"] = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
} finally {
    if ($null -ne $p -and -not $p.HasExited) { try { $p.Kill() } catch { } }
    foreach ($k in $saved.Keys) {
        if ($null -eq $saved[$k]) { Remove-Item -Path ("Env:" + $k) -ErrorAction SilentlyContinue } else { Set-Item -Path ("Env:" + $k) -Value $saved[$k] }
    }
}
$manifest["snapshots"] = $snapshots
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutDir ("{0}.capture.json" -f $Tag)) -Encoding UTF8
Write-Host ("Capture done: {0} snapshots, exit={1}" -f $snapshots.Count, $manifest.markers["exit_code"])
