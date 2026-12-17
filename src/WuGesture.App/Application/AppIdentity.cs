namespace WuGesture.App;

internal static class AppIdentity
{
    public const string DisplayName = "WuGesture";
    public const string AppDataFolderName = "WuGesture";
    public const string StartupRegistryValueName = "WuGesture";
    private const string LocalObjectPrefix = @"Local\WuGesture.";
    // Portable instances derive their mutex and event names from the data directory so two copies with
    // different data directories can run side by side while the same data directory stays single-instance.
    public static string SingleInstanceMutexName => BuildInstanceObjectName("SingleInstance");
    public static string ShowExistingInstanceEventName => BuildInstanceObjectName("ShowExistingInstance");
    public static string ShowExistingInstanceCompletedEventName => BuildInstanceObjectName("ShowExistingInstanceCompleted");
    public static string ExitRequestedEventName => BuildInstanceObjectName("ExitRequested");
    public static string ExitRequestedCompletedEventName => BuildInstanceObjectName("ExitRequestedCompleted");
    public const string ElevatedRelaunchArgument = "--elevated-relaunch";
    public const string StartupLaunchArgument = "--startup";
    // Added by the updater when it restarts the freshly installed version.
    public const string UpdateRestartArgument = "--updated";
    // Closes the running instance without a UI or elevation prompt.
    public const string ExitArgument = "--exit";
    // Set as the scheduled task action: the instance knows it was started with an elevated token.
    public const string ScheduledLaunchArgument = "--scheduled-launch";
    // Elevated helper modes that register or remove the scheduled task, then exit.
    public const string CreateScheduledTaskArgument = "--task-create";
    public const string DeleteScheduledTaskArgument = "--task-delete";
    // Hidden helper that waits for a process to exit and then runs the scheduled task.
    public const string TaskHandoverArgument = "--task-handover";
    // Launches a fresh instance after a settings-only restart (portable mode switch); the optional value
    // is the old process id the new instance waits for before completing the pending migration.
    public const string RestartRelaunchArgument = "--restart-relaunch";

    private static string BuildInstanceObjectName(string name)
    {
        return AppPaths.IsPortable
            ? $"{LocalObjectPrefix}{name}.{AppPaths.GetDataDirectoryKey()}"
            : $"{LocalObjectPrefix}{name}";
    }

    public static string GetLaunchExecutablePath()
    {
        return Application.ExecutablePath;
    }

#if DEBUG
    // Debug builds follow the latest published release (UpdateService.CheckAsync) so a local working copy
    // never offers to update itself. Before the feed answers, and when it cannot be reached, the reported
    // version is 0.0.0.
    private static Version currentVersion = new(0, 0, 0);

    public static void SetRuntimeVersion(Version version)
    {
        currentVersion = version;
    }
#else
    private static readonly Version currentVersion =
        typeof(AppIdentity).Assembly.GetName().Version ?? new Version(0, 0, 0);
#endif

    public static Version GetVersion()
    {
        return currentVersion;
    }

    public static string GetDisplayVersion()
    {
        var version = GetVersion();
        return version.Build >= 0
            ? $"v{version.Major}.{version.Minor}.{version.Build}"
            : $"v{version.Major}.{version.Minor}";
    }
}
