#requires -Version 5.1
<#
External memory probe for the Milestone 0.1 core prototype.

Run from a separate PowerShell process while the target runs. It launches the target as a
child with redirected stdout, aligns on the target's own markers, and samples memory from
outside the target process:

  * Working Set            = Get-Process .WorkingSet64
  * Private Working Set    = Win32_PerfRawData_PerfProc_Process .WorkingSetPrivate
  * Private Bytes (Commit) = Get-Process .PrivateMemorySize64
  * Handles / Threads      = Get-Process .HandleCount / .Threads.Count
  * WMI WorkingSet / PrivateBytes / HandleCount / ThreadCount are also logged as cross-checks.

Targets:
  selftest : waits for STATE_A (background idle, 8 s hold) and STATE_B (active overlay, 8 s hold)
  baseline : console-shell.exe 8000 (minimal Rust console program)
#>
param(
    [ValidateSet('selftest', 'baseline')]
    [string]$Target = 'selftest',
    [string]$Exe = '',
    [string]$OutDir = (Join-Path $PSScriptRoot 'evidence'),
    [string]$Tag = '',
    [double]$SettleSec = 0.7,
    [double]$SampleSec = 6.0,
    [double]$IntervalSec = 0.25
)

$ErrorActionPreference = 'Stop'

function Read-SharedText {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    $fs = $null
    $sr = $null
    try {
        $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        $sr = New-Object System.IO.StreamReader($fs)
        return $sr.ReadToEnd()
    }
    catch {
        return ''
    }
    finally {
        if ($null -ne $sr) { $sr.Dispose() }
        if ($null -ne $fs) { $fs.Close() }
    }
}

function Wait-LogPattern {
    param(
        [string]$Pattern,
        [double]$TimeoutSec,
        [System.Diagnostics.Process]$Proc,
        [string]$LogPath,
        [string]$Label
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSec) {
        $text = Read-SharedText -Path $LogPath
        if ($text -match $Pattern) { return $text }
        if ($Proc.HasExited) {
            throw "target exited (code $($Proc.ExitCode)) before emitting ${Label}; log: $(Read-SharedText -Path $LogPath)"
        }
        Start-Sleep -Milliseconds 40
    }
    throw "timeout (${TimeoutSec}s) waiting for ${Label}; log so far: $(Read-SharedText -Path $LogPath)"
}

function Get-OneMemorySample {
    param([int]$TargetPid)
    $p = Get-Process -Id $TargetPid -ErrorAction Stop
    $wmi = Get-CimInstance -ClassName Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$TargetPid" -ErrorAction Stop | Select-Object -First 1
    if ($null -eq $wmi) { throw "no Win32_PerfRawData_PerfProc_Process instance for pid $TargetPid" }
    [pscustomobject]@{
        working_set_mb      = [math]::Round($p.WorkingSet64 / 1MB, 3)
        private_ws_mb       = [math]::Round([double]$wmi.WorkingSetPrivate / 1MB, 3)
        private_bytes_mb    = [math]::Round($p.PrivateMemorySize64 / 1MB, 3)
        handles             = [int]$p.HandleCount
        threads             = [int]$p.Threads.Count
        wmi_working_set_mb  = [math]::Round([double]$wmi.WorkingSet / 1MB, 3)
        wmi_private_bytes_mb = [math]::Round([double]$wmi.PrivateBytes / 1MB, 3)
        wmi_handles         = [int]$wmi.HandleCount
        wmi_threads         = [int]$wmi.ThreadCount
        elapsed_ms          = 0.0
    }
}

function Measure-SampleWindow {
    param(
        [int]$TargetPid,
        [double]$Settle,
        [double]$Duration,
        [double]$Interval
    )
    Start-Sleep -Milliseconds ([int]($Settle * 1000))
    $samples = New-Object System.Collections.ArrayList
    $window = [System.Diagnostics.Stopwatch]::StartNew()
    $nextTick = 0.0
    while ($window.Elapsed.TotalSeconds -lt $Duration) {
        $s = Get-OneMemorySample -TargetPid $TargetPid
        $s.elapsed_ms = [math]::Round($window.Elapsed.TotalMilliseconds, 1)
        [void]$samples.Add($s)
        $nextTick += $Interval
        $remain = $nextTick - $window.Elapsed.TotalSeconds
        if ($remain -gt 0) { Start-Sleep -Milliseconds ([int]($remain * 1000)) }
    }
    return $samples
}

function Get-Median {
    param([double[]]$Values)
    $sorted = @($Values | Sort-Object)
    $n = $sorted.Count
    if ($n -eq 0) { return 0.0 }
    if ($n % 2 -eq 1) { return [double]$sorted[[int][math]::Floor($n / 2)] }
    return ([double]$sorted[$n / 2 - 1] + [double]$sorted[$n / 2]) / 2.0
}

function Get-Summary {
    param($Samples)
    $fields = @(
        'working_set_mb', 'private_ws_mb', 'private_bytes_mb', 'handles', 'threads',
        'wmi_working_set_mb', 'wmi_private_bytes_mb', 'wmi_handles', 'wmi_threads'
    )
    $res = [ordered]@{ sample_count = $Samples.Count }
    foreach ($f in $fields) {
        $vals = [double[]]@($Samples | ForEach-Object { [double]$_.$f })
        $sorted = @($vals | Sort-Object)
        $res[$f] = [ordered]@{
            median = [math]::Round((Get-Median -Values $vals), 2)
            min    = [math]::Round([double]$sorted[0], 2)
            max    = [math]::Round([double]$sorted[$sorted.Count - 1], 2)
        }
    }
    return $res
}

function Wait-ProcessExit {
    param([System.Diagnostics.Process]$Proc, [double]$TimeoutSec)
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not $Proc.HasExited) {
        if ($sw.Elapsed.TotalSeconds -ge $TimeoutSec) { return $false }
        Start-Sleep -Milliseconds 50
    }
    $Proc.WaitForExit()
    return $true
}

function Format-SummaryLine {
    param([string]$Label, $Summary)
    $ws = $Summary.working_set_mb
    $pws = $Summary.private_ws_mb
    $pb = $Summary.private_bytes_mb
    return ("{0}: n={1} | WorkingSet median={2} MB (min {3}, max {4}) | PrivateWS median={5} MB (min {6}, max {7}) | PrivateBytes median={8} MB (min {9}, max {10}) | handles median={11} | threads median={12}" -f `
        $Label, $Summary.sample_count, $ws.median, $ws.min, $ws.max, $pws.median, $pws.min, $pws.max, $pb.median, $pb.min, $pb.max, $Summary.handles.median, $Summary.threads.median)
}

if (-not $Exe) {
    if ($Target -eq 'selftest') {
        $Exe = Join-Path $PSScriptRoot 'target\release\wu-gesture-core-proto.exe'
    }
    else {
        $Exe = Join-Path $PSScriptRoot 'target\release\console-shell.exe'
    }
}
if (-not (Test-Path -LiteralPath $Exe)) { throw "executable not found: $Exe" }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }
if (-not $Tag) {
    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $Tag = "${Target}_${stamp}"
}

$stdoutPath = Join-Path $OutDir "$Tag.stdout.log"
$stderrPath = Join-Path $OutDir "$Tag.stderr.log"
$csvPath = Join-Path $OutDir "$Tag.samples.csv"
$jsonPath = Join-Path $OutDir "$Tag.summary.json"
foreach ($p in @($stdoutPath, $stderrPath, $csvPath, $jsonPath)) {
    if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
}

# Warm up the perf WMI provider using this PowerShell process (not sampled).
$null = Get-CimInstance -ClassName Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$PID" -ErrorAction SilentlyContinue

$proc = $null
$summary = $null
try {
    if ($Target -eq 'selftest') {
        $proc = Start-Process -FilePath $Exe -ArgumentList @('--self-test') -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath -PassThru -WindowStyle Hidden
    }
    else {
        $proc = Start-Process -FilePath $Exe -ArgumentList @('8000') -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath -PassThru -WindowStyle Hidden
    }
    # Touch .Handle before exit so Windows PowerShell 5.1 keeps the process handle
    # open and populates .ExitCode after the child terminates.
    $null = $proc.Handle
    $targetPid = $proc.Id
    Write-Host "[probe] target=$Target pid=$targetPid exe=$Exe"

    if ($Target -eq 'selftest') {
        [void](Wait-LogPattern -Pattern '(?m)^STATE_A[ \t]*\r?$' -TimeoutSec 20 -Proc $proc -LogPath $stdoutPath -Label 'STATE_A')
        $samplesA = Measure-SampleWindow -TargetPid $targetPid -Settle $SettleSec -Duration $SampleSec -Interval $IntervalSec

        [void](Wait-LogPattern -Pattern '(?m)^STATE_B[ \t]*\r?$' -TimeoutSec 45 -Proc $proc -LogPath $stdoutPath -Label 'STATE_B')
        $samplesB = Measure-SampleWindow -TargetPid $targetPid -Settle $SettleSec -Duration $SampleSec -Interval $IntervalSec

        if (-not (Wait-ProcessExit -Proc $proc -TimeoutSec 30)) {
            throw "target did not exit within 30 s after STATE_B sampling"
        }
        $exitCode = $proc.ExitCode
        if ($exitCode -ne 0) { throw "target exited with code $exitCode" }
        $logText = Read-SharedText -Path $stdoutPath

        $all = New-Object System.Collections.ArrayList
        foreach ($s in $samplesA) {
            $s | Add-Member -NotePropertyName state -NotePropertyValue 'STATE_A'
            [void]$all.Add($s)
        }
        foreach ($s in $samplesB) {
            $s | Add-Member -NotePropertyName state -NotePropertyValue 'STATE_B'
            [void]$all.Add($s)
        }
        $all | Export-Csv -LiteralPath $csvPath -NoTypeInformation -Encoding UTF8

        $summary = [ordered]@{
            target          = 'selftest'
            tag             = $Tag
            exe             = $Exe
            pid             = $targetPid
            started_at      = (Get-Date).ToString('o')
            settle_sec      = $SettleSec
            sample_sec      = $SampleSec
            interval_sec    = $IntervalSec
            exit_code       = $exitCode
            stdout_log      = $stdoutPath
            stderr_log      = $stderrPath
            samples_csv     = $csvPath
            checks          = [ordered]@{
                self_test_pass   = [bool]($logText -match 'SELF-TEST PASS')
                self_test_done   = [bool]($logText -match 'SELF-TEST DONE')
                gesture_ok       = [bool]($logText -match 'GESTURE_1: R -> D -> UL' -and $logText -match 'GESTURE_2: R -> D -> UL')
                state_a_zero_frames = [bool]($logText -match 'FRAMES_IDLE_STATE_A=0')
                final_idle_zero_frames = [bool]($logText -match 'FRAMES_FINAL_IDLE=0')
                style_checks_pass = [bool]($logText -match 'OVERLAY_STYLE_CHECKS=\d+/\d+ \(PASS\)')
                foreground_ok    = [bool]($logText -match 'FOREGROUND_CHECKS=\d+/\d+ preserved')
            }
            state_a         = Get-Summary -Samples $samplesA
            state_b         = Get-Summary -Samples $samplesB
        }
    }
    else {
        [void](Wait-LogPattern -Pattern 'CONSOLE_SHELL_READY pid=(\d+)' -TimeoutSec 10 -Proc $proc -LogPath $stdoutPath -Label 'CONSOLE_SHELL_READY')
        $samples = Measure-SampleWindow -TargetPid $targetPid -Settle $SettleSec -Duration $SampleSec -Interval $IntervalSec
        if (-not (Wait-ProcessExit -Proc $proc -TimeoutSec 15)) {
            throw "console-shell did not exit within 15 s after sampling"
        }
        $exitCode = $proc.ExitCode
        if ($exitCode -ne 0) { throw "target exited with code $exitCode" }
        $samples | Export-Csv -LiteralPath $csvPath -NoTypeInformation -Encoding UTF8
        $summary = [ordered]@{
            target       = 'baseline'
            tag          = $Tag
            exe          = $Exe
            pid          = $targetPid
            started_at   = (Get-Date).ToString('o')
            settle_sec   = $SettleSec
            sample_sec   = $SampleSec
            interval_sec = $IntervalSec
            exit_code    = $exitCode
            stdout_log   = $stdoutPath
            stderr_log   = $stderrPath
            samples_csv  = $csvPath
            state         = Get-Summary -Samples $samples
        }
    }

    $summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $jsonPath -Encoding UTF8

    if ($Target -eq 'selftest') {
        Write-Host (Format-SummaryLine -Label 'STATE_A (background idle)' -Summary $summary.state_a)
        Write-Host (Format-SummaryLine -Label 'STATE_B (active overlay)' -Summary $summary.state_b)
        Write-Host ("[probe] exit_code={0} checks={1}" -f $summary.exit_code, (($summary.checks.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' '))
    }
    else {
        Write-Host (Format-SummaryLine -Label 'BASELINE (console-shell)' -Summary $summary.state)
        Write-Host ("[probe] exit_code={0}" -f $summary.exit_code)
    }
    Write-Host ("[probe] evidence: {0} ; {1} ; {2}" -f $stdoutPath, $csvPath, $jsonPath)
}
finally {
    if ($null -ne $proc) {
        try {
            if (-not $proc.HasExited) {
                Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
            }
        }
        catch { }
    }
}
