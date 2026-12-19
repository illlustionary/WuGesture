#requires -Version 5.1
<#
T0.2-2 external lifecycle probe (non-intrusive).

Starts the Slint variant exe with a fixed SLINT_BACKEND, discovers the
`STATE_<NAME> ... t_ms=<n>` markers printed by the exe and samples the process
every ~150 ms while each state is current:

  - Working Set                    (Process.WorkingSet64)
  - Private Working Set            (PerformanceCounter "Process/Working Set - Private")
  - Commit / Private Bytes         (Process.PrivateMemorySize64)
  - Thread / Handle count          (Process.Threads.Count / HandleCount)
  - CPU time                       (Process.TotalProcessorTime)

Per state, memory medians are taken over samples with state_elapsed in
[1000, 6500] ms (relative to when the marker was first observed by this
script). Static CPU is the TotalProcessorTime delta between the first sample at
>= 1000 ms and the first sample at >= 6000 ms, normalised to 5 s.

This script deliberately does NOT use Add-Type, SetWindowPos, HWND_TOPMOST,
SetForegroundWindow, SendInput, SetCursorPos or any other topmost/focus/input
API. It only starts the process, reads its redirected stdout, queries process
properties / the PWS performance counter, and enforces a wall-clock timeout.

Usage:
  & scripts\probe-lifecycle.ps1 -Exe results\exe-software.exe -Backend winit-software `
      -OutDir results\lc-software\until-quit-hide -Runs 3 `
      -ExtraArgs @("--lifecycle","until-quit-hide")
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [string]$Backend = "winit-software",
    [Parameter(Mandatory=$true)][string]$OutDir,
    [int]$Runs = 3,
    [string[]]$ExtraArgs = @("--lifecycle", "until-quit-hide"),
    [double]$TimeoutMs = 70000.0,
    [string]$Label = ""
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

if (-not (Test-Path -LiteralPath $Exe)) { throw "Executable not found: $Exe" }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
$procName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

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

function Get-Median([double[]]$values) {
    if ($null -eq $values -or $values.Count -eq 0) { return $null }
    $sorted = @($values | Sort-Object)
    $n = $sorted.Count
    if ($n % 2 -eq 1) { return [double]$sorted[[int](($n - 1) / 2)] }
    return ([double]$sorted[$n / 2 - 1] + [double]$sorted[$n / 2]) / 2.0
}

function Invoke-Run([int]$runIndex) {
    $stdoutLog = Join-Path $OutDir ("run{0}.stdout.log" -f $runIndex)
    $stderrLog = Join-Path $OutDir ("run{0}.stderr.log" -f $runIndex)
    $sampleCsv = Join-Path $OutDir ("run{0}.samples.csv" -f $runIndex)
    foreach ($f in @($stdoutLog, $stderrLog, $sampleCsv)) {
        if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force -ErrorAction SilentlyContinue }
    }

    $existing = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
    if ($existing.Count -gt 0) {
        throw "Found an existing $procName process (PID $($existing[0].Id)); refusing to measure."
    }

    $prevBackend = $env:SLINT_BACKEND
    if ($Backend) { $env:SLINT_BACKEND = $Backend }
    # Per-run expansion of {outdir} and {run} tokens in ExtraArgs (e.g. a
    # distinct --shot-dir per run so screenshots of all runs are kept).
    $runArgs = @()
    foreach ($a in $ExtraArgs) {
        $runArgs += $a.Replace("{outdir}", $OutDir).Replace("{run}", "$runIndex")
    }

    $p = $null
    $pc = $null
    $samples = New-Object System.Collections.Generic.List[object]
    $stateOrder = New-Object System.Collections.Generic.List[string]
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $timedOut = $false
    $leftover = @()
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $runArgs -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru
        $pidValue = $p.Id

        # Locate the PWS performance-counter instance for this process.
        $instance = $null
        $pcDeadline = $sw.Elapsed.TotalSeconds + 5.0
        while ($sw.Elapsed.TotalSeconds -lt $pcDeadline -and -not $p.HasExited) {
            try {
                $cat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
                $names = @($cat.GetInstanceNames())
                $cand = @($names | Where-Object { $_ -eq $procName -or $_ -like "$procName#*" })
                if ($cand.Count -gt 0) { $instance = $cand[0]; break }
            } catch { }
            Start-Sleep -Milliseconds 30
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
            Write-Warning "Process counter instance '$procName' not found."
        }

        $state = ""
        $lastState = ""
        $stateDetectedMs = 0.0
        $lastSampleMs = -1000.0
        $processed = 0
        while (-not $p.HasExited) {
            $nowMs = $sw.Elapsed.TotalMilliseconds
            if ($nowMs -ge $TimeoutMs) {
                $timedOut = $true
                try { $p.Kill() } catch { }
                break
            }
            $text = Read-SharedText $stdoutLog
            $ms = [regex]::Matches($text, "(?m)^STATE_([A-Z0-9_]+)\b.*?t_ms=(\d+)")
            while ($processed -lt $ms.Count) {
                $m = $ms[$processed]
                $processed++
                $name = $m.Groups[1].Value
                if ($name -eq "END") { $state = "ending"; continue }
                if ($lastState -ne $name) {
                    $stateOrder.Add($name)
                    $lastState = $name
                    $state = $name
                    $stateDetectedMs = $nowMs
                }
            }
            if ($state -ne "" -and $state -ne "ending" -and ($nowMs - $lastSampleMs -ge 150.0)) {
                $lastSampleMs = $nowMs
                try {
                    $p.Refresh()
                    if (-not $p.HasExited) {
                        $pws = $null
                        if ($pc) {
                            $v = $pc.NextValue()
                            if ($v -gt 0.0) { $pws = [int64][math]::Round($v) }
                        }
                        $samples.Add([pscustomobject]@{
                            run = $runIndex
                            pid = $pidValue
                            state = $state
                            elapsed_ms = [math]::Round($nowMs, 1)
                            state_elapsed_ms = [math]::Round($nowMs - $stateDetectedMs, 1)
                            ws_bytes = [int64]$p.WorkingSet64
                            pws_bytes = $pws
                            commit_bytes = [int64]$p.PrivateMemorySize64
                            threads = [int]$p.Threads.Count
                            handles = [int]$p.HandleCount
                            cpu_ms = [double]$p.TotalProcessorTime.TotalMilliseconds
                        })
                    }
                } catch { }
            }
            Start-Sleep -Milliseconds 25
        }

        if (-not $p.HasExited) {
            try { $null = $p.WaitForExit(2000) } catch { }
        }
        try { $null = $p.WaitForExit(3000) } catch { }
        $p.Refresh()
        $exitCode = $null
        try { if ($p.HasExited) { $exitCode = $p.ExitCode } } catch { }
        $sw.Stop()
        $finalText = Read-SharedText $stdoutLog
        if ($null -eq $exitCode) {
            if ($finalText -match "WATCHDOG_TIMEOUT") { $exitCode = 124 }
            elseif ($timedOut) { $exitCode = "timeout_killed" }
            elseif ($finalText -match "(?m)^STATE_END ") { $exitCode = "clean" }
        }
        $events = @()
        foreach ($line in ($finalText -split "`r?`n")) {
            if ($line -match "^(MARK|ERROR|WATCHDOG|PROC_WINDOWS|WIN_STATE|LIFECYCLE|SHOT|STATE_)") { $events += $line }
        }
        $hb = [regex]::Matches($finalText, "(?m)^HEARTBEAT t_ms=(\d+) ticks=(\d+)")
        $hbFirst = $null
        $hbLast = $null
        if ($hb.Count -gt 0) {
            $hbFirst = [int64]$hb[0].Groups[1].Value
            $hbLast = [int64]$hb[$hb.Count - 1].Groups[1].Value
        }
        $heartbeats = [ordered]@{
            count = $hb.Count
            first_t_ms = $hbFirst
            last_t_ms = $hbLast
            t_ms = @($hb | ForEach-Object { [int64]$_.Groups[1].Value })
        }
        $markers = [ordered]@{
            exit_code = $exitCode
            timed_out = $timedOut
            probe_total_ms = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
            states_seen = $stateOrder.ToArray()
            heartbeats = $heartbeats
            events = $events
        }
    } finally {
        if ($null -ne $p -and -not $p.HasExited) { try { $p.Kill() } catch { } }
        if ($pc) { $pc.Dispose() }
        if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
    }

    Start-Sleep -Milliseconds 250
    $left = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
    if ($left.Count -gt 0) {
        $leftover = @($left | ForEach-Object { $_.Id })
        $left | ForEach-Object { try { $_.Kill() } catch { } }
        Write-Host ("WARNING leftover $procName processes after run {0}: {1}" -f $runIndex, ($leftover -join ","))
    }
    $markers["leftover_pids"] = $leftover

    if ($samples.Count -gt 0) {
        $samples | Export-Csv -LiteralPath $sampleCsv -NoTypeInformation -Encoding UTF8
    }

    $runSummary = [ordered]@{ run = $runIndex; markers = $markers; states = [ordered]@{} }
    foreach ($st in @($stateOrder | Select-Object -Unique)) {
        $stSamples = @($samples | Where-Object { $_.state -eq $st })
        $stable = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 -and $_.state_elapsed_ms -le 6500.0 })
        if ($stable.Count -eq 0) {
            $runSummary.states[$st] = [ordered]@{ samples_stable = 0; note = "no stable samples" }
            continue
        }
        $startSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 } | Select-Object -First 1)
        $endSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 6000.0 } | Select-Object -First 1)
        $cpuDelta = $null; $cpuSpan = $null
        if ($startSample.Count -gt 0 -and $endSample.Count -gt 0) {
            $cpuDelta = [double]$endSample[0].cpu_ms - [double]$startSample[0].cpu_ms
            $cpuSpan = [double]$endSample[0].elapsed_ms - [double]$startSample[0].elapsed_ms
        }
        $pwsValues = [double[]]@($stable | Where-Object { $null -ne $_.pws_bytes } | ForEach-Object { [double]$_.pws_bytes })
        $pwsMedianMiB = $null
        if ($pwsValues.Count -gt 0) { $pwsMedianMiB = [math]::Round((Get-Median $pwsValues) / 1MB, 3) }
        $cpuSpanRounded = $null
        $cpuDeltaRounded = $null
        $cpuPer5 = $null
        if ($null -ne $cpuSpan) {
            $cpuSpanRounded = [math]::Round($cpuSpan, 1)
            $cpuDeltaRounded = [math]::Round($cpuDelta, 3)
            $cpuPer5 = [math]::Round($cpuDelta * (5000.0 / $cpuSpan), 3)
        }
        $maxElapsed = ($stSamples | ForEach-Object { [double]$_.state_elapsed_ms } | Measure-Object -Maximum).Maximum
        $entry = [ordered]@{
            samples_stable = $stable.Count
            ws_mib = [math]::Round((Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.ws_bytes }))) / 1MB, 3)
            pws_mib = $pwsMedianMiB
            commit_mib = [math]::Round((Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.commit_bytes }))) / 1MB, 3)
            threads_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.threads }))
            handles_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.handles }))
            cpu_span_ms = $cpuSpanRounded
            static_cpu_delta_ms = $cpuDeltaRounded
            static_cpu_ms_per_5s = $cpuPer5
            last_sample_state_ms = [math]::Round($maxElapsed, 1)
        }
        $runSummary.states[$st] = $entry
    }
    return [pscustomobject]$runSummary
}

# Warm up performance counters once (reduces first-sample distortion).
try {
    $warmCat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
    $null = @($warmCat.GetInstanceNames())
} catch { Write-Warning "Performance counter warm-up failed: $($_.Exception.Message)" }

$envInfo = [ordered]@{
    timestamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    label = $Label
    exe = $Exe
    exe_sha256 = (Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash
    exe_bytes = (Get-Item -LiteralPath $Exe).Length
    backend_env = $Backend
    runs = $Runs
    extra_args = $ExtraArgs
    timeout_ms = $TimeoutMs
    os = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Caption)
    os_version = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Version)
    cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1 -ExpandProperty Name)
    total_ram_bytes = [int64](Get-CimInstance Win32_ComputerSystem | Select-Object -ExpandProperty TotalPhysicalMemory)
    ps_version = $PSVersionTable.PSVersion.ToString()
}
$envInfo | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutDir "environment.json") -Encoding UTF8

$results = New-Object System.Collections.Generic.List[object]
$allSamples = New-Object System.Collections.Generic.List[object]
$stateSet = New-Object System.Collections.Generic.List[string]
for ($i = 1; $i -le $Runs; $i++) {
    Write-Host "=== Run $i / $Runs ==="
    $r = Invoke-Run $i
    $results.Add($r)
    foreach ($st in @($r.states.Keys)) { if (-not $stateSet.Contains($st)) { $stateSet.Add($st) } }
    $csv = Join-Path $OutDir ("run{0}.samples.csv" -f $i)
    if (Test-Path -LiteralPath $csv) { Import-Csv -LiteralPath $csv | ForEach-Object { $allSamples.Add($_) } }
    foreach ($st in @($r.states.Keys)) {
        $s = $r.states[$st]
        if ($s.samples_stable -gt 0) {
        $pwsFmt = "n/a"
        if ($null -ne $s.pws_mib) { $pwsFmt = "{0:N2}" -f $s.pws_mib }
        Write-Host ("  State {0}: WS={1:N2} PWS={2} Commit={3:N2} MiB Threads={4} Handles={5} staticCPU={6} ms/5s (span {7} ms, n={8})" -f `
            $st, $s.ws_mib, $pwsFmt, $s.commit_mib, $s.threads_median, $s.handles_median, $s.static_cpu_ms_per_5s, $s.cpu_span_ms, $s.samples_stable)
        } else { Write-Host ("  State {0}: no stable samples" -f $st) }
    }
    Write-Host ("  exit={0} timed_out={1} states={2} heartbeats={3} leftover={4}" -f $r.markers.exit_code, $r.markers.timed_out, ($r.markers.states_seen -join ","), $r.markers.heartbeats.count, ($r.markers.leftover_pids -join ","))
}
if ($allSamples.Count -gt 0) {
    $allSamples | Export-Csv -LiteralPath (Join-Path $OutDir "probe-samples-all.csv") -NoTypeInformation -Encoding UTF8
}

$agg = [ordered]@{}
foreach ($st in $stateSet) {
    $stResults = @($results | ForEach-Object { $_.states[$st] } | Where-Object { $_.samples_stable -gt 0 })
    if ($stResults.Count -eq 0) { continue }
    $cpus = [double[]]@($stResults | ForEach-Object { $_.static_cpu_ms_per_5s })
    $pwsArr = [double[]]@($stResults | Where-Object { $null -ne $_.pws_mib } | ForEach-Object { [double]$_.pws_mib })
    $pwsAgg = $null
    if ($pwsArr.Count -gt 0) { $pwsAgg = Get-Median $pwsArr }
    $agg[$st] = [ordered]@{
        runs = $stResults.Count
        ws_mib_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.ws_mib }))
        pws_mib_median = $pwsAgg
        commit_mib_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.commit_mib }))
        threads_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.threads_median }))
        handles_median = Get-Median ([double[]]@($stResults | ForEach-Object { $_.handles_median }))
        static_cpu_ms_per_5s_values = $cpus
        static_cpu_ms_per_5s_median = Get-Median $cpus
        per_run_ws_mib = @($stResults | ForEach-Object { $_.ws_mib })
        per_run_pws_mib = @($stResults | ForEach-Object { $_.pws_mib })
        per_run_commit_mib = @($stResults | ForEach-Object { $_.commit_mib })
        per_run_threads = @($stResults | ForEach-Object { $_.threads_median })
        per_run_handles = @($stResults | ForEach-Object { $_.handles_median })
    }
}

$summary = [ordered]@{
    environment = $envInfo
    aggregate_across_runs = $agg
    runs = $results
}
$summary | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $OutDir "probe-summary.json") -Encoding UTF8

Write-Host ""
Write-Host "=== Aggregate (median across runs) ==="
foreach ($st in $stateSet) {
    if (-not $agg.Contains($st)) { continue }
    $a = $agg[$st]
    $pwsAggFmt = "n/a"
    if ($null -ne $a.pws_mib_median) { $pwsAggFmt = "{0:N2}" -f $a.pws_mib_median }
    Write-Host ("State {0}: WS={1:N2} PWS={2} Commit={3:N2} MiB Threads={4} Handles={5} staticCPU={6} ms/5s (runs={7})" -f `
        $st, $a.ws_mib_median, $pwsAggFmt, $a.commit_mib_median, $a.threads_median, $a.handles_median, $a.static_cpu_ms_per_5s_median, $a.runs)
}
Write-Host "Artifacts written to $OutDir"
