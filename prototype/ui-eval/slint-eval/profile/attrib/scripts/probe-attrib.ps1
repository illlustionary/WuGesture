#requires -Version 5.1
<#
Attribution probe (T0.1). Adapted from slint-eval/scripts/probe-self-test.ps1 with the
same measurement definitions, extended with:
  - -Tag          : output file prefix (allows several configs in one OutDir)
  - -EnvJson      : JSON object of extra environment variables for the measured child
  - -StartupSamples: also sample from process start (state="startup") to observe cold start

Sampling (identical to the original probe):
  - Working Set                    Process.WorkingSet64
  - Private Working Set            PerformanceCounter "Process/Working Set - Private"
  - Private Bytes / Commit         Process.PrivateMemorySize64
  - Threads / Handles              Process.Threads.Count / HandleCount
  - CPU                            Process.TotalProcessorTime
Per state (B = shown, A = minimized, state_a = minimized per Slint 1.19 hide() caveat),
medians are taken over samples from +1.0 s to +6.5 s after the marker was first observed.
Static CPU = TotalProcessorTime delta between first sample >= +1.0 s and first sample >= +6.0 s.

Outputs in -OutDir:
  <Tag>.run<N>.stdout.log, <Tag>.run<N>.stderr.log, <Tag>.run<N>.samples.csv
  <Tag>.samples.all.csv, <Tag>.summary.json
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [int]$Runs = 3,
    [string]$Backend = "winit-femtovg",
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$Tag = "run",
    [string[]]$ExtraArgs = @(),
    [string]$EnvJson = "",
    [switch]$StartupSamples
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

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

if (-not (Test-Path -LiteralPath $Exe)) { throw "Executable not found: $Exe" }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path

$procName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)
# Windows "Process" performance counter instance names are truncated to 15 chars.
$instBase = $procName.Substring(0, [Math]::Min(15, $procName.Length))

$extraEnv = [ordered]@{}
if ($EnvJson) {
    $parsed = $EnvJson | ConvertFrom-Json
    foreach ($prop in $parsed.PSObject.Properties) { $extraEnv[$prop.Name] = [string]$prop.Value }
}

function Invoke-Run([int]$runIndex) {
    $stdoutLog = Join-Path $OutDir ("{0}.run{1}.stdout.log" -f $Tag, $runIndex)
    $stderrLog = Join-Path $OutDir ("{0}.run{1}.stderr.log" -f $Tag, $runIndex)
    $sampleCsv = Join-Path $OutDir ("{0}.run{1}.samples.csv" -f $Tag, $runIndex)
    Remove-Item -LiteralPath $stdoutLog, $stderrLog, $sampleCsv -ErrorAction SilentlyContinue

    $existing = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
    if ($existing.Count -gt 0) {
        throw "Found an existing $procName process (PID $($existing[0].Id)); refusing to measure to avoid mixing processes."
    }

    $startArgs = @("--self-test") + $ExtraArgs
    $saved = @{}
    foreach ($k in @("SLINT_BACKEND") + @($extraEnv.Keys)) {
        $saved[$k] = [Environment]::GetEnvironmentVariable($k, "Process")
    }
    if ($Backend) { $env:SLINT_BACKEND = $Backend } else { Remove-Item Env:SLINT_BACKEND -ErrorAction SilentlyContinue }
    foreach ($k in $extraEnv.Keys) { Set-Item -Path ("Env:" + $k) -Value $extraEnv[$k] }

    $p = $null
    $pc = $null
    $samples = New-Object System.Collections.Generic.List[object]
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $argLine = ($startArgs | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join " "
        $p = Start-Process -FilePath $Exe -ArgumentList $argLine -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru
        $null = $p.Handle   # cache handle so ExitCode stays readable after exit with redirection
        $pidValue = $p.Id

        $instance = $null
        $deadline = $sw.Elapsed.TotalSeconds + 10.0
        while ($sw.Elapsed.TotalSeconds -lt $deadline) {
            $cat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
            $names = @($cat.GetInstanceNames())
            $cand = @($names | Where-Object { $_ -eq $instBase -or $_ -like ($instBase + "#*") })
            if ($cand.Count -gt 0) { $instance = $cand[0]; break }
            if ($p.HasExited) { break }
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
            Write-Warning "Process counter instance '$instBase' not found."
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
            $take = $false
            if ($state -eq "startup") {
                if ($StartupSamples -and ($nowMs - $lastSampleMs -ge 100.0)) { $take = $true }
            } elseif ($state -eq "B" -or $state -eq "A" -or $state -eq "ending") {
                if ($nowMs - $lastSampleMs -ge 150.0) { $take = $true }
            }
            if ($take) {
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
                        $stateElapsed = if ($state -eq "startup") { 0.0 } else { $nowMs - $stateDetectedMs }
                        $samples.Add([pscustomobject]@{
                            tag = $Tag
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
            if ($state -eq "startup" -and -not $StartupSamples) { Start-Sleep -Milliseconds 20 } else { Start-Sleep -Milliseconds 20 }
        }

        if (-not $p.HasExited) {
            try { $p.Kill() } catch { }
            throw "Run ${runIndex} timed out after $timeoutMs ms; process killed."
        }
        try { $null = $p.WaitForExit(3000) } catch { }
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
            $m2 = [regex]::Match($finalText, "(?m)^STATE_$name\b.*?frames_b=(\d+) frames_a=(\d+)")
            if ($m2.Success) { $markers["${name}_frames_b"] = [int]$m2.Groups[1].Value; $markers["${name}_frames_a"] = [int]$m2.Groups[2].Value }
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
        foreach ($k in $saved.Keys) {
            if ($null -eq $saved[$k]) { Remove-Item -Path ("Env:" + $k) -ErrorAction SilentlyContinue } else { Set-Item -Path ("Env:" + $k) -Value $saved[$k] }
        }
    }

    $samples | Export-Csv -LiteralPath $sampleCsv -NoTypeInformation -Encoding UTF8

    $runSummary = [ordered]@{ tag = $Tag; run = $runIndex; markers = $markers; states = [ordered]@{}; startup = $null }
    $startupSamples = @($samples | Where-Object { $_.state -eq "startup" })
    if ($startupSamples.Count -gt 0) {
        $first = $startupSamples[0]
        $last = $startupSamples[$startupSamples.Count - 1]
        $runSummary.startup = [ordered]@{
            startup_samples = $startupSamples.Count
            first_sample_elapsed_ms = $first.elapsed_ms
            first_ws_bytes = $first.ws_bytes
            first_pws_bytes = $first.pws_bytes
            first_commit_bytes = $first.commit_bytes
            ws_bytes_peak = ($startupSamples | Measure-Object -Property ws_bytes -Maximum).Maximum
            ws_bytes_at_last_startup_sample = $last.ws_bytes
            last_startup_elapsed_ms = $last.elapsed_ms
        }
    }
    foreach ($st in @("B", "A")) {
        $stSamples = @($samples | Where-Object { $_.state -eq $st })
        $stable = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 -and $_.state_elapsed_ms -le 6500.0 })
        if ($stable.Count -eq 0) { throw "Run ${runIndex} state ${st}: no stable samples." }

        $startSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 1000.0 } | Select-Object -First 1)
        $endSample = @($stSamples | Where-Object { $_.state_elapsed_ms -ge 6000.0 } | Select-Object -First 1)
        $cpuDelta = $null; $cpuSpan = $null; $staticPer5 = $null
        if ($startSample.Count -gt 0 -and $endSample.Count -gt 0) {
            $cpuDelta = [double]$endSample[0].cpu_ms - [double]$startSample[0].cpu_ms
            $cpuSpan = [double]$endSample[0].elapsed_ms - [double]$startSample[0].elapsed_ms
            if ($cpuSpan -gt 0) { $staticPer5 = [math]::Round($cpuDelta * (5000.0 / $cpuSpan), 3) }
        }
        $pwsValues = [double[]]@($stable | Where-Object { $null -ne $_.pws_bytes } | ForEach-Object { [double]$_.pws_bytes })
        $firstStable = $stSamples | Select-Object -First 1
        $runSummary.states[$st] = [ordered]@{
            samples_stable = $stable.Count
            first_sample_ws_bytes = $firstStable.ws_bytes
            first_sample_state_elapsed_ms = $firstStable.state_elapsed_ms
            ws_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.ws_bytes }))
            ws_bytes_min = ($stable | Measure-Object -Property ws_bytes -Minimum).Minimum
            ws_bytes_max = ($stable | Measure-Object -Property ws_bytes -Maximum).Maximum
            pws_bytes_median = if ($pwsValues.Count -gt 0) { Get-Median $pwsValues } else { $null }
            pws_bytes_min = if ($pwsValues.Count -gt 0) { ($pwsValues | Measure-Object -Minimum).Minimum } else { $null }
            pws_bytes_max = if ($pwsValues.Count -gt 0) { ($pwsValues | Measure-Object -Maximum).Maximum } else { $null }
            commit_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.commit_bytes }))
            commit_bytes_min = ($stable | Measure-Object -Property commit_bytes -Minimum).Minimum
            commit_bytes_max = ($stable | Measure-Object -Property commit_bytes -Maximum).Maximum
            threads_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.threads }))
            handles_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.handles }))
            cpu_span_ms = if ($null -ne $cpuSpan) { [math]::Round($cpuSpan, 1) } else { $null }
            static_cpu_delta_ms = if ($null -ne $cpuDelta) { [math]::Round($cpuDelta, 3) } else { $null }
            static_cpu_ms_per_5s = $staticPer5
        }
    }
    return [pscustomobject]$runSummary
}

# Warm up .NET perf-counter subsystem before launching the measured sample.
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
    timestamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss.fff")
    tag = $Tag
    exe = $Exe
    exe_sha256 = (Get-FileHash -LiteralPath $Exe -Algorithm SHA256).Hash
    exe_bytes = (Get-Item -LiteralPath $Exe).Length
    backend_env = $Backend
    extra_args = $ExtraArgs
    extra_env = $extraEnv
    runs = $Runs
    startup_samples_enabled = [bool]$StartupSamples
    os = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Caption)
    os_version = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Version)
    os_build = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty BuildNumber)
    os_last_boot = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty LastBootUpTime).ToString("yyyy-MM-dd HH:mm:ss")
    cpu = ((Get-CimInstance Win32_Processor | Select-Object -First 1 -ExpandProperty Name) + "").Trim()
    total_ram_bytes = [int64](Get-CimInstance Win32_ComputerSystem | Select-Object -ExpandProperty TotalPhysicalMemory)
    ps_version = $PSVersionTable.PSVersion.ToString()
    ps_is64bit = [Environment]::Is64BitProcess
    slint_version = "1.19.1"
    renderer = "winit 0.30.13 + femtovg 0.28.0 (OpenGL), SLINT_BACKEND=winit-femtovg"
}

$results = New-Object System.Collections.Generic.List[object]
$allSamples = New-Object System.Collections.Generic.List[object]

for ($i = 1; $i -le $Runs; $i++) {
    Write-Host ("=== [{0}] Run {1} / {2} ===" -f $Tag, $i, $Runs)
    $r = Invoke-Run $i
    $results.Add($r)
    $csv = Join-Path $OutDir ("{0}.run{1}.samples.csv" -f $Tag, $i)
    if (Test-Path -LiteralPath $csv) {
        Import-Csv -LiteralPath $csv | ForEach-Object { $allSamples.Add($_) }
    }
    foreach ($st in @("B", "A")) {
        $s = $r.states[$st]
        $pwsMed = if ($null -ne $s.pws_bytes_median) { $s.pws_bytes_median / 1MB } else { [double]::NaN }
        Write-Host ("  State {0}: WS={1:N2} MiB  PWS={2:N2} MiB  Commit={3:N2} MiB  Threads={4:N0}  Handles={5:N0}  staticCPU={6} ms/5s" -f `
            $st, ($s.ws_bytes_median / 1MB), $pwsMed, ($s.commit_bytes_median / 1MB), `
            $s.threads_median, $s.handles_median, $s.static_cpu_ms_per_5s)
    }
    Write-Host ("  Markers: B_t={0} ms, B_seen_at={1} ms, A_t={2} ms, A_seen_at={3} ms, END_t={4} ms, exit={5}, startup_samples={6}" -f `
        $r.markers["B_t_ms"], $r.markers["B_detected_ms"], $r.markers["A_t_ms"], $r.markers["A_detected_ms"], $r.markers["END_t_ms"], $r.markers["exit_code"], $(if ($r.startup) { $r.startup.startup_samples } else { 0 }))
}

$allSamples | Export-Csv -LiteralPath (Join-Path $OutDir ("{0}.samples.all.csv" -f $Tag)) -NoTypeInformation -Encoding UTF8

$agg = [ordered]@{}
foreach ($st in @("B", "A")) {
    $stResults = @($results | ForEach-Object { $_.states[$st] })
    $pwsVals = @($stResults | Where-Object { $null -ne $_.pws_bytes_median } | ForEach-Object { [double]$_.pws_bytes_median })
    $agg[$st] = [ordered]@{
        runs = $stResults.Count
        ws_bytes_per_run = @($stResults | ForEach-Object { $_.ws_bytes_median })
        ws_bytes_median = Get-Median ([double[]]@($stResults | ForEach-Object { [double]$_.ws_bytes_median }))
        ws_bytes_min = ($stResults | ForEach-Object { $_.ws_bytes_median } | Measure-Object -Minimum).Minimum
        ws_bytes_max = ($stResults | ForEach-Object { $_.ws_bytes_median } | Measure-Object -Maximum).Maximum
        pws_bytes_per_run = @($stResults | ForEach-Object { $_.pws_bytes_median })
        pws_bytes_median = if ($pwsVals.Count -gt 0) { Get-Median $pwsVals } else { $null }
        pws_bytes_min = if ($pwsVals.Count -gt 0) { ($pwsVals | Measure-Object -Minimum).Minimum } else { $null }
        pws_bytes_max = if ($pwsVals.Count -gt 0) { ($pwsVals | Measure-Object -Maximum).Maximum } else { $null }
        commit_bytes_per_run = @($stResults | ForEach-Object { $_.commit_bytes_median })
        commit_bytes_median = Get-Median ([double[]]@($stResults | ForEach-Object { [double]$_.commit_bytes_median }))
        commit_bytes_min = ($stResults | ForEach-Object { $_.commit_bytes_median } | Measure-Object -Minimum).Minimum
        commit_bytes_max = ($stResults | ForEach-Object { $_.commit_bytes_median } | Measure-Object -Maximum).Maximum
        threads_median = Get-Median ([double[]]@($stResults | ForEach-Object { [double]$_.threads_median }))
        handles_median = Get-Median ([double[]]@($stResults | ForEach-Object { [double]$_.handles_median }))
        static_cpu_ms_per_5s_values = @($stResults | ForEach-Object { $_.static_cpu_ms_per_5s })
        static_cpu_ms_per_5s_median = if (@($stResults | Where-Object { $null -ne $_.static_cpu_ms_per_5s }).Count -gt 0) { Get-Median ([double[]]@($stResults | ForEach-Object { [double]$_.static_cpu_ms_per_5s })) } else { $null }
        samples_stable_per_run = @($stResults | ForEach-Object { $_.samples_stable })
    }
}

$summary = [ordered]@{
    environment = $envInfo
    runs = $results
    aggregate_across_runs = $agg
}
$summary | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $OutDir ("{0}.summary.json" -f $Tag)) -Encoding UTF8

Write-Host ""
Write-Host ("=== [{0}] Aggregate (median across runs, MiB = 1,048,576 bytes) ===" -f $Tag)
foreach ($st in @("B", "A")) {
    $a = $agg[$st]
    $pws = if ($null -ne $a.pws_bytes_median) { $a.pws_bytes_median / 1MB } else { [double]::NaN }
    Write-Host ("State {0}: WS={1:N2} MiB (range {2:N2}-{3:N2})  PWS={4:N2} MiB  Commit={5:N2} MiB  Threads={6:N0}  Handles={7:N0}  staticCPU={8} ms/5s" -f `
        $st, ($a.ws_bytes_median / 1MB), ($a.ws_bytes_min / 1MB), ($a.ws_bytes_max / 1MB), $pws, ($a.commit_bytes_median / 1MB), `
        $a.threads_median, $a.handles_median, $a.static_cpu_ms_per_5s_median)
}
Write-Host ("Artifacts written to {0} ({1}.summary.json)" -f $OutDir, $Tag)
