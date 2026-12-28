using WuGesture.App.GestureEngine;

namespace WuGesture.App;

static partial class Program
{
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
}
