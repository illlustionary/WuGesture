using System.ComponentModel;
using System.Diagnostics;

namespace WuGesture.App;

/// <summary>
/// Relaunches the executable for a settings-only restart (portable mode switch). Unlike the updater restart
/// it never replaces or touches program files and never runs <c>apply-update.ps1</c>; the new process waits
/// for the old one to exit before completing the pending migration and taking over the single-instance lock.
/// </summary>
internal static class ApplicationRestart
{
    public static string BuildArguments(int processId)
    {
        return $"{AppIdentity.RestartRelaunchArgument} {processId}";
    }

    public static bool TryStart(out string error)
    {
        error = "";
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = AppIdentity.GetLaunchExecutablePath(),
                Arguments = BuildArguments(Environment.ProcessId),
                UseShellExecute = false,
                WorkingDirectory = AppPaths.ProgramDirectory
            });
            if (process is null)
            {
                error = "无法启动新的 WuGesture 进程。";
                return false;
            }

            AppLogger.Information(
                "ApplicationRestart",
                "restart-launched",
                $"Started the restarted instance with process id {process.Id}.");
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            AppLogger.Error(
                "ApplicationRestart",
                "restart-failed",
                "Unable to start the restarted instance.",
                exception);
            error = $"无法启动新的 WuGesture 进程：{exception.Message}";
            return false;
        }
    }
}
