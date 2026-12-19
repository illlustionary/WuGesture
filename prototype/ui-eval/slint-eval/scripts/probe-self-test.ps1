#requires -Version 5.1
<#
External PowerShell probe for slint-eval --self-test.

It launches target\release\slint-eval.exe --self-test in its own process, follows
its stdout log for STATE_B / STATE_A markers, and samples the process every
~150-200 ms:
  - Working Set                    (Process.WorkingSet64)
  - Private Working Set            (PerformanceCounter "Process/Working Set - Private")
  - Private Bytes / Commit         (Process.PrivateMemorySize64)
  - Thread count / Handle count    (Process.Threads.Count / HandleCount)
  - CPU time                       (Process.TotalProcessorTime)
  - Process CPU time               (Process.TotalProcessorTime)

Per state (B = window shown, A = window minimized), memory medians are computed
over samples from +1.0 s to +6.5 s after the marker was observed. Static CPU is
the TotalProcessorTime delta between the first sample at/after +1.0 s and the
first sample at/after +6.0 s in that state.

Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\probe-self-test.ps1
  ... -Runs 3 -Backend winit-femtovg -OutDir scripts\measurements
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot "..\target\release\slint-eval.exe"),
    [int]$Runs = 3,
    [string]$Backend = "winit-femtovg",
    [string]$OutDir = (Join-Path $PSScriptRoot "measurements"),
    [string[]]$ExtraArgs = @()
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$inv = [System.Globalization.CultureInfo]::InvariantCulture

function Read-SharedText([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return "" }
    try {
        $fs = [System.IO.File]::Open($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        try {
            $sr = New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)
            try { return $sr.ReadToEnd() } finally { $sr.Dispose() }
        } finally { $fs.Dispose() }
    } catch {
        return ""
    }
}

function Get-Median([double[]]$values) {
    if ($null -eq $values -or $values.Count -eq 0) { return [double]::NaN }
    $sorted = @($values | Sort-Object)
    $n = $sorted.Count
    if ($n % 2 -eq 1) { return [double]$sorted[[int](($n - 1) / 2)] }
    return ([double]$sorted[$n / 2 - 1] + [double]$sorted[$n / 2]) / 2.0
}

function Invoke-Run([int]$runIndex) {
    $stdoutLog = Join-Path $OutDir ("run{0}.stdout.log" -f $runIndex)
    $stderrLog = Join-Path $OutDir ("run{0}.stderr.log" -f $runIndex)
    $sampleCsv = Join-Path $OutDir ("run{0}.samples.csv" -f $runIndex)
    Remove-Item -LiteralPath $stdoutLog, $stderrLog, $sampleCsv -ErrorAction SilentlyContinue

    $existing = @(Get-Process -Name "slint-eval" -ErrorAction SilentlyContinue)
    if ($existing.Count -gt 0) {
        throw "Found an existing slint-eval process (PID $($existing[0].Id)); refusing to measure to avoid mixing processes."
    }

    $startArgs = @("--self-test") + $ExtraArgs
    $prevBackend = $env:SLINT_BACKEND
    if ($Backend) { $env:SLINT_BACKEND = $Backend }

    $p = $null
    $pc = $null
    $samples = New-Object System.Collections.Generic.List[object]
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $startArgs -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru
        $pidValue = $p.Id

        # Wait for the process performance-counter instance.
        $instance = $null
        $deadline = $sw.Elapsed.TotalSeconds + 10.0
        while ($sw.Elapsed.TotalSeconds -lt $deadline) {
            $cat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
            $names = @($cat.GetInstanceNames())
            $cand = @($names | Where-Object { $_ -eq "slint-eval" -or $_ -like "slint-eval#*" })
            if ($cand.Count -gt 0) { $instance = $cand[0]; break }
            Start-Sleep -Milliseconds 50
        }
        if ($instance) {
            try {
                $pc = New-Object System.Diagnostics.PerformanceCounter("Process", "Working Set - Private", $instance)
                $null = $pc.NextValue()
            } catch {
                Write-Warning "Private Working Set counter unavailable: $($_.Exception.Message)"
                $pc = $null
            }
        } else {
            Write-Warning "Process counter instance 'slint-eval' not found."
        }

        $state = "startup"
        $stateDetectedMs = 0.0
        $lastSampleMs = -1000.0
        $timeoutMs = 75000.0
        $markers = @{}

        while (-not $p.HasExited -and $sw.Elapsed.TotalMilliseconds -lt $timeoutMs) {
            $text = Read-SharedText $stdoutLog

            if ($state -eq "startup" -and $text -match "(?m)^STATE_B\b") {
                $state = "B"
                $stateDetectedMs = $sw.Elapsed.TotalMilliseconds
                $markers["B_detected_ms"] = [math]::Round($stateDetectedMs, 1)
                $m = [regex]::Match($text, "(?m)^STATE_B\b.*?t_ms=(\d+)")
                if ($m.Success) { $markers["B_t_ms"] = [int]$m.Groups[1].Value }
            } elseif ($state -eq "B" -and $text -match "(?m)^STATE_A\b") {
                $state = "A"
                $stateDetectedMs = $sw.Elapsed.TotalMilliseconds
                $markers["A_detected_ms"] = [math]::Round($stateDetectedMs, 1)
                $m = [regex]::Match($text, "(?m)^STATE_A\b.*?t_ms=(\d+)")
                if ($m.Success) { $markers["A_t_ms"] = [int]$m.Groups[1].Value }
            } elseif ($state -eq "A" -and $text -match "(?m)^STATE_END\b") {
                $state = "ending"
            }

            $nowMs = $sw.Elapsed.TotalMilliseconds
            if (($state -eq "B" -or $state -eq "A" -or $state -eq "ending") -and ($nowMs - $lastSampleMs -ge 150.0)) {
                $lastSampleMs = $nowMs
                try {
                    $p.Refresh()
                    if (-not $p.HasExited) {
                        $pws = $null
                        if ($pc) {
                            $v = $pc.NextValue()
                            if ($v -gt 0.0) { $pws = [int64]$v }
                        }
                        $sampleState = if ($state -eq "ending") { "A" } else { $state }
                        $stateElapsed = $nowMs - $stateDetectedMs
                        $samples.Add([pscustomobject]@{
                            run = $runIndex
                            pid = $pidValue
                            state = $sampleState
                            elapsed_ms = [math]::Round($nowMs, 1)
                            state_elapsed_ms = [math]::Round($stateElapsed, 1)
                            ws_bytes = [int64]$p.WorkingSet64
                            pws_bytes = $pws
                            commit_bytes = [int64]$p.PrivateMemorySize64
                            threads = [int]$p.Threads.Count
                            handles = [int]$p.HandleCount
                            cpu_ms = [double]$p.TotalProcessorTime.TotalMilliseconds
                        })
                    }
                } catch {
                    # Process may exit between checks.
                }
            }
            Start-Sleep -Milliseconds 30
        }

        if (-not $p.HasExited) {
            try { $p.Kill() } catch { }
            throw "Run ${runIndex} timed out after $timeoutMs ms; process killed."
        }
        try { $null = $p.WaitForExit(2000) } catch { }
        $p.Refresh()
        $exitCode = $null
        try { $exitCode = $p.ExitCode } catch { }
        $sw.Stop()
        $finalText = Read-SharedText $stdoutLog
        $markers["exit_code"] = $exitCode
        $markers["probe_total_ms"] = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
        foreach ($name in @("B", "A")) {
            $m = [regex]::Match($finalText, "(?m)^STATE_$name\b.*?t_ms=(\d+)")
            if ($m.Success) { $markers["${name}_t_ms"] = [int]$m.Groups[1].Value }
        }
        $m = [regex]::Match($finalText, "(?m)^STATE_END\b.*?t_ms=(\d+)")
        if ($m.Success) { $markers["END_t_ms"] = [int]$m.Groups[1].Value }

        if (-not $markers.ContainsKey("B_t_ms") -or -not $markers.ContainsKey("A_t_ms")) {
            throw "Run ${runIndex}: missing STATE_B or STATE_A marker in stdout log (exit=$exitCode). See $stdoutLog"
        }
    } finally {
        if ($null -ne $p -and -not $p.HasExited) {
            try { $p.Kill() } catch { }
        }
        if ($pc) { $pc.Dispose() }
        if ($null -eq $prevBackend) { Remove-Item Env:SLINT_BACKEND -ErrorAction SilentlyContinue } else { $env:SLINT_BACKEND = $prevBackend }
    }

    $samples | Export-Csv -LiteralPath $sampleCsv -NoTypeInformation -Encoding UTF8

    $runSummary = [ordered]@{ run = $runIndex; markers = $markers; states = [ordered]@{} }
    foreach ($st in @("B", "A")) {
        $stSamples = @($samples | Where-Object { $_.state -eq $st })
        $stable = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 -and $_.state_elapsed_ms -le 6500.0 })
        if ($stable.Count -eq 0) { throw "Run ${runIndex} state ${st}: no stable samples." }

        $startSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 } | Select-Object -First 1)
        $endSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 6000.0 } | Select-Object -First 1)
        if ($startSample.Count -eq 0 -or $endSample.Count -eq 0) {
            throw "Run ${runIndex} state ${st}: not enough samples for static CPU window."
        }
        $cpuDelta = [double]$endSample[0].cpu_ms - [double]$startSample[0].cpu_ms
        $cpuSpan = [double]$endSample[0].elapsed_ms - [double]$startSample[0].elapsed_ms

        $pwsValues = [double[]]@($stable | Where-Object { $null -ne $_.pws_bytes } | ForEach-Object { [double]$_.pws_bytes })

        $runSummary.states[$st] = [ordered]@{
            samples_stable = $stable.Count
            ws_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.ws_bytes }))
            pws_bytes_median = if ($pwsValues.Count -gt 0) { Get-Median $pwsValues } else { $null }
            commit_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.commit_bytes }))
            threads_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.threads }))
            handles_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.handles }))
            cpu_start_ms = [double]$startSample[0].cpu_ms
            cpu_end_ms = [double]$endSample[0].cpu_ms
            cpu_span_ms = [math]::Round($cpuSpan, 1)
            static_cpu_delta_ms = [math]::Round($cpuDelta, 3)
            static_cpu_ms_per_5s = [math]::Round($cpuDelta * (5000.0 / $cpuSpan), 3)
            static_cpu_percent_one_core = [math]::Round(($cpuDelta / $cpuSpan) * 100.0, 4)
        }
    }
    return [pscustomobject]$runSummary
}

if (-not (Test-Path -LiteralPath $Exe)) {
    throw "Executable not found: $Exe (run cargo build --release first)"
}
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Cold-starting the .NET performance-counter subsystem takes several seconds on
# first use. Warm it up before launching the sample so polling begins right away
# and STATE_B is observed promptly.
try {
    $warmCat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
    $null = @($warmCat.GetInstanceNames())
    $warmPc = New-Object System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total")
    $null = $warmPc.NextValue()
    $warmPc.Dispose()
} catch {
    Write-Warning "Performance counter warm-up failed: $($_.Exception.Message)"
}

$envInfo = [ordered]@{
    timestamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    exe = $Exe
    exe_sha256 = (Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash
    exe_bytes = (Get-Item -LiteralPath $Exe).Length
    backend_env = $Backend
    runs = $Runs
    extra_args = $ExtraArgs
    os = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Caption)
    os_version = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Version)
    cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1 -ExpandProperty Name)
    total_ram_bytes = [int64](Get-CimInstance Win32_ComputerSystem | Select-Object -ExpandProperty TotalPhysicalMemory)
    ps_version = $PSVersionTable.PSVersion.ToString()
}
$envInfo | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutDir "environment.json") -Encoding UTF8

$results = New-Object System.Collections.Generic.List[object]
$allSamples = New-Object System.Collections.Generic.List[object]

for ($i = 1; $i -le $Runs; $i++) {
    Write-Host "=== Run $i / $Runs ==="
    $r = Invoke-Run $i
    $results.Add($r)
    $csv = Join-Path $OutDir ("run{0}.samples.csv" -f $i)
    if (Test-Path -LiteralPath $csv) {
        Import-Csv -LiteralPath $csv | ForEach-Object { $allSamples.Add($_) }
    }
    foreach ($st in @("B", "A")) {
        $s = $r.states[$st]
        Write-Host ("  State {0}: WS={1:N1} MB  PWS={2:N1} MB  Commit={3:N1} MB  Threads={4:N0}  Handles={5:N0}  staticCPU={6:N3} ms / {7:N1} ms" -f `
            $st, ($s.ws_bytes_median / 1MB), ($s.pws_bytes_median / 1MB), ($s.commit_bytes_median / 1MB), `
            $s.threads_median, $s.handles_median, $s.static_cpu_ms_per_5s, $s.cpu_span_ms)
    }
    Write-Host ("  Markers: B_t={0} ms, B_seen_at={1} ms, A_t={2} ms, A_seen_at={3} ms, END_t={4} ms, exit={5}" -f `
        $r.markers["B_t_ms"], $r.markers["B_detected_ms"], $r.markers["A_t_ms"], $r.markers["A_detected_ms"], $r.markers["END_t_ms"], $r.markers["exit_code"])
}

$allSamples | Export-Csv -LiteralPath (Join-Path $OutDir "probe-samples-all.csv") -NoTypeInformation -Encoding UTF8

$agg = [ordered]@{}
foreach ($st in @("B", "A")) {
    $stResults = @($results | ForEach-Object { $_.states[$st] })
    $agg[$st] = [ordered]@{
        runs = $stResults.Count
        ws_bytes_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.ws_bytes_median }))
        pws_bytes_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.pws_bytes_median }))
        commit_bytes_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.commit_bytes_median }))
        threads_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.threads_median }))
        handles_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.handles_median }))
        static_cpu_delta_ms_values = @($stResults | ForEach-Object { $_.static_cpu_delta_ms })
        static_cpu_delta_ms_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.static_cpu_delta_ms }))
        static_cpu_ms_per_5s_values = @($stResults | ForEach-Object { $_.static_cpu_ms_per_5s })
        static_cpu_ms_per_5s_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.static_cpu_ms_per_5s }))
    }
}

$summary = [ordered]@{
    environment = $envInfo
    runs = $results
    aggregate_across_runs = $agg
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $OutDir "probe-summary.json") -Encoding UTF8

Write-Host ""
Write-Host "=== Aggregate (median across runs) ==="
foreach ($st in @("B", "A")) {
    $a = $agg[$st]
    Write-Host ("State {0}: WS={1:N1} MB  PWS={2:N1} MB  Commit={3:N1} MB  Threads={4:N0}  Handles={5:N0}  staticCPU={6:N3} ms / 5 s (deltas: {7})" -f `
        $st, ($a.ws_bytes_median / 1MB), ($a.pws_bytes_median / 1MB), ($a.commit_bytes_median / 1MB), `
        $a.threads_median, $a.handles_median, $a.static_cpu_ms_per_5s_median, ($a.static_cpu_delta_ms_values -join ", "))
}
Write-Host "Artifacts written to $OutDir"
