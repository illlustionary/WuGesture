#requires -Version 5.1
<#
T0.2-1 real wheel-scroll runner (non-activating, no topmost, no focus stealing).
Starts the test exe with a fixed SLINT_BACKEND, enforces a wall-clock timeout,
samples process memory/CPU around the in-process markers
(SCROLL_WIN tag=ready / SCROLL_TEST active_start / SCROLL_TEST active_end),
and verifies no leftover process. Does NOT use Add-Type, SetWindowPos or
any foreground/cursor API.

Usage:
  & scripts\run-scroll.ps1 -Exe results\exe-software.exe -Backend winit-software `
      -OutDir results\scroll-software -Runs 3
  & scripts\run-scroll.ps1 -Exe results\exe-femtovg.exe -Backend winit-femtovg `
      -OutDir results\demo-femtovg -Runs 1 -Mode demo -ScrollMs 2400 -Steps 160 -ShotDir results\shots-femtovg
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [Parameter(Mandatory=$true)][string]$Backend,
    [Parameter(Mandatory=$true)][string]$OutDir,
    [int]$Runs = 3,
    [ValidateSet("test","demo")][string]$Mode = "test",
    [int]$ScrollMs = 6000,
    [int]$Steps = 400,
    [int]$StepMs = 16,
    [int]$SettleMs = 400,
    [int]$WarmupMs = 100,
    [string]$ShotDir = "",
    [int]$TimeoutMs = 20000
)
$ErrorActionPreference = "Stop"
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

function Get-ProcSnap([System.Diagnostics.Process]$p) {
    $snap = [ordered]@{}
    try {
        $p.Refresh()
        if ($p.HasExited) { return $null }
        $snap.t_ms = [int]$script:sw.Elapsed.TotalMilliseconds
        $snap.ws_mib = [math]::Round($p.WorkingSet64 / 1048576.0, 2)
        $snap.private_mib = [math]::Round($p.PrivateMemorySize64 / 1048576.0, 2)
        $snap.commit_mib = [math]::Round($p.PagedMemorySize64 / 1048576.0, 2)
        $snap.cpu_ms = [math]::Round([double]$p.TotalProcessorTime.TotalMilliseconds, 1)
        $snap.threads = $p.Threads.Count
        $snap.handles = $p.HandleCount
        return $snap
    } catch { return $null }
}

function Get-PwsMib([System.Diagnostics.Process]$p) {
    try {
        $c = Get-Counter '\Process(*)\Working Set - Private' -MaxSamples 1 -ErrorAction Stop
        $s = $c.CounterSamples | Where-Object { $_.InstanceName -eq $p.ProcessName } | Select-Object -First 1
        if ($null -eq $s) { return $null }
        return [math]::Round([double]$s.CookedValue / 1048576.0, 2)
    } catch { return $null }
}

$prevBackend = $env:SLINT_BACKEND
$env:SLINT_BACKEND = $Backend
try {
    for ($i = 1; $i -le $Runs; $i++) {
        $log = Join-Path $OutDir ("run{0}.log" -f $i)
        $err = Join-Path $OutDir ("run{0}.stderr.log" -f $i)
        $metricsPath = Join-Path $OutDir ("external-metrics-run{0}.txt" -f $i)
        Remove-Item -LiteralPath $log, $err -Force -ErrorAction SilentlyContinue
        $a = @()
        if ($Mode -eq "demo") { $a += "--scroll-demo" } else { $a += "--scroll-test" }
        $a += @("--scroll-ms", "$ScrollMs", "--steps", "$Steps", "--step-ms", "$StepMs",
                "--settle-ms", "$SettleMs", "--warmup-ms", "$WarmupMs")
        if ($ShotDir -ne "") { $a += @("--shot-dir", $ShotDir) }
        $p = Start-Process -FilePath $Exe -ArgumentList $a -RedirectStandardOutput $log -RedirectStandardError $err -PassThru -NoNewWindow
        $script:sw = [System.Diagnostics.Stopwatch]::StartNew()
        $lines = New-Object System.Collections.Generic.List[string]
        $snapReady = $null; $snapStart = $null; $snapEnd = $null
        $pwsReady = $null; $pwsStart = $null; $pwsEnd = $null
        $midSamples = New-Object System.Collections.Generic.List[string]
        $pwsMid = New-Object System.Collections.Generic.List[string]
        $sawReady = $false; $sawStart = $false; $sawEnd = $false
        $activeStartMs = $null; $activeEndMs = $null
        $lastMidMs = -1000.0; $lastPwsMs = -1000.0
        $pwsMidDone = $false
        while (-not $p.HasExited) {
            if ($script:sw.Elapsed.TotalMilliseconds -ge $TimeoutMs) {
                try { $p.Kill() } catch { }
                $lines.Add("TIMEOUT after $TimeoutMs ms")
                break
            }
            $txt = Read-SharedText $log
            $nowMs = $script:sw.Elapsed.TotalMilliseconds
            if (-not $sawReady -and $txt -match "(?m)^SCROLL_WIN tag=ready ") {
                $sawReady = $true
                $snapReady = Get-ProcSnap $p
                $pwsReady = Get-PwsMib $p
                $lines.Add("MARK ready at " + [int]$nowMs)
            }
            if (-not $sawStart -and $txt -match "(?m)^SCROLL_TEST active_start ") {
                $sawStart = $true
                $activeStartMs = $nowMs
                $snapStart = Get-ProcSnap $p
                $pwsStart = Get-PwsMib $p
                $lines.Add("MARK active_start at " + [int]$nowMs)
            }
            if ($sawStart -and -not $sawEnd -and $txt -match "(?m)^SCROLL_TEST active_end ") {
                $sawEnd = $true
                $activeEndMs = $nowMs
                $snapEnd = Get-ProcSnap $p
                $lines.Add("MARK active_end at " + [int]$nowMs)
                $pwsEnd = Get-PwsMib $p
            }
            if ($sawStart -and -not $sawEnd -and ($nowMs - $lastMidMs) -ge 450) {
                $lastMidMs = $nowMs
                $ms = Get-ProcSnap $p
                if ($null -ne $ms) { $midSamples.Add(($ms | ConvertTo-Json -Compress)) }
            }
            # One private-working-set sample mid-scroll only (Get-Counter blocks the
            # polling loop for a few hundred ms; keep markers/fast snapshots responsive).
            if ($sawStart -and -not $sawEnd -and -not $pwsMidDone -and ($nowMs - $activeStartMs) -ge 2500) {
                $pwsMidDone = $true
                $pwsv = Get-PwsMib $p
                if ($null -ne $pwsv) {
                    $pwsMid.Add(([ordered]@{ t_ms = [int]$nowMs; pws_mib = $pwsv } | ConvertTo-Json -Compress))
                }
            }
            Start-Sleep -Milliseconds 25
        }
        $script:sw.Stop()
        try { [void]$p.WaitForExit(3000) } catch { }
        $p.Refresh()
        $exitCode = $null
        try { if ($p.HasExited) { $exitCode = $p.ExitCode } } catch { }
        $logTxt0 = Read-SharedText $log
        if ($null -eq $exitCode) {
            if ($logTxt0 -match "WATCHDOG_TIMEOUT") { $exitCode = 124 }
            elseif ($logTxt0 -match "(?m)^SCROLL_MODE event_loop_exit ") { $exitCode = "clean" }
        }
        try { $p.Dispose() } catch { }
        $obj = [ordered]@{
            run = $i
            backend = $Backend
            mode = $Mode
            exe = $Exe
            wall_ms = [int]$script:sw.Elapsed.TotalMilliseconds
            exit_code = $exitCode
            mark_ready = $snapReady
            mark_active_start = $snapStart
            mark_active_end = $snapEnd
            pws_mib_ready = $pwsReady
            pws_mib_active_start = $pwsStart
            pws_mib_active_end = $pwsEnd
            mid_samples = $midSamples
            pws_mid_samples = $pwsMid
            events = $lines
        }
        $obj | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $metricsPath -Encoding UTF8
        $logTxt = Read-SharedText $log
        $vis = ""
        if ($logTxt -match "(?m)^SCROLL_TEST exit t_ms=\d+ visible_ms=(\d+)") { $vis = " visible_ms=" + $Matches[1] }
        $res = ($logTxt -split "`n" | Where-Object { $_ -match "^SCROLL_TEST result " } | Select-Object -Last 1)
        Write-Host ("Run {0}: exit={1} wall_ms={2}{3}" -f $i, $exitCode, [int]$script:sw.Elapsed.TotalMilliseconds, $vis)
        if ($res) {
            $kv = @{}
            foreach ($tok in ($res.Trim() -split "\s+")) {
                $p2 = $tok -split "=", 2
                if ($p2.Count -eq 2) { $kv[$p2[0]] = $p2[1] }
            }
            Write-Host ("  steps={0} cpu_ms={1} cpu/step={2} content_hz={3} burst_hz={4} frames={5} render_mean={6} pulse_hz={7} content_y_end={8}" -f `
                $kv["steps_posted"], $kv["cpu_ms"], $kv["cpu_ms_per_step"], $kv["content_hz"], $kv["content_burst_hz"], $kv["frames_after"], $kv["render_ms_mean"], $kv["pulse_timer_hz"], $kv["content_y_end"])
        } else {
            Write-Host "  NO SCROLL_TEST result line"
        }
        Start-Sleep -Milliseconds 200
        $left = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
        if ($left.Count -gt 0) {
            $ids = (($left | ForEach-Object { $_.Id }) -join ",")
            Write-Host ("WARNING leftover $procName processes: $ids")
            $left | ForEach-Object { try { $_.Kill() } catch { } }
        }
        Start-Sleep -Milliseconds 250
    }
} finally {
    if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
}
Write-Host "Done: $OutDir"
