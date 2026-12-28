using WuGesture.App.GestureEngine;

namespace WuGesture.App;

static partial class Program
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
}
