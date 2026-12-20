using System.Runtime.InteropServices;
using Microsoft.Win32;
using WuGesture.App.GestureEngine;

namespace WuGesture.App;

public sealed partial class MainForm
{
    private const int SwHide = 0;
    private const int SwShow = 5;
    private const int SwMinimize = 6;
    private const int SwRestore = 9;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBarMetrics();
        if (loadedConfig is not null)
        {
            windowAppearance.Apply(loadedConfig.Config.UiSettings.Appearance);
        }
    }

    /// <summary>
    /// Keeps the startup window hidden until the configuration UI is ready. Application.Run normally makes
    /// the form visible (and DWM composites a blank frame) before WebView2 has painted anything; swallowing
    /// that first show request and starting initialization while still hidden lets startup reuse the same
    /// "reveal after ui-ready" path as restoring from the tray. Background startup is unchanged.
    /// </summary>
    protected override void SetVisibleCore(bool value)
    {
        if (value && StartupWindowPolicy.ShouldSuppressShow(waitForWebUiBeforeReveal, startupShowAllowed))
        {
            if (!IsHandleCreated)
            {
                CreateHandle();
            }

            base.SetVisibleCore(false);
            BeginInvokeSafe(StartInitialization);
            return;
        }

        base.SetVisibleCore(value);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyTitleBarMetrics();
        ApplyMinimumWindowSize(e.DeviceDpiNew);
        // The full-screen overlay caches the virtual-screen rectangle and a DIB sized to it, so a scale change
        // leaves it stretched even though the per-monitor metrics above are already up to date.
        ScheduleOverlayRecovery("dpi-changed");
    }


    private void OnSystemUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        var uiSettings = loadedConfig?.Config.UiSettings;
        if (uiSettings?.Appearance.Theme != GestureConfigContract.AppearanceThemes.System)
        {
            return;
        }

        BeginInvokeSafe(() =>
        {
            windowAppearance.Apply(uiSettings.Appearance);
            mouseTrailForm?.ApplyOverlayAppearance(uiSettings.Appearance);
        });
    }

    internal void MinimizeWindow()
    {
        NativeMethods.ShowWindow(Handle, SwMinimize);
    }

    /// <summary>
    /// Hides the window even when WinForms already believes it is invisible.
    /// </summary>
    /// <remarks>
    /// The shell can show a hidden window with a native <c>ShowWindow</c> call without going through the
    /// WinForms visibility setter. <see cref="Control.Hide"/> is then a no-op because the managed state is
    /// still false, so the native visibility has to be cleared explicitly.
    /// </remarks>
    private void ForceHideWindow()
    {
        Hide();
        if (IsHandleCreated)
        {
            NativeMethods.ShowWindow(Handle, SwHide);
        }
    }

    private void BringWindowToFront(bool attachToForegroundInputFirst = false)
    {
        if (!IsHandleCreated)
        {
            return;
        }

        if (attachToForegroundInputFirst)
        {
            BringWindowToFrontWithAttachedInput();
            return;
        }

        RestoreAndActivateWindow();
        if (NativeMethods.GetForegroundWindow() != Handle)
        {
            BringWindowToFrontWithAttachedInput();
        }
    }

    private void BringWindowToFrontWithAttachedInput()
    {
        var foregroundWindow = NativeMethods.GetForegroundWindow();
        var currentThreadId = GetCurrentThreadId();
        var foregroundThreadId = foregroundWindow == IntPtr.Zero
            ? 0
            : NativeMethods.GetWindowThreadProcessId(foregroundWindow, out _);
        var isInputAttached = foregroundThreadId != 0 &&
            foregroundThreadId != currentThreadId &&
            AttachThreadInput(currentThreadId, foregroundThreadId, true);

        try
        {
            if (isInputAttached)
            {
                RestoreAndActivateWindow(bringToTop: true);
            }
            else
            {
                RestoreAndActivateWindow();
            }
        }
        finally
        {
            if (isInputAttached)
            {
                AttachThreadInput(currentThreadId, foregroundThreadId, false);
            }
        }
    }

    private void RestoreAndActivateWindow(bool bringToTop = false)
    {
        if (NativeMethods.IsIconic(Handle))
        {
            NativeMethods.ShowWindow(Handle, SwRestore);
        }
        else
        {
            NativeMethods.ShowWindow(Handle, SwShow);
        }

        if (bringToTop)
        {
            BringWindowToTop(Handle);
        }

        NativeMethods.SetForegroundWindow(Handle);
        Activate();
        Focus();
    }

    private void ApplyInitialWindowState(int dpi)
    {
        if (windowStateStore.TryLoad(dpi, out var bounds, out var maximized))
        {
            Bounds = bounds;
            startupMaximizedPending = maximized;
            return;
        }

        Bounds = WindowStateStore.GetDefaultBounds(dpi, WindowStateStore.GetPrimaryWorkingArea());
    }

    private void ApplyMinimumWindowSize(int dpi)
    {
        var workingArea = IsHandleCreated
            ? Screen.FromControl(this)?.WorkingArea ?? WindowStateStore.GetPrimaryWorkingArea()
            : WindowStateStore.GetPrimaryWorkingArea();
        MinimumSize = WindowStateStore.GetMinimumSize(dpi, workingArea);
    }

    private int GetInitialDpi()
    {
        if (IsHandleCreated && DeviceDpi > 0)
        {
            return DeviceDpi;
        }

        var dpi = GetDpiForSystem();
        return dpi > 0 ? dpi : 96;
    }

    private void SaveWindowState()
    {
        if (!WindowStateStore.ShouldPersistOnClose(hasRevealedConfigurationWindow, WindowState))
        {
            return;
        }

        windowStateStore.Save(WindowState, Bounds, RestoreBounds);
    }

    [DllImport("user32.dll")]
    private static extern int GetDpiForSystem();

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);
}
