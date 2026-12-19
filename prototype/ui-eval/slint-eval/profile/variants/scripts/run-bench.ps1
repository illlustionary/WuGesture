#requires -Version 5.1
<#
Runs `--scroll-bench --bench-ms <BenchMs>` N times with a fixed SLINT_BACKEND,
saves stdout/stderr per run, enforces an 80 s wall-clock timeout per run and
verifies that no target process is left behind.

It also records process CPU time while the bench is active: once the
"SCROLL_BENCH active t_ms=" line shows up in the run log it snapshots
Process.TotalProcessorTime, waits BenchMs, snapshots again and reports the delta
("cpu_ms_in_bench"). For renderers without a RenderingNotifier (software), the
exe prints no render_ms_* values; the CPU delta + timer_hz remain available.

Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\run-bench.ps1 `
      -Exe ..\data\exe-femtovg-default.exe -Backend winit-femtovg -Runs 3 `
      -OutDir ..\data\w5-femtovg\scroll
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [string]$Backend = "winit-femtovg",
    [Parameter(Mandatory=$true)][string]$OutDir,
    [int]$Runs = 3,
    [int]$BenchMs = 6000,
    [int]$TimeoutMs = 80000,
    [string[]]$ExtraArgs = @(),
    [switch]$NoTopMost
)
$ErrorActionPreference = "Stop"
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

$prevBackend = $env:SLINT_BACKEND
if ($Backend) { $env:SLINT_BACKEND = $Backend }
try {
    for ($i = 1; $i -le $Runs; $i++) {
        $out = Join-Path $OutDir ("scroll-bench-run{0}.log" -f $i)
        $err = Join-Path $OutDir ("scroll-bench-run{0}.stderr.log" -f $i)
        $a = @("--scroll-bench", "--bench-ms", "$BenchMs") + $ExtraArgs
        $p = Start-Process -FilePath $Exe -ArgumentList $a -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $frontSet = $false
        $frontTries = 0
        if ($NoTopMost) { $frontSet = "skipped" }
        while (-not $NoTopMost -and -not $p.HasExited -and -not $frontSet -and $frontTries -lt 40) {
            $frontSet = Set-WindowTopMost $p.Id "WuGesture Slint Eval"
            $frontTries++
            if (-not $frontSet) { Start-Sleep -Milliseconds 100 }
        }
        $activeDetectedMs = $null
        $cpuAtActive = $null
        $cpuAtEnd = $null
        $cpuSpanMs = $null
        while (-not $p.HasExited) {
            if ($sw.Elapsed.TotalMilliseconds -lt $TimeoutMs) {
                $p.Refresh()
                if (-not $p.HasExited) {
                    $now = $sw.Elapsed.TotalMilliseconds
                    if ($null -eq $activeDetectedMs) {
                        $txt = Read-SharedText $out
                        if ($txt -match "(?m)^SCROLL_BENCH active t_ms=\d+") {
                            $activeDetectedMs = $now
                            $cpuAtActive = [double]$p.TotalProcessorTime.TotalMilliseconds
                        }
                    } elseif ($null -eq $cpuAtEnd -and ($now - $activeDetectedMs) -ge $BenchMs) {
                        $cpuAtEnd = [double]$p.TotalProcessorTime.TotalMilliseconds
                        $cpuSpanMs = $now - $activeDetectedMs
                    }
                }
            } else {
                try { $p.Kill() } catch { }
                throw "scroll-bench run $i timed out after $TimeoutMs ms"
            }
            Start-Sleep -Milliseconds 40
        }
        $sw.Stop()
        $p.Refresh()
        $exit = $p.ExitCode
        try { $p.Dispose() } catch { }
        $res = Select-String -LiteralPath $out -Pattern "^SCROLL_BENCH result" -ErrorAction SilentlyContinue | Select-Object -Last 1
        $cpuNote = ""
        if ($null -ne $cpuAtActive -and $null -ne $cpuAtEnd -and $cpuSpanMs -gt 0) {
            $cpuNote = (" cpu_ms_in_bench={0:N1} bench_span_ms={1:N0} cpu_pct_one_core={2:N1}" -f ($cpuAtEnd - $cpuAtActive), $cpuSpanMs, ((($cpuAtEnd - $cpuAtActive) / $cpuSpanMs) * 100.0))
        }
        if ($cpuNote.Trim().Length -gt 0) { Set-Content -LiteralPath ($out + ".external_cpu.txt") -Value ("EXTERNAL_CPU" + $cpuNote) -Encoding UTF8 }
        if ($res) { Write-Host ("Run {0}: exit={1} topmost={2} {3}{4}" -f $i, $exit, $frontSet, $res.Line, $cpuNote) }
        else { Write-Host ("Run {0}: exit={1} NO RESULT LINE{2}" -f $i, $exit, $cpuNote); Get-Content -LiteralPath $out -Tail 20 }
        Start-Sleep -Milliseconds 400
        $left = @(Get-Process -Name $procName -ErrorAction SilentlyContinue)
        if ($left.Count -gt 0) {
            $ids = (($left | ForEach-Object { $_.Id }) -join ",")
            Write-Host ("WARNING leftover $procName processes: " + $ids)
            $left | ForEach-Object { try { $_.Kill() } catch { } }
        }
    }
} finally {
    if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
}
Write-Host "Scroll bench logs written to $OutDir"
