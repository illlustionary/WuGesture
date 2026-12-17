using WuGesture.App.GestureEngine;

namespace WuGesture.App;

static class Program
{
    private const string WebView2RuntimeUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";
    private const uint AsfwAny = 0xFFFFFFFF;

    [STAThread]
    static void Main(string[] args)
    {
        // Helper modes never read the settings or resolve the portable data path. Every other launch runs
        // portable-mode migration and path resolution before logging, the single-instance mutex or config.
        var isHelperMode = IsScheduledTaskHelperMode(args);
        PortableUpdateStashRecoveryResult? stashRecovery = null;
        PortableModeStartupResult? portableStartup = null;
        if (!isHelperMode)
        {
            WaitForRestartHandoff(args);
            stashRecovery = PortableUpdateStash.RecoverAtStartup();
            portableStartup = PortableMode.InitializeAtStartup();
        }

        AppLogger.Initialize();
        RegisterUnhandledExceptionLogging();
        if (!isHelperMode)
        {
            ApplicationConfiguration.Initialize();
        }

        ReportPortableUpdateStash(stashRecovery);
        ReportPortableStartup(portableStartup);
        if (TryRunScheduledTaskHelper(args))
        {
            return;
        }

        var isElevatedRelaunch = args.Any(arg =>
            string.Equals(arg, AppIdentity.ElevatedRelaunchArgument, StringComparison.OrdinalIgnoreCase));
        var isRestartRelaunch = args.Any(arg =>
            string.Equals(arg, AppIdentity.RestartRelaunchArgument, StringComparison.OrdinalIgnoreCase));
        var isScheduledLaunch = args.Any(arg =>
            string.Equals(arg, AppIdentity.ScheduledLaunchArgument, StringComparison.OrdinalIgnoreCase));
        // The task action cannot carry arguments, so the relaunching instance leaves the startup flags
        // in a marker file instead.
        var handoff = isScheduledLaunch ? StartupHandoff.Consume() : StartupHandoffFlags.None;
        var isStartupLaunch = args.Any(arg =>
            string.Equals(arg, AppIdentity.StartupLaunchArgument, StringComparison.OrdinalIgnoreCase)) ||
            (handoff & StartupHandoffFlags.HiddenToTray) != 0;
        var isUpdateRestart = args.Any(arg =>
            string.Equals(arg, AppIdentity.UpdateRestartArgument, StringComparison.OrdinalIgnoreCase)) ||
            (handoff & StartupHandoffFlags.UpdateRestart) != 0;
        var isExitRequest = args.Any(arg =>
            string.Equals(arg, AppIdentity.ExitArgument, StringComparison.OrdinalIgnoreCase));
        using var mutex = new Mutex(initiallyOwned: false, AppIdentity.SingleInstanceMutexName);
        var ownsMutex = mutex.WaitOne(
            isElevatedRelaunch || isScheduledLaunch || isRestartRelaunch
                ? TimeSpan.FromSeconds(15)
                : TimeSpan.Zero);
        if (!ownsMutex)
        {
            if (isExitRequest)
            {
                AppLogger.Information("Program", "exit-requested", "Forwarding the exit request to the existing instance.");
                RequestExistingInstanceExit();
                AppLogger.Shutdown(TimeSpan.FromSeconds(1));
                return;
            }

            AppLogger.Information("Program", "existing-instance-detected", "Forwarding the launch request to the existing instance.");
            SignalExistingInstance();
            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
            return;
        }

        if (isExitRequest)
        {
            // The exit request owns the single-instance mutex, so nothing is running to close.
            AppLogger.Information("Program", "exit-request-without-instance", "No running instance was found for the exit request.");
            mutex.ReleaseMutex();
            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
            return;
        }

        try
        {
            AppLogger.Information(
                "Program",
                "started",
                $"Startup launch: {isStartupLaunch}; elevated relaunch: {isElevatedRelaunch}; scheduled launch: {isScheduledLaunch}; update restart: {isUpdateRestart}; restart relaunch: {isRestartRelaunch}; portable: {AppPaths.IsPortable}; data directory: {AppPaths.ConfigDataDirectory}.");
            if (!EnsureWebView2RuntimeAvailable())
            {
                return;
            }

            using var showExistingInstanceEvent = new EventWaitHandle(
                initialState: false,
                mode: EventResetMode.AutoReset,
                name: AppIdentity.ShowExistingInstanceEventName);
            using var showExistingInstanceCompletedEvent = new EventWaitHandle(
                initialState: false,
                mode: EventResetMode.AutoReset,
                name: AppIdentity.ShowExistingInstanceCompletedEventName);
            using var exitRequestedEvent = new EventWaitHandle(
                initialState: false,
                mode: EventResetMode.AutoReset,
                name: AppIdentity.ExitRequestedEventName);
            using var exitRequestedCompletedEvent = new EventWaitHandle(
                initialState: false,
                mode: EventResetMode.AutoReset,
                name: AppIdentity.ExitRequestedCompletedEventName);
            // An update restart must always show the settings window, even for auto-start instances.
            MainForm form;
            try
            {
                form = new MainForm(
                    isStartupLaunch && !isUpdateRestart && !isRestartRelaunch,
                    isUpdateRestart,
                    isScheduledLaunch,
                    isRestartRelaunch);
            }
            catch (GestureConfigLoadException exception)
            {
                AppLogger.Error(
                    "Program",
                    "config-unavailable",
                    "The configuration cannot be loaded, so the application will not start.",
                    exception);
                MessageBox.Show(
                    exception.Message,
                    AppIdentity.DisplayName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }
            catch (Exception exception)
            {
                AppLogger.Error("Program", "startup-failed", "The application failed during startup.", exception);
                MessageBox.Show(
                    $"WuGesture 启动失败：{exception.Message}",
                    AppIdentity.DisplayName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using var formScope = form;
            using var listenerCancellation = new CancellationTokenSource();
            var listener = Task.Run(() => ListenForExistingInstanceRequests(
                showExistingInstanceEvent,
                showExistingInstanceCompletedEvent,
                exitRequestedEvent,
                exitRequestedCompletedEvent,
                form,
                listenerCancellation.Token));

            Application.Run(form);

            listenerCancellation.Cancel();
            showExistingInstanceEvent.Set();
            exitRequestedEvent.Set();
            try
            {
                listener.Wait(TimeSpan.FromSeconds(1));
            }
            catch (Exception exception)
            {
                AppLogger.Warning("Program", "instance-listener-stop-failed", "The single-instance listener did not stop within the expected time.", exception);
            }
        }
        finally
        {
            AppLogger.Information("Program", "stopped", "Application process is stopping.");
            AppLogger.Shutdown(TimeSpan.FromSeconds(2));
            mutex.ReleaseMutex();
        }
    }

    private static bool IsScheduledTaskHelperMode(string[] args)
    {
        if (HasArgument(args, AppIdentity.CreateScheduledTaskArgument) ||
            HasArgument(args, AppIdentity.DeleteScheduledTaskArgument))
        {
            return true;
        }

        var handoverIndex = Array.FindIndex(
            args,
            arg => string.Equals(arg, AppIdentity.TaskHandoverArgument, StringComparison.OrdinalIgnoreCase));
        return handoverIndex >= 0 &&
            handoverIndex + 1 < args.Length &&
            int.TryParse(args[handoverIndex + 1], out _);
    }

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
        if (result is null || result.Outcome == PortableUpdateStashRecoveryOutcome.None)
        {
            return;
        }

        switch (result.Outcome)
        {
            case PortableUpdateStashRecoveryOutcome.Restored:
                AppLogger.Information(
                    "PortableUpdateStash",
                    "restored",
                    $"Restored the portable settings file from the update stash: {result.DestinationPath}.");
                break;
            case PortableUpdateStashRecoveryOutcome.KeptExisting:
                AppLogger.Information(
                    "PortableUpdateStash",
                    "kept-existing",
                    $"Kept the existing portable settings file and cleared the update stash: {result.DestinationPath}.");
                break;
            case PortableUpdateStashRecoveryOutcome.Failed:
                var message = result.ErrorMessage ?? "无法从更新暂存恢复便携配置。";
                AppLogger.Warning(
                    "PortableUpdateStash",
                    "recover-failed",
                    message,
                    result.Exception);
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

    /// <summary>
    /// Runs the short-lived helper modes used by <see cref="ScheduledTaskLauncher"/>: register or remove
    /// the scheduled task with an elevated token, or hand over to the task after the old instance exits.
    /// These modes never create a window, read the configuration or touch the single-instance mutex.
    /// </summary>
    private static bool TryRunScheduledTaskHelper(string[] args)
    {
        if (HasArgument(args, AppIdentity.CreateScheduledTaskArgument))
        {
            var succeeded = ScheduledTaskLauncher.Create(AppIdentity.GetLaunchExecutablePath(), out var failure);
            if (!succeeded)
            {
                AppLogger.Warning("Program", "scheduled-task-create-helper-failed", failure);
            }

            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
            Environment.Exit(succeeded ? 0 : 1);
        }

        if (HasArgument(args, AppIdentity.DeleteScheduledTaskArgument))
        {
            var succeeded = ScheduledTaskLauncher.Delete(out var failure);
            if (!succeeded)
            {
                AppLogger.Warning("Program", "scheduled-task-delete-helper-failed", failure);
            }

            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
            Environment.Exit(succeeded ? 0 : 1);
        }

        var handoverIndex = Array.FindIndex(
            args,
            arg => string.Equals(arg, AppIdentity.TaskHandoverArgument, StringComparison.OrdinalIgnoreCase));
        if (handoverIndex >= 0 &&
            handoverIndex + 1 < args.Length &&
            int.TryParse(args[handoverIndex + 1], out var processId))
        {
            var exitCode = ScheduledTaskLauncher.HandleHandover(processId);
            AppLogger.Shutdown(TimeSpan.FromSeconds(1));
            Environment.Exit(exitCode);
        }

        return false;
    }

    private static bool HasArgument(string[] args, string expected)
    {
        return args.Any(arg => string.Equals(arg, expected, StringComparison.OrdinalIgnoreCase));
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

    private static void SignalExistingInstance()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var showExistingInstanceEvent = EventWaitHandle.OpenExisting(AppIdentity.ShowExistingInstanceEventName);
                using var showExistingInstanceCompletedEvent = EventWaitHandle.OpenExisting(
                    AppIdentity.ShowExistingInstanceCompletedEventName);
                showExistingInstanceCompletedEvent.Reset();
                AllowSetForegroundWindow(AsfwAny);
                showExistingInstanceEvent.Set();
                showExistingInstanceCompletedEvent.WaitOne(TimeSpan.FromSeconds(3));
                return;
            }
            catch (Exception exception)
            {
                AppLogger.Warning("Program", "existing-instance-signal-retry", $"Unable to signal the existing instance on attempt {attempt + 1}.", exception);
                Thread.Sleep(100);
            }
        }

        AppLogger.Warning("Program", "existing-instance-signal-failed", "Unable to signal an existing instance after all retries.");
    }

    private static void RequestExistingInstanceExit()
    {
        EventWaitHandle? exitRequestedEvent = null;
        EventWaitHandle? exitRequestedCompletedEvent = null;
        try
        {
            for (var attempt = 0; attempt < 10 && exitRequestedEvent is null; attempt++)
            {
                try
                {
                    exitRequestedEvent = EventWaitHandle.OpenExisting(AppIdentity.ExitRequestedEventName);
                    exitRequestedCompletedEvent = EventWaitHandle.OpenExisting(
                        AppIdentity.ExitRequestedCompletedEventName);
                }
                catch (Exception exception)
                {
                    exitRequestedEvent?.Dispose();
                    exitRequestedEvent = null;
                    exitRequestedCompletedEvent?.Dispose();
                    exitRequestedCompletedEvent = null;
                    AppLogger.Warning("Program", "exit-request-retry", $"Unable to open the exit request events on attempt {attempt + 1}.", exception);
                    Thread.Sleep(100);
                }
            }

            if (exitRequestedEvent is null || exitRequestedCompletedEvent is null)
            {
                AppLogger.Warning("Program", "exit-request-failed", "Unable to reach the existing instance after all retries.");
                return;
            }

            exitRequestedCompletedEvent.Reset();
            exitRequestedEvent.Set();
            if (exitRequestedCompletedEvent.WaitOne(TimeSpan.FromSeconds(8)))
            {
                AppLogger.Information("Program", "exit-request-accepted", "The existing instance accepted the exit request.");
            }
            else
            {
                AppLogger.Warning("Program", "exit-request-timeout", "The existing instance did not confirm the exit request in time.");
            }
        }
        finally
        {
            exitRequestedEvent?.Dispose();
            exitRequestedCompletedEvent?.Dispose();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);

    private static void ListenForExistingInstanceRequests(
        EventWaitHandle showExistingInstanceEvent,
        EventWaitHandle showExistingInstanceCompletedEvent,
        EventWaitHandle exitRequestedEvent,
        EventWaitHandle exitRequestedCompletedEvent,
        MainForm form,
        CancellationToken cancellationToken)
    {
        var requestEvents = new WaitHandle[] { showExistingInstanceEvent, exitRequestedEvent };
        while (!cancellationToken.IsCancellationRequested)
        {
            var signaled = WaitHandle.WaitAny(requestEvents, TimeSpan.FromMilliseconds(250));
            if (signaled == WaitHandle.WaitTimeout || !TryWaitForFormHandle(form, cancellationToken))
            {
                continue;
            }

            try
            {
                if (signaled == 0)
                {
                    form.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            form.ShowExistingInstance();
                        }
                        finally
                        {
                            showExistingInstanceCompletedEvent.Set();
                        }
                    }));
                }
                else
                {
                    AppLogger.Information("Program", "exit-request-received", "Closing the app because another instance requested an exit.");
                    form.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            form.RequestClose();
                        }
                        finally
                        {
                            exitRequestedCompletedEvent.Set();
                        }
                    }));
                }
            }
            catch (Exception exception)
            {
                AppLogger.Warning("Program", "existing-instance-ui-dispatch-failed", "Unable to dispatch the existing-instance request to the UI thread.", exception);
            }
        }
    }

    private static bool TryWaitForFormHandle(MainForm form, CancellationToken cancellationToken)
    {
        var waitUntil = DateTime.UtcNow.AddSeconds(3);
        while (!cancellationToken.IsCancellationRequested &&
            !form.IsDisposed &&
            !form.IsHandleCreated &&
            DateTime.UtcNow < waitUntil)
        {
            Thread.Sleep(50);
        }

        return !cancellationToken.IsCancellationRequested && !form.IsDisposed && form.IsHandleCreated;
    }
}
