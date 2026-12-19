#requires -Version 5.1
<#
Starts an exe, brings its "WuGesture Slint Eval" window to the top (HWND_TOPMOST),
waits, then grabs the window rectangle from the screen to a PNG and terminates
the process. Diagnostic helper for verifying that a renderer actually paints
when other desktop windows may be covering it.
#>
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [Parameter(Mandatory=$true)][string]$OutPng,
    [int]$DelayMs = 1800,
    [string]$Backend = "",
    [string[]]$ExtraArgs = @()
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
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
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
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
}
"@
}
$prevBackend = $env:SLINT_BACKEND
if ($Backend) { $env:SLINT_BACKEND = $Backend }
if ($ExtraArgs.Count -gt 0) { $p = Start-Process -FilePath $Exe -ArgumentList $ExtraArgs -PassThru } else { $p = Start-Process -FilePath $Exe -PassThru }
try {
    Start-Sleep -Milliseconds $DelayMs
    $h = [WuWinFront]::FindByPid([uint32]$p.Id, "WuGesture Slint Eval")
    if ($h -eq [IntPtr]::Zero) { throw "window not found for pid $($p.Id)" }
    [WuWinFront]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x43) | Out-Null
    Start-Sleep -Milliseconds 700
    $r = New-Object WuWinFront+RECT
    [WuWinFront]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left
    $hh = $r.Bottom - $r.Top
    $fg = [WuWinFront]::GetForegroundWindow()
    Write-Host "pid=$($p.Id) hwnd=0x$($h.ToInt64().ToString('X')) rect=$($r.Left),$($r.Top),${w}x${hh} foreground=0x$($fg.ToInt64().ToString('X')) fg_is_ours=$($fg -eq $h)"
    $bmp = New-Object System.Drawing.Bitmap $w, $hh
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size $w, $hh))
    $bmp.Save($OutPng, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "saved $OutPng"
} finally {
    if (-not $p.HasExited) { try { $p.Kill() } catch { } }
    Start-Sleep -Milliseconds 200
    if ($null -eq $prevBackend) { $env:SLINT_BACKEND = $null } else { $env:SLINT_BACKEND = $prevBackend }
}
