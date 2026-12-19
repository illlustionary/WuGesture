#requires -Version 5.1
<#
Diagnostic: starts a variant exe interacetively, forces its window topmost, then
measures process CPU while idle and while forcing WM_PAINT via InvalidateRect at
~10 Hz for ~1.5 s. Used to check whether the active renderer repaints on demand.
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [string]$Backend = "",
    [int]$WarmupMs = 1500
)
$ErrorActionPreference = "Stop"
if (-not ("WuWinProbe" -as [type])) {
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WuWinProbe {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);
    [DllImport("user32.dll")] public static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);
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
}
"@
}
$prevBackend = $env:SLINT_BACKEND
if ($Backend) { $env:SLINT_BACKEND = $Backend }
$p = Start-Process -FilePath $Exe -PassThru
try {
    Start-Sleep -Milliseconds $WarmupMs
    $h = [WuWinProbe]::FindByPid([uint32]$p.Id, "WuGesture Slint Eval")
    if ($h -eq [IntPtr]::Zero) { throw "window not found" }
    [WuWinProbe]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x43) | Out-Null
    Start-Sleep -Milliseconds 500
    $p.Refresh(); $c0 = $p.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Milliseconds 1500
    $p.Refresh(); $c1 = $p.TotalProcessorTime.TotalMilliseconds
    $invalCount = 0
    for ($i = 0; $i -lt 15; $i++) {
        [WuWinProbe]::InvalidateRect($h, [IntPtr]::Zero, $true) | Out-Null
        [WuWinProbe]::RedrawWindow($h, [IntPtr]::Zero, [IntPtr]::Zero, 0x0001 -bor 0x0100) | Out-Null
        $invalCount++
        Start-Sleep -Milliseconds 100
    }
    Start-Sleep -Milliseconds 200
    $p.Refresh(); $c2 = $p.TotalProcessorTime.TotalMilliseconds
    Write-Host ("{0} backend={1}: idle_cpu_ms_1.5s={2:N1} invalidate_x{3}_cpu_ms={4:N1} cpu_ms_per_invalidate={5:N2}" -f (Split-Path $Exe -Leaf), $Backend, ($c1 - $c0), $invalCount, ($c2 - $c1), (($c2 - $c1) / $invalCount))
} finally {
    if (-not $p.HasExited) { try { $p.Kill() } catch { } }
    Start-Sleep -Milliseconds 300
    if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
}
