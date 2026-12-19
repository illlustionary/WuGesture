#requires -Version 5.1
<#
Generic external PowerShell probe for slint-variant (W5/W6/W7).

Adapted from prototype/ui-eval/slint-eval/scripts/probe-self-test.ps1 (which is
left untouched). Instead of hard-coding STATE_B/STATE_A it discovers any
`STATE_<NAME> ... t_ms=<n>` marker printed by the target process and samples the
process every ~150 ms while that state is current:

  - Working Set                    (Process.WorkingSet64)
  - Private Working Set            (PerformanceCounter "Process/Working Set - Private")
  - Private Bytes / Commit         (Process.PrivateMemorySize64)
  - Thread / Handle count          (Process.Threads.Count / HandleCount)
  - CPU time                       (Process.TotalProcessorTime)

Per state, memory medians are computed over samples from +1.0 s to +6.5 s after
the state marker was observed. Static CPU is the TotalProcessorTime delta between
the first sample at/after +1.0 s and the first sample at/after +6.0 s in that
state (normalised to 5 s).

The process is killed if it does not exit before -TimeoutMs (default 80 s; the
target exe also has its own 90 s watchdog).

Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\probe-variant.ps1 `
      -Exe ..\data\exe-femtovg-default.exe -Backend winit-femtovg `
      -OutDir ..\data\w5-femtovg\selftest -Runs 3 -ExtraArgs "--self-test"
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [int]$Runs = 3,
    [string]$Backend = "winit-femtovg",
    [Parameter(Mandatory=$true)][string]$OutDir,
    [string[]]$ExtraArgs = @(),
    [string]$Label = "",
    [double]$TimeoutMs = 80000.0
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

if (-not (Test-Path -LiteralPath $Exe)) { throw "Executable not found: $Exe" }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
$procName = [System.IO.Path]::GetFileNameWithoutExtension($Exe)

if (-not ("WuWinFront" -as [type])) {
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WuWinFront {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    public static IntPtr FindByPid(uint pid, string title) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (wp == pid) {
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                if (sb.ToString() == title) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@
}
function Set-WindowTopMost([int]$procId, [string]$title) {
    $h = [WuWinFront]::FindByPid([uint32]$procId, $title)
    if ($h -ne [IntPtr]::Zero) {
        # HWND_TOPMOST=-1, SWP_NOSIZE|SWP_NOMOVE|SWP_SHOWWINDOW = 0x1|0x2|0x40
        [WuWinFront]::ShowWindow($h, 5) | Out-Null
        [WuWinFront]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x43) | Out-Null
        return $true
    }
    return $false
}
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
    foreach ($f in @($stdoutLog, $stderrLog, $sampleCsv)) { if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force -ErrorAction SilentlyContinue } }

    $existing = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
    if ($existing.Count -gt 0) {
        throw "Found an existing $procName process (PID $($existing[0].Id)); refusing to measure."
    }

    $prevBackend = $env:SLINT_BACKEND
    if ($Backend) { $env:SLINT_BACKEND = $Backend }

    $p = $null
    $pc = $null
    $samples = New-Object System.Collections.Generic.List[object]
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $stateOrder = New-Object System.Collections.Generic.List[string]
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $ExtraArgs -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog -PassThru
        $pidValue = $p.Id

        $instance = $null
        $deadline = $sw.Elapsed.TotalSeconds + 10.0
        while ($sw.Elapsed.TotalSeconds -lt $deadline) {
            $cat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
            $names = @($cat.GetInstanceNames())
            $cand = @($names | Where-Object { $_ -eq $procName -or $_ -like "$procName#*" })
            if ($cand.Count -gt 0) { $instance = $cand[0]; break }
            Start-Sleep -Milliseconds 40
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
        $stateDetectedMs = 0.0
        $lastSampleMs = -1000.0
        $lastState = ""
        $processed = 0
        $frontSet = $false
        $frontTries = 0
        while (-not $p.HasExited -and -not $frontSet -and $frontTries -lt 40) {
            $frontSet = Set-WindowTopMost $p.Id "WuGesture Slint Eval"
            $frontTries++
            if (-not $frontSet) { Start-Sleep -Milliseconds 100 }
        }

        while (-not $p.HasExited -and $sw.Elapsed.TotalMilliseconds -lt $TimeoutMs) {
            $text = Read-SharedText $stdoutLog
            $ms = [regex]::Matches($text, "(?m)^STATE_([A-Z0-9_]+)\b.*?t_ms=(\d+)")
            # Process only STATE_ markers that were not seen in earlier polls.
            while ($processed -lt $ms.Count) {
                $m = $ms[$processed]
                $processed++
                $name = $m.Groups[1].Value
                if ($name -eq "END") { $state = "ending"; continue }
                if ($lastState -ne $name) {
                    $stateOrder.Add($name)
                    $lastState = $name
                    $state = $name
                    $stateDetectedMs = $sw.Elapsed.TotalMilliseconds
                    $null = Set-WindowTopMost $p.Id "WuGesture Slint Eval"
                }
            }

            $nowMs = $sw.Elapsed.TotalMilliseconds
            if ($state -ne "" -and $state -ne "ending" -and ($nowMs - $lastSampleMs -ge 150.0)) {
                $lastSampleMs = $nowMs
                try {
                    $p.Refresh()
                    if (-not $p.HasExited) {
                        $pws = $null
                        if ($pc) {
                            $v = $pc.NextValue()
                            if ($v -gt 0.0) { $pws = [int64]$v }
                        }
                        $stateElapsed = $nowMs - $stateDetectedMs
                        $samples.Add([pscustomobject]@{
                            run = $runIndex
                            pid = $pidValue
                            state = $state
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
                } catch { }
            }
            Start-Sleep -Milliseconds 30
        }

        if (-not $p.HasExited) {
            try { $p.Kill() } catch { }
            throw "Run ${runIndex} timed out after $TimeoutMs ms; process killed."
        }
        try { $null = $p.WaitForExit(2000) } catch { }
        $p.Refresh()
        $exitCode = $null
        try { $exitCode = $p.ExitCode } catch { }
        $sw.Stop()
        $finalText = Read-SharedText $stdoutLog
        $events = @()
        foreach ($line in ($finalText -split "`r?`n")) {
            if ($line -match "^(MARK|ERROR|WATCHDOG|PROC_WINDOWS|WINDOW_DIAG|SELFTEST|SCROLL_BENCH|LIFECYCLE)\b") {
                $events += $line
            }
        }
        $markers = [ordered]@{
            exit_code = $exitCode
            probe_total_ms = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
            foreground_topmost_set = $frontSet
            states_seen = $stateOrder.ToArray()
            events = $events
        }
    } finally {
        if ($null -ne $p -and -not $p.HasExited) { try { $p.Kill() } catch { } }
        if ($pc) { $pc.Dispose() }
        if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
    }

    $samples | Export-Csv -LiteralPath $sampleCsv -NoTypeInformation -Encoding UTF8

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
        $entry = [ordered]@{
            samples_stable = $stable.Count
            ws_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.ws_bytes }))
            pws_bytes_median = if ($pwsValues.Count -gt 0) { Get-Median $pwsValues } else { $null }
            commit_bytes_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.commit_bytes }))
            threads_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.threads }))
            handles_median = Get-Median ([double[]]@($stable | ForEach-Object { [double]$_.handles }))
            cpu_span_ms = if ($null -ne $cpuSpan) { [math]::Round($cpuSpan, 1) } else { $null }
            static_cpu_delta_ms = if ($null -ne $cpuDelta) { [math]::Round($cpuDelta, 3) } else { $null }
            static_cpu_ms_per_5s = if ($null -ne $cpuDelta) { [math]::Round($cpuDelta * (5000.0 / $cpuSpan), 3) } else { $null }
        }
        $runSummary.states[$st] = $entry
    }
    return [pscustomobject]$runSummary
}

try {
    $warmCat = New-Object System.Diagnostics.PerformanceCounterCategory("Process")
    $null = @($warmCat.GetInstanceNames())
    $warmPc = New-Object System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total")
    $null = $warmPc.NextValue()
    $warmPc.Dispose()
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
            Write-Host ("  State {0}: WS={1:N1} MiB  PWS={2:N1} MiB  Commit={3:N1} MiB  Threads={4:N0}  Handles={5:N0}  staticCPU={6:N3} ms / {7:N1} ms" -f `
                $st, ($s.ws_bytes_median / 1MB), ($s.pws_bytes_median / 1MB), ($s.commit_bytes_median / 1MB), `
                $s.threads_median, $s.handles_median, $s.static_cpu_ms_per_5s, $s.cpu_span_ms)
        } else { Write-Host ("  State {0}: no stable samples" -f $st) }
    }
    Write-Host ("  Events: exit={0} states={1}" -f $r.markers["exit_code"], ($r.markers["states_seen"] -join ","))
}

$allSamples | Export-Csv -LiteralPath (Join-Path $OutDir "probe-samples-all.csv") -NoTypeInformation -Encoding UTF8

$agg = [ordered]@{}
foreach ($st in $stateSet) {
    $stResults = @($results | ForEach-Object { $_.states[$st] } | Where-Object { $_.samples_stable -gt 0 })
    if ($stResults.Count -eq 0) { continue }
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
        per_run_ws_bytes = @($stResults | ForEach-Object { $_.ws_bytes_median })
        per_run_pws_bytes = @($stResults | ForEach-Object { $_.pws_bytes_median })
        per_run_commit_bytes = @($stResults | ForEach-Object { $_.commit_bytes_median })
    }
}

$summary = [ordered]@{
    environment = $envInfo
    runs = $results
    aggregate_across_runs = $agg
}
$summary | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $OutDir "probe-summary.json") -Encoding UTF8

Write-Host ""
Write-Host "=== Aggregate (median across runs) ==="
foreach ($st in $stateSet) {
    if (-not $agg.Contains($st)) { continue }
    $a = $agg[$st]
    Write-Host ("State {0}: WS={1:N1} MiB  PWS={2:N1} MiB  Commit={3:N1} MiB  Threads={4:N0}  Handles={5:N0}  staticCPU={6:N3} ms / 5 s  runs={7}" -f `
        $st, ($a.ws_bytes_median / 1MB), ($a.pws_bytes_median / 1MB), ($a.commit_bytes_median / 1MB), `
        $a.threads_median, $a.handles_median, $a.static_cpu_ms_per_5s_median, $a.runs)
}
Write-Host "Artifacts written to $OutDir"
