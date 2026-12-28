using System.ComponentModel;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

internal sealed partial class MainForm : Form
{
    /// <summary>
    /// 确保 WebView2 就绪。需要重建时窗口保持隐藏，屏幕上只有启动动画；返回值是还在播放的动画窗口，
    /// 调用方显示主窗口之后用它收尾。挂起的宿主恢复是毫秒级的，直接返回 <c>null</c>。
    /// </summary>
    private async Task<BootSplashForm?> EnsureWebViewAsync(BootSplashForm? splash = null)
    {
        if (webViewHost.IsReady)
        {
            await webViewHost.EnsureAsync();
            return null;
        }

        // 重建 WebView2 的这段时间窗口里什么都没有：窗口先不显示，用启动动画代替。
        splash ??= ShowBootSplash();
        var readyCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        webUiReadyCompletion = readyCompletion;
        try
        {
            await webViewHost.EnsureAsync();
            if (webViewHost.IsReady && CanUseUi())
            {
                await WaitForWebUiReadyAsync(readyCompletion);
            }
        }
        finally
        {
            if (ReferenceEquals(webUiReadyCompletion, readyCompletion))
            {
                webUiReadyCompletion = null;
            }
        }

        return splash;
    }

    /// <summary>把主窗口显示出来（动画窗口此时仍盖在上面），任务是恢复最小化的窗口并激活到前台。</summary>
    private void RevealConfigurationWindow()
    {
        if (!CanUseUi())
        {
            return;
        }

        // 只有真正显示过配置窗口的实例才允许在退出/隐藏时写回窗口状态；提权交接、启动失败等
        // 从未显示过窗口的进程保持上一次真实退出保存的位置与最大化状态。
        hasRevealedConfigurationWindow = true;

        // 普通启动在页面就绪前拦截了首次 Show()，这里放行，之后托盘恢复/单实例唤醒照常显示窗口。
        startupShowAllowed = true;

        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized || NativeMethods.IsIconic(Handle))
        {
            RestoreAndActivateWindow();
        }

        // 已保存的最大化只在首次真正显示窗口时应用一次。隐藏启动时窗口仍处于最小化/隐藏状态，
        // 必须等 Show()/还原允许显示之后再设置 WindowState，否则会把窗口提前显示出来或破坏托盘隐藏。
        var alreadyMaximized = WindowState == FormWindowState.Maximized || NativeMethods.IsZoomed(Handle);
        if (StartupWindowPolicy.ShouldMaximizeOnFirstReveal(startupMaximizedPending, alreadyMaximized))
        {
            WindowState = FormWindowState.Maximized;
        }

        startupMaximizedPending = false;

        // Show()/还原只是让窗口可见，DWM 可能在第一次 WM_PAINT 之前就合成一帧还没画好的表面，
        // 标题栏会先白闪一下。这里在窗口真正可见后立刻同步画一次，让第一帧就是主题色。
        InvalidateTitleBar();
        Update();
        BringWindowToFront();
    }

    /// <summary>启动动画播完入场后淡出；调用方在显示窗口之后再等它，界面就已经画在动画下面了。</summary>
    private static async Task FinishBootSplashAsync(BootSplashForm? splash)
    {
        if (splash is null || splash.IsDisposed)
        {
            return;
        }

        await splash.IntroCompleted;
        if (splash.IsDisposed)
        {
            return;
        }

        // 窗口刚显示时内容区可能还要一帧才画出来，留一点余量再淡出。
        await Task.Delay(BootSplashRevealSettleDelay);
        if (splash.IsDisposed)
        {
            return;
        }

        splash.BeginDismiss();
        await splash.ClosedCompleted;
    }

    /// <summary>不关心动画何时收尾的路径（冷启动）用这个，避免阻塞后面启动手势服务。</summary>
    private void FinishBootSplashInBackground(BootSplashForm? splash)
    {
        if (splash is null)
        {
            return;
        }

        _ = FinishBootSplashAsync(splash).ContinueWith(
            task =>
            {
                if (task.Exception is { } exception)
                {
                    AppLogger.Warning(
                        "MainForm",
                        "boot-splash-dismiss-failed",
                        "Unable to finish the startup animation.",
                        exception.GetBaseException());
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    /// <summary>等页面自己上报 <c>ui-ready</c>，超时后无论结果如何都让启动动画正常收尾。</summary>
    private static async Task WaitForWebUiReadyAsync(TaskCompletionSource completion)
    {
        var startedAt = Environment.TickCount64;
        try
        {
            // WaitAsync 会在等待方完成时取消内部计时器，避免 WhenAny + Task.Delay 留下多余计时器。
            await completion.Task.WaitAsync(WebUiReadyTimeout);
        }
        catch (TimeoutException)
        {
            AppLogger.Warning(
                "MainForm",
                "ui-ready-timeout",
                $"The configuration UI did not report readiness within {WebUiReadyTimeout.TotalSeconds:0} s; finishing the startup animation anyway.");
            return;
        }
        catch (OperationCanceledException)
        {
            AppLogger.Warning(
                "MainForm",
                "ui-ready-canceled",
                "The wait for the configuration UI readiness was canceled; finishing the startup animation anyway.");
            return;
        }

        var elapsed = Environment.TickCount64 - startedAt;
        AppLogger.Information(
            "MainForm",
            "ui-ready",
            $"The configuration UI reported that it is ready after {elapsed} ms.");
    }

    private BootSplashForm? ShowBootSplash()
    {
        if (bootSplashForm is { IsDisposed: false } || isClosing || !CanUseUi())
        {
            return bootSplashForm is { IsDisposed: false } ? bootSplashForm : null;
        }

        try
        {
            var splash = new BootSplashForm(this);
            try
            {
                // 不挂 Owner：动画期间主窗口是隐藏的，挂上去会跟着一起看不见。
                splash.Show();
            }
            catch
            {
                splash.Dispose();
                throw;
            }

            splash.FormClosed += (_, _) =>
            {
                if (ReferenceEquals(bootSplashForm, splash))
                {
                    bootSplashForm = null;
                }
            };
            bootSplashForm = splash;
            AppLogger.Information(
                "MainForm",
                "boot-splash-shown",
                "Showing the startup animation while the WebView2 configuration host is rebuilt.");
            return splash;
        }
        catch (Exception exception)
        {
            bootSplashForm = null;
            AppLogger.Warning("MainForm", "boot-splash-failed", "Unable to show the startup animation.", exception);
            return null;
        }
    }

    private void CloseBootSplashImmediately()
    {
        var splash = bootSplashForm;
        bootSplashForm = null;
        splash?.CloseImmediately();
    }

    private void DisposeWebView()
    {
        hasWebUiLoaded = false;
        webUiReadyCompletion?.TrySetCanceled();
        CloseBootSplashImmediately();
        webViewHost.Dispose();
    }
}
