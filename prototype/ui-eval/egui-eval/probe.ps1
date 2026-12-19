#requires -Version 5.1
<#
.SYNOPSIS
  External probe for the WuGesture egui-eval sample (egui 0.38.1 / eframe / wgpu).

.DESCRIPTION
  Launches target\release\egui-eval.exe with --self-test or --scroll-bench, timestamps its
  stdout markers, and samples the target process from outside:
    * Working Set, Private Bytes (commit), threads, handles, CPU time: [System.Diagnostics.Process]
      every -SampleMs (default 200 ms).
    * Private Working Set: a concurrent `typeperf` ("\Process(egui-eval)\Working Set - Private",
      1 s interval) because WMI Win32_PerfRawData calls take ~0.5 s and would delay marker capture.
  No Add-Type / P/Invoke is used (Add-Type is blocked by the local tool policy).

  Outputs:
    results\<tag>-probe.json   structured raw numbers + stdout/stderr
    logs\<tag>.stdout.log      timestamped stdout
    logs\<tag>-privatews.csv   raw typeperf output

.EXAMPLE
  pwsh -NoProfile -File .\probe.ps1 -Mode all
  pwsh -NoProfile -File .\probe.ps1 -Mode self-test
  pwsh -NoProfile -File .\probe.ps1 -Mode scroll-bench
#>
[CmdletBinding()]
param(
    [ValidateSet('self-test', 'scroll-bench', 'all')]
    [string]$Mode = 'all',

    [string]$Exe = (Join-Path $PSScriptRoot 'target\release\egui-eval.exe'),

    # Stable window inside each 8 s state: [marker + SettleMs, marker + SettleMs + WindowMs]
    [int]$SettleMs = 2000,
    [int]$WindowMs = 5000,
    [int]$SampleMs = 200,

    [string]$ResultsDir = (Join-Path $PSScriptRoot 'results'),
    [string]$LogsDir = (Join-Path $PSScriptRoot 'logs')
)

$ErrorActionPreference = 'Stop'
$inv = [System.Globalization.CultureInfo]::InvariantCulture

function Get-Median {
    param([object]$Values)
    $nums = New-Object System.Collections.Generic.List[double]
    foreach ($v in @($Values)) {
        if ($null -ne $v) { $nums.Add([double]$v) }
    }
    if ($nums.Count -eq 0) { return $null }
    $sorted = @($nums | Sort-Object)
    $mid = [int][math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2 -eq 1) { return [double]$sorted[$mid] }
    return ([double]$sorted[$mid - 1] + [double]$sorted[$mid]) / 2.0
}

function Get-BytesToMb {
    param($Bytes)
    if ($null -eq $Bytes) { return $null }
    return [math]::Round(([double]$Bytes) / 1MB, 2)
}

function Get-FastSample {
    param([int]$ProcId, [System.Diagnostics.Stopwatch]$Stopwatch)
    try {
        $gp = [System.Diagnostics.Process]::GetProcessById($ProcId)
        $s = [pscustomobject]@{
            t_ms          = [math]::Round($Stopwatch.Elapsed.TotalMilliseconds, 1)
            working_set   = [double]$gp.WorkingSet64
            private_bytes = [double]$gp.PrivateMemorySize64
            threads       = [int]$gp.Threads.Count
            handles       = [int]$gp.HandleCount
            cpu_ms        = [double]$gp.TotalProcessorTime.TotalMilliseconds
        }
        $gp.Dispose()
        return $s
    } catch {
        return $null
    }
}

function Read-PrivateWsCsv {
    param([string]$Path)
    $rows = New-Object System.Collections.ArrayList
    if (-not (Test-Path -LiteralPath $Path)) { return $rows }
    try {
        $rawLines = Get-Content -LiteralPath $Path -ErrorAction SilentlyContinue
        foreach ($line in @($rawLines)) {
            if ($line -match '^"([^"]+)","([^"]+)"\s*$') {
                $ts = $Matches[1]
                $val = $Matches[2]
                if ($val -match '^[0-9]+(\.[0-9]+)?$') {
                    try {
                        $dt = [DateTime]::Parse($ts, [System.Globalization.CultureInfo]::CurrentCulture, [System.Globalization.DateTimeStyles]::AssumeLocal)
                        [void]$rows.Add([pscustomobject]@{
                            utc   = $dt.ToUniversalTime()
                            bytes = [double]::Parse($val, $inv)
                        })
                    } catch {
                        # Ignore unparsable timestamp rows.
                    }
                }
            }
        }
    } catch {
        # Best-effort; Private WS is optional.
    }
    return $rows
}

function Summarize-StableWindow {
    param(
        [string]$Label,
        [object[]]$Samples,
        [object[]]$PrivateSamples,
        [double]$MarkerMs,
        [DateTime]$RunStartUtc,
        [int]$Settle,
        [int]$Window
    )
    $startMs = $MarkerMs + $Settle
    $endMs = $startMs + $Window
    $win = @($Samples | Where-Object { $_.t_ms -ge $startMs -and $_.t_ms -le $endMs })
    if ($win.Count -lt 2) {
        throw "Not enough samples in state $Label window [$startMs, $endMs] (got $($win.Count))."
    }
    $first = $win[0]
    $last = $win[$win.Count - 1]
    $spanSec = ($last.t_ms - $first.t_ms) / 1000.0
    $cpuDelta = $last.cpu_ms - $first.cpu_ms
    $cpuPer5 = $cpuDelta * 5.0 / $spanSec

    $startUtc = $RunStartUtc.AddMilliseconds($startMs)
    $endUtc = $RunStartUtc.AddMilliseconds($endMs)
    $privWin = @($PrivateSamples | Where-Object { $_.utc -ge $startUtc -and $_.utc -le $endUtc })

    return [pscustomobject]@{
        state                       = $Label
        target_window_rel_ms        = @([int]$startMs, [int]$endMs)
        actual_sample_window_rel_ms = @($first.t_ms, $last.t_ms)
        actual_span_sec             = [math]::Round($spanSec, 3)
        sample_count                = $win.Count
        private_ws_sample_count     = $privWin.Count
        working_set_mb              = Get-BytesToMb (Get-Median ($win | ForEach-Object { $_.working_set }))
        private_working_set_mb      = Get-BytesToMb (Get-Median ($privWin | ForEach-Object { $_.bytes }))
        private_bytes_mb            = Get-BytesToMb (Get-Median ($win | ForEach-Object { $_.private_bytes }))
        threads_median              = [int](Get-Median ($win | ForEach-Object { $_.threads }))
        handles_median              = [int](Get-Median ($win | ForEach-Object { $_.handles }))
        cpu_delta_ms                = [math]::Round($cpuDelta, 2)
        cpu_delta_ms_per_5s_norm    = [math]::Round($cpuPer5, 2)
        cpu_start_ms                = [math]::Round($first.cpu_ms, 1)
        cpu_end_ms                  = [math]::Round($last.cpu_ms, 1)
    }
}

function Invoke-ProbeRun {
    param(
        [string]$Tag,
        [string[]]$RunArgs,
        [int]$TimeoutSec
    )

    $resultsDirAbs = [System.IO.Path]::GetFullPath($ResultsDir)
    $logsDirAbs = [System.IO.Path]::GetFullPath($LogsDir)
    [void](New-Item -ItemType Directory -Force -Path $resultsDirAbs)
    [void](New-Item -ItemType Directory -Force -Path $logsDirAbs)

    $jsonPath = Join-Path $resultsDirAbs "$Tag-probe.json"
    $stdoutLog = Join-Path $logsDirAbs "$Tag.stdout.log"
    $perfCsv = Join-Path $logsDirAbs "$Tag-privatews.csv"
    $perfErr = Join-Path $logsDirAbs "$Tag-privatews.err.log"
    foreach ($p in @($jsonPath, $stdoutLog, $perfCsv, $perfErr)) {
        if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
    }

    $exeName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)
    $existing = @(Get-Process -Name $exeName -ErrorAction SilentlyContinue)
    if ($existing.Count -gt 0) {
        throw "Found $($existing.Count) existing '$exeName' process(es). Close them before probing so perf-counter instance names stay unique."
    }

    Write-Host ""
    Write-Host "=== Probe [$Tag] : $Exe $($RunArgs -join ' ') ==="

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $Exe
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    if ($RunArgs.Count -gt 0) { $psi.Arguments = ($RunArgs -join ' ') }
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true

    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $runStartUtc = [DateTime]::UtcNow
    [void]$proc.Start()
    $targetPid = $proc.Id
    $readTask = $proc.StandardOutput.ReadLineAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()

    # Concurrent 1 Hz Private Working Set sampling. typeperf is slow to start/exit, so it runs
    # in the background and never blocks stdout marker handling.
    $perfProc = $null
    $counterPath = '"\Process(' + $exeName + ')\Working Set - Private"'
    try {
        $perfProc = Start-Process -FilePath 'typeperf.exe' `
            -ArgumentList @($counterPath, '-si', '1', '-sc', '80') `
            -PassThru -WindowStyle Hidden `
            -RedirectStandardOutput $perfCsv -RedirectStandardError $perfErr
    } catch {
        Write-Warning "Could not start typeperf for Private Working Set: $($_.Exception.Message)"
    }

    $samples = New-Object System.Collections.ArrayList
    $lines = New-Object System.Collections.ArrayList
    $markers = @{}
    $markerTokens = @('STATE_B', 'STATE_A', 'MODAL_OPENED', 'MODAL_CLOSED', 'MINIMIZE_REQUEST',
        'A_END', 'SELF_TEST_DONE', 'BENCH_START', 'BENCH_END', 'WATCHDOG_TIMEOUT', 'DPI_AWARENESS',
        'B_PHASE_REPAINT_CAUSES', 'INPUT_CONDITIONS', 'POINTER_STATE', 'IME_ENV', 'FIRST_FRAME_OK', 'DISPLAY')
    $nextSampleMs = 0.0
    $stdoutDone = $false
    $timedOut = $false

    try {
        while ($true) {
            if (-not $stdoutDone) {
                if ($readTask.Wait(20)) {
                    $line = $readTask.GetAwaiter().GetResult()
                    if ($null -eq $line) {
                        $stdoutDone = $true
                    } else {
                        $tLine = $sw.Elapsed.TotalMilliseconds
                        $line = $line.TrimEnd("`r", "`n")
                        [void]$lines.Add([pscustomobject]@{ t_ms = [math]::Round($tLine, 1); line = $line })
                        Write-Host ("  [{0,7:N0} ms] {1}" -f $tLine, $line)
                        foreach ($tok in $markerTokens) {
                            if ($line.StartsWith($tok) -and -not $markers.ContainsKey($tok)) {
                                $markers[$tok] = [math]::Round($tLine, 1)
                            }
                        }
                        $readTask = $proc.StandardOutput.ReadLineAsync()
                        # Keep draining immediately so batched lines get distinct-enough timestamps
                        # and sampling is not starved.
                        continue
                    }
                }
            } else {
                Start-Sleep -Milliseconds 10
            }

            if ($proc.HasExited -and $stdoutDone) { break }

            $now = $sw.Elapsed.TotalMilliseconds
            if ($now -ge $nextSampleMs -and -not $proc.HasExited) {
                $s = Get-FastSample -ProcId $targetPid -Stopwatch $sw
                if ($null -ne $s) { [void]$samples.Add($s) }
                $nextSampleMs = $now + $SampleMs
            }

            if ($sw.Elapsed.TotalSeconds -gt $TimeoutSec) {
                $timedOut = $true
                Write-Warning "Probe timeout after $TimeoutSec s; killing target pid $targetPid."
                try { $proc.Kill() } catch { }
                break
            }
        }
    } finally {
        if (-not $proc.HasExited) {
            try { [void]$proc.WaitForExit(3000) } catch { }
        }
        if (-not $proc.HasExited) {
            try { $proc.Kill() } catch { }
            try { [void]$proc.WaitForExit(2000) } catch { }
        }
        if ($null -ne $perfProc) {
            try {
                if (-not $perfProc.HasExited) { $perfProc.Kill() }
            } catch { }
            try { [void]$perfProc.WaitForExit(2000) } catch { }
        }
        $sw.Stop()
    }

    $exitCode = $null
    if ($proc.HasExited) { $exitCode = $proc.ExitCode }
    $stderrText = ''
    try { $stderrText = $errTask.GetAwaiter().GetResult() } catch { }

    # Give typeperf a moment to flush its last line before reading the CSV.
    Start-Sleep -Milliseconds 250
    $privateSamples = Read-PrivateWsCsv -Path $perfCsv

    # Persist raw stdout log.
    $logLines = @($lines | ForEach-Object { ("[{0,8:N1} ms] {1}" -f $_.t_ms, $_.line) })
    Set-Content -LiteralPath $stdoutLog -Value $logLines -Encoding UTF8

    $states = @{}
    $bench = $null
    $stateErrors = @()

    if ($Tag -eq 'self-test') {
        foreach ($stateName in @('STATE_B', 'STATE_A')) {
            if (-not $markers.ContainsKey($stateName)) {
                $stateErrors += "Missing marker $stateName"
                continue
            }
            try {
                $states[$stateName.Substring(6)] = Summarize-StableWindow `
                    -Label $stateName.Substring(6) `
                    -Samples @($samples) `
                    -PrivateSamples @($privateSamples) `
                    -MarkerMs $markers[$stateName] `
                    -RunStartUtc $runStartUtc `
                    -Settle $SettleMs `
                    -Window $WindowMs
            } catch {
                $stateErrors += $_.Exception.Message
            }
        }
    }

    if ($Tag -eq 'scroll-bench') {
        if ($markers.ContainsKey('BENCH_START') -and $markers.ContainsKey('BENCH_END')) {
            $bStart = [double]$markers['BENCH_START']
            $bEnd = [double]$markers['BENCH_END']
            $bWin = @($samples | Where-Object { $_.t_ms -ge $bStart -and $_.t_ms -le $bEnd })
            $benchLine = ($lines | Where-Object { $_.line.StartsWith('BENCH_END') } | Select-Object -First 1).line
            if ($bWin.Count -ge 2) {
                $bf = $bWin[0]
                $bl = $bWin[$bWin.Count - 1]
                $spanSec = ($bl.t_ms - $bf.t_ms) / 1000.0
                $cpuDelta = $bl.cpu_ms - $bf.cpu_ms
                $benchDurationMs = $bEnd - $bStart
                $frames = 300.0
                if ($benchLine -match 'frames=(\d+)') { $frames = [double]$Matches[1] }
                $cpuPerFrame = ($cpuDelta * ($benchDurationMs / 1000.0) / $spanSec) / $frames
                $privWin = @($privateSamples | Where-Object {
                        $_.utc -ge $runStartUtc.AddMilliseconds($bStart) -and
                        $_.utc -le $runStartUtc.AddMilliseconds($bEnd)
                    })
                $bench = [pscustomobject]@{
                    marker_window_rel_ms        = @($bStart, $bEnd)
                    marker_duration_ms          = [math]::Round($benchDurationMs, 1)
                    actual_sample_window_rel_ms = @($bf.t_ms, $bl.t_ms)
                    actual_sample_span_sec      = [math]::Round($spanSec, 3)
                    sample_count                = $bWin.Count
                    frames                      = [int]$frames
                    working_set_mb              = Get-BytesToMb (Get-Median ($bWin | ForEach-Object { $_.working_set }))
                    private_working_set_mb      = Get-BytesToMb (Get-Median ($privWin | ForEach-Object { $_.bytes }))
                    private_working_set_samples = $privWin.Count
                    private_bytes_mb            = Get-BytesToMb (Get-Median ($bWin | ForEach-Object { $_.private_bytes }))
                    threads_median              = [int](Get-Median ($bWin | ForEach-Object { $_.threads }))
                    handles_median              = [int](Get-Median ($bWin | ForEach-Object { $_.handles }))
                    cpu_delta_ms_observed       = [math]::Round($cpuDelta, 2)
                    cpu_total_ms_est            = [math]::Round($cpuDelta * ($benchDurationMs / 1000.0) / $spanSec, 2)
                    cpu_ms_per_frame_est        = [math]::Round($cpuPerFrame, 3)
                    app_bench_end_line          = $benchLine
                }
            } else {
                $stateErrors += 'Not enough samples inside BENCH_START..BENCH_END'
            }
        } else {
            $stateErrors += 'Missing BENCH_START or BENCH_END marker'
        }
    }

    $result = [pscustomobject]@{
        tag              = $Tag
        exe              = $Exe
        args             = @($RunArgs)
        run_started_utc  = $runStartUtc.ToString('o')
        exit_code        = $exitCode
        timed_out        = $timedOut
        duration_ms      = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
        sample_interval_ms_target = $SampleMs
        settle_ms        = $SettleMs
        stable_window_ms = $WindowMs
        markers          = $markers
        markers_rel_utc  = $(if ($markers.ContainsKey('STATE_B')) { 'ms from target process Start()' } else { $null })
        states           = $states
        bench            = $bench
        state_errors     = @($stateErrors)
        private_ws_source = 'typeperf 1 Hz "\Process(egui-eval)\Working Set - Private" (concurrent)'
        stdout_log       = $stdoutLog
        stderr           = $stderrText
        stdout           = @($lines)
    }

    $json = $result | ConvertTo-Json -Depth 8
    Set-Content -LiteralPath $jsonPath -Value $json -Encoding UTF8

    Write-Host ""
    Write-Host "--- Probe summary [$Tag] ---"
    Write-Host ("exit_code={0} duration_ms={1} timed_out={2} fast_samples={3} privatews_samples={4}" -f `
            $exitCode, $result.duration_ms, $timedOut, $samples.Count, $privateSamples.Count)
    foreach ($err in $stateErrors) { Write-Warning $err }
    if ($Tag -eq 'self-test') {
        foreach ($key in @('B', 'A')) {
            if ($states.ContainsKey($key)) {
                $s = $states[$key]
                Write-Host ("STATE_{0}: WS={1} MB  PrivateWS={2} MB  PrivateBytes={3} MB  Threads={4}  Handles={5}  CPUΔ={6} ms over {7} s (5s-norm {8} ms)  [samples: fast={9}, privWS={10}, window={11}..{12} ms rel]" -f `
                        $key, $s.working_set_mb, $s.private_working_set_mb, $s.private_bytes_mb,
                    $s.threads_median, $s.handles_median, $s.cpu_delta_ms, $s.actual_span_sec,
                    $s.cpu_delta_ms_per_5s_norm, $s.sample_count, $s.private_ws_sample_count,
                    $s.actual_sample_window_rel_ms[0], $s.actual_sample_window_rel_ms[1])
            }
        }
    }
    if ($null -ne $bench) {
        Write-Host ("BENCH: WS={0} MB  PrivateWS={1} MB  PrivateBytes={2} MB  Threads={3}  Handles={4}  CPUΔ={5} ms over {6} s → est total {7} ms, est {8} ms/frame; app: {9}" -f `
                $bench.working_set_mb, $bench.private_working_set_mb, $bench.private_bytes_mb,
            $bench.threads_median, $bench.handles_median, $bench.cpu_delta_ms_observed,
            $bench.actual_sample_span_sec, $bench.cpu_total_ms_est, $bench.cpu_ms_per_frame_est,
            $bench.app_bench_end_line)
    }
    Write-Host "JSON: $jsonPath"

    return $result
}

if (-not (Test-Path -LiteralPath $Exe)) {
    throw "Target exe not found: $Exe. Run 'cargo build --release --manifest-path .\Cargo.toml' first."
}

$allResults = @()
if ($Mode -eq 'all' -or $Mode -eq 'self-test') {
    $allResults += Invoke-ProbeRun -Tag 'self-test' -RunArgs @('--self-test') -TimeoutSec 85
}
if ($Mode -eq 'all' -or $Mode -eq 'scroll-bench') {
    $allResults += Invoke-ProbeRun -Tag 'scroll-bench' -RunArgs @('--scroll-bench') -TimeoutSec 55
}

$bad = @($allResults | Where-Object { $_.exit_code -ne 0 -or $_.timed_out -or @($_.state_errors).Count -gt 0 })
if ($bad.Count -gt 0) {
    Write-Warning "Probe finished with problems. See JSON results and logs."
    exit 1
}
Write-Host "Probe completed OK."
exit 0
