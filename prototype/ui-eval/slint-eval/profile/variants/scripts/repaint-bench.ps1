#requires -Version 5.1
<#
Supplementary scroll-render cost probe for renderers where the host-driven
`request_redraw()` did not result in repaints (observed with the Slint 1.19.1
software renderer on Windows).

Starts `<Exe> --scroll-bench --bench-ms <BenchMs>`, brings the window topmost,
waits for the bench to become active, then forces a WM_PAINT on the list card
region every ~16 ms via InvalidateRect/RedrawWindow while sampling process CPU.
This makes the software renderer actually paint the scrolled ListView frames;
CPU delta / number of invalidations is the per-frame CPU cost (upper bound,
because the invalidated rectangle is the whole list card).

Usage:
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\repaint-bench.ps1 `
      -Exe ..\data\exe-software-default.exe -Backend winit-software `
      -OutLog ..\data\w5-software\scroll\forced-repaint-run1.log
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [string]$Backend = "",
    [Parameter(Mandatory=$true)][string]$OutLog,
    [int]$BenchMs = 6000,
    [int]$WarmupMs = 1300,
    [double]$IntervalMs = 16.7,
    [string]$ShotPng = ""
)
$ErrorActionPreference = "Stop"
if (-not ("WuWinBench" -as [type])) {
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WuWinBench {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);
    [DllImport("user32.dll")] public static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr FindByPid(uint pid, string title) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (wp == pid) {
                var sb = new StringBuilder(256); GetWindowText(h, sb, 256);
                if (sb.ToString() == title) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static IntPtr MakeRect(int l, int t, int r, int b) {
        RECT rc; rc.Left = l; rc.Top = t; rc.Right = r; rc.Bottom = b;
        IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(RECT)));
        Marshal.StructureToPtr(rc, p, false);
        return p;
    }
}
"@
}
$prevBackend = $env:SLINT_BACKEND
if ($Backend) { $env:SLINT_BACKEND = $Backend }
$lines = New-Object System.Collections.Generic.List[string]
$p = Start-Process -FilePath $Exe -ArgumentList @("--scroll-bench", "--bench-ms", "$BenchMs") -PassThru
try {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $h = [IntPtr]::Zero
    $deadline = $WarmupMs + 1500
    while ($h -eq [IntPtr]::Zero -and $sw.Elapsed.TotalMilliseconds -lt $deadline) {
        $h = [WuWinBench]::FindByPid([uint32]$p.Id, "WuGesture Slint Eval")
        if ($h -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 50 }
    }
    if ($h -eq [IntPtr]::Zero) { throw "window not found" }
    [WuWinBench]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x43) | Out-Null
    while ($sw.Elapsed.TotalMilliseconds -lt $WarmupMs) { Start-Sleep -Milliseconds 5 }

    $rc = New-Object WuWinBench+RECT
    [WuWinBench]::GetWindowRect($h, [ref]$rc) | Out-Null
    $W = $rc.Right - $rc.Left
    $H = $rc.Bottom - $rc.Top
    # Windows PowerShell is DPI-unaware; these logical-pixel rect values are in
    # the same coordinate space as GetWindowRect (1180x760 logical).
    $l = [int]($rc.Left + 0.34 * $W)
    $t = [int]($rc.Top + 0.20 * $H)
    $r = [int]($rc.Left + 0.97 * $W)
    $b = [int]($rc.Top + 0.95 * $H)
    $rectPtr = [WuWinBench]::MakeRect($l, $t, $r, $b)

    $p.Refresh(); $cpu0 = [double]$p.TotalProcessorTime.TotalMilliseconds
    $swBench = [System.Diagnostics.Stopwatch]::StartNew()
    $count = 0
    $nextTarget = 0.0
    while ($swBench.Elapsed.TotalMilliseconds -lt $BenchMs -and -not $p.HasExited) {
        if ($swBench.Elapsed.TotalMilliseconds -ge $nextTarget) {
            [WuWinBench]::InvalidateRect($h, $rectPtr, $true) | Out-Null
            [WuWinBench]::RedrawWindow($h, $rectPtr, [IntPtr]::Zero, 0x0001) | Out-Null
            $count++
            $nextTarget += $IntervalMs
        }
        Start-Sleep -Milliseconds 1
    }
    $p.Refresh(); $cpu1 = [double]$p.TotalProcessorTime.TotalMilliseconds
    $spanMs = $swBench.Elapsed.TotalMilliseconds
    if ($ShotPng -ne "") {
        Add-Type -AssemblyName System.Drawing
        $bmp = New-Object System.Drawing.Bitmap $W, $H
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($rc.Left, $rc.Top, 0, 0, (New-Object System.Drawing.Size $W, $H))
        $bmp.Save($ShotPng, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
    }
    [void][System.Runtime.InteropServices.Marshal]::FreeHGlobal($rectPtr)
    if (-not $p.HasExited) { [void]$p.WaitForExit(6000) }
    $line = ("FORCED_REPAINT_BENCH cursor_rect=({0},{1})-({2},{3}) invalidates={4} span_ms={5:N0} cpu_ms={6:N1} cpu_ms_per_invalidate={7:N2} cpu_pct_one_core={8:N1} exited={9}" -f `
        $l, $t, $r, $b, $count, $spanMs, ($cpu1 - $cpu0), (($cpu1 - $cpu0) / [math]::Max(1, $count)), ((($cpu1 - $cpu0) / $spanMs) * 100.0), $p.HasExited)
    Write-Host $line
    $lines.Add($line)
    foreach ($nf in @($OutLog, ($OutLog -replace "\.log$", ".stdout.log"), ($OutLog -replace "\.log$", ".stderr.log"))) {
        if (Test-Path -LiteralPath $nf) { Remove-Item -LiteralPath $nf -Force -ErrorAction SilentlyContinue }
    }
    $lines | Set-Content -LiteralPath $OutLog -Encoding UTF8
} finally {
    if (-not $p.HasExited) { try { $p.Kill() } catch { } }
    Start-Sleep -Milliseconds 300
    if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
}
