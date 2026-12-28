using WuGesture.App.GestureEngine;

namespace WuGesture.App;

static partial class Program
{
    /// <summary>
    /// A settings-only restart starts the new process before the old one finishes closing. Waiting for the
    /// old process id here guarantees the old instance has flushed its configuration and saved its window
    /// state before the new process runs the pending portable-mode migration or checks the single instance.
    /// </summary>
    private static void WaitForRestartHandoff(string[] args)
    {
        var index = Array.FindIndex(
            args,
            arg => string.Equals(arg, AppIdentity.RestartRelaunchArgument, StringComparison.OrdinalIgnoreCase));
        if (index < 0 ||
            index + 1 >= args.Length ||
            !int.TryParse(args[index + 1], out var processId) ||
            processId == Environment.ProcessId)
        {
            return;
        }

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            process.WaitForExit(15000);
        }
        catch (ArgumentException)
        {
            // The old instance already exited.
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Unable to open the old process handle; migration will surface a clear error if files are locked.
        }
    }

    private static void ReportPortableUpdateStash(PortableUpdateStashRecoveryResult? result)
    {
        if (result is null)
        {
            return;
        }

        ReportPortableStashItem(
            result.Outcome,
            result.DestinationPath,
            result.ErrorMessage,
            result.Exception,
            "portable settings file",
            "便携配置");
        if (result.Extensions is { } extensions)
        {
            ReportPortableStashItem(
                extensions.Outcome,
                extensions.DestinationPath,
                extensions.ErrorMessage,
                extensions.Exception,
                "portable extensions",
                "便携扩展");
        }
    }

    private static void ReportPortableStashItem(
        PortableUpdateStashRecoveryOutcome outcome,
        string destinationPath,
        string? errorMessage,
        Exception? exception,
        string entryName,
        string fallbackMessage)
    {
        switch (outcome)
        {
            case PortableUpdateStashRecoveryOutcome.None:
                return;
            case PortableUpdateStashRecoveryOutcome.Restored:
                AppLogger.Information(
                    "PortableUpdateStash",
                    "restored",
                    $"Restored the {entryName} from the update stash: {destinationPath}.");
                break;
            case PortableUpdateStashRecoveryOutcome.KeptExisting:
                AppLogger.Information(
                    "PortableUpdateStash",
                    "kept-existing",
                    $"Kept the existing {entryName} and cleared the update stash: {destinationPath}.");
                break;
            case PortableUpdateStashRecoveryOutcome.Failed:
                var message = errorMessage ?? $"无法从更新暂存恢复{fallbackMessage}。";
                AppLogger.Warning(
                    "PortableUpdateStash",
                    "recover-failed",
                    message,
                    exception);
                break;
        }
    }

    private static void ReportPortableStartup(PortableModeStartupResult? result)
    {
        if (result is not { HasPendingSwitch: true })
        {
            return;
        }

        if (result.Succeeded)
        {
            AppLogger.Information(
                "PortableMode",
                "switch-completed",
                $"Completed the pending portable-mode switch to '{result.Target}'. Portable: {AppPaths.IsPortable}; settings file: {AppPaths.GetSettingsFilePath()}.");
            return;
        }

        var message = result.ErrorMessage ?? "切换便携模式失败，已回滚到原来的数据位置。";
        AppLogger.Error(
            "PortableMode",
            "switch-failed",
            message,
            result.Exception ?? new InvalidOperationException(message));
        MessageBox.Show(
            message,
            $"{AppIdentity.DisplayName} - 便携模式",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private static void RegisterUnhandledExceptionLogging()
    {
        Application.ThreadException += (_, eventArgs) =>
            AppLogger.Error("Program", "ui-thread-unhandled-exception", "An unhandled exception reached the WinForms UI thread.", eventArgs.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
        {
            if (eventArgs.ExceptionObject is Exception exception)
            {
                AppLogger.Error("Program", "unhandled-exception", $"Unhandled exception. Terminating: {eventArgs.IsTerminating}.", exception);
            }
            else
            {
                AppLogger.Error("Program", "unhandled-non-exception", $"Unhandled non-exception object. Terminating: {eventArgs.IsTerminating}.", new InvalidOperationException(eventArgs.ExceptionObject?.ToString() ?? "null"));
            }

            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
        };
        TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
        {
            AppLogger.Error("Program", "unobserved-task-exception", "An unobserved task exception was raised.", eventArgs.Exception);
            eventArgs.SetObserved();
        };
    }

    private static bool EnsureWebView2RuntimeAvailable()
    {
        try
        {
            var runtimeVersion = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(null);
            AppLogger.Information(
                "Program",
                "webview2-runtime",
                $"The WebView2 Runtime is available. Version: {runtimeVersion}.");
            return true;
        }
        catch (Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException exception)
        {
            AppLogger.Warning("Program", "webview2-runtime-missing", "The WebView2 Runtime was not found.", exception);
        }
        catch (DllNotFoundException exception)
        {
            AppLogger.Warning("Program", "webview2-loader-missing", "The WebView2 loader could not be found.", exception);
        }
        catch (BadImageFormatException exception)
        {
            AppLogger.Warning("Program", "webview2-loader-invalid", "The WebView2 loader has an invalid architecture or format.", exception);
        }

        var result = MessageBox.Show(
            "WuGesture 需要 Microsoft Edge WebView2 Runtime 才能显示配置界面。\n\n是否打开微软官方下载页面进行安装？",
            "WuGesture - 缺少运行环境",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Error);
        if (result == DialogResult.Yes)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = WebView2RuntimeUrl,
                UseShellExecute = true
            });
        }

        return false;
    }
}
