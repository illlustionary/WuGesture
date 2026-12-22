using System.Diagnostics;
using System.Globalization;
using WuGesture.App.GestureEngine;
using WuGesture.App.Updater;

namespace WuGesture.App;

/// <summary>
/// Coordinates update checks with the WebView settings UI. All messages are posted on the UI thread; the
/// network and file work runs in the background so startup and gesture handling are never blocked.
/// </summary>
internal sealed class UpdateCoordinator : IDisposable
{
    private static readonly TimeSpan AutoCheckDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);
    private const int MaximumNotesLength = 8000;

    private readonly UpdateService updateService;
    private readonly Func<string?, CancellationToken, Task<UpdateCheckResult>> checkForUpdatesAsync;
    private readonly Func<UpdateUiSettings?> getSettings;
    private readonly Action<string> postMessage;
    private readonly Action<Action> dispatch;
    private readonly Func<bool> isWebViewReady;
    private readonly Func<bool> canPrompt;
    private readonly Action exitForUpdate;
    private readonly TimeSpan autoCheckDelay;
    private readonly TimeSpan autoCheckInterval;
    private readonly Action cleanupStaleFiles;
    private readonly Action<UpdateReleaseInfo>? notifyUpdateAvailable;
    private readonly object autoCheckGate = new();

    private CancellationTokenSource? autoCheckCancellation;
    private CancellationTokenSource? checkCancellation;
    private CancellationTokenSource? downloadCancellation;
    private UpdateReleaseInfo? availableRelease;
    private string? promptedVersion;
    private string? notifiedVersion;
    private int isChecking;
    private int pendingManualCheck;
    private volatile bool isApplying;
    private bool autoCheckStarted;
    private bool disposed;
    private bool pendingPrompt;
    private bool navigateToAboutOnPrompt;

    public UpdateCoordinator(
        Func<UpdateUiSettings?> getSettings,
        Action<string> postMessage,
        Action<Action> dispatch,
        Func<bool> isWebViewReady,
        Func<bool> canPrompt,
        Action exitForUpdate,
        Action<UpdateReleaseInfo>? notifyUpdateAvailable = null)
        : this(
            getSettings,
            postMessage,
            dispatch,
            isWebViewReady,
            canPrompt,
            exitForUpdate,
            AutoCheckDelay,
            AutoCheckInterval,
            UpdateService.CleanupStaleFiles,
            notifyUpdateAvailable: notifyUpdateAvailable)
    {
    }

    internal UpdateCoordinator(
        Func<UpdateUiSettings?> getSettings,
        Action<string> postMessage,
        Action<Action> dispatch,
        Func<bool> isWebViewReady,
        Func<bool> canPrompt,
        Action exitForUpdate,
        TimeSpan autoCheckDelay,
        TimeSpan autoCheckInterval,
        Action cleanupStaleFiles,
        Func<string?, CancellationToken, Task<UpdateCheckResult>>? checkForUpdatesAsync = null,
        Action<UpdateReleaseInfo>? notifyUpdateAvailable = null)
    {
        updateService = new UpdateService();
        this.checkForUpdatesAsync = checkForUpdatesAsync ?? updateService.CheckAsync;
        this.getSettings = getSettings;
        this.postMessage = postMessage;
        this.dispatch = dispatch;
        this.isWebViewReady = isWebViewReady;
        this.canPrompt = canPrompt;
        this.exitForUpdate = exitForUpdate;
        this.autoCheckDelay = autoCheckDelay;
        this.autoCheckInterval = autoCheckInterval;
        this.cleanupStaleFiles = cleanupStaleFiles;
        this.notifyUpdateAvailable = notifyUpdateAvailable;
    }

    public void StartAutoCheck()
    {
        CancellationToken token;
        lock (autoCheckGate)
        {
            if (autoCheckStarted || disposed)
            {
                return;
            }

            autoCheckStarted = true;
            autoCheckCancellation = new CancellationTokenSource();
            token = autoCheckCancellation.Token;
        }

        // Deleting leftover update directories touches the disk; do it in the background even when automatic
        // checks are disabled, and decide the setting first so the UI thread never waits for the cleanup.
        _ = Task.Run(() =>
        {
            try
            {
                cleanupStaleFiles();
            }
            catch (Exception exception)
            {
                AppLogger.Warning("UpdateCoordinator", "cleanup-failed", "Cleaning up stale update files failed.", exception);
            }
        });

        // The setting is read again before every trigger, so the loop stays alive even when automatic checks
        // start disabled: turning the switch on in the settings is picked up on the next daily cycle.
        var initiallyEnabled = getSettings()?.CheckForUpdates == true;
        if (!initiallyEnabled)
        {
            AppLogger.Information("UpdateCoordinator", "auto-check-disabled", "Automatic update checks are disabled in the settings.");
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(autoCheckDelay, token).ConfigureAwait(false);
                if (initiallyEnabled)
                {
                    await RunScheduledCheckAsync().ConfigureAwait(false);
                }

                while (true)
                {
                    await Task.Delay(autoCheckInterval, token).ConfigureAwait(false);
                    await RunScheduledCheckAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Dispose() cancelled the loop; exit quietly.
            }
            catch (Exception exception)
            {
                AppLogger.Warning("UpdateCoordinator", "auto-check-loop-failed", "The automatic update check loop stopped unexpectedly.", exception);
            }
        });
    }

    private async Task RunScheduledCheckAsync()
    {
        if (getSettings()?.CheckForUpdates != true)
        {
            AppLogger.Information("UpdateCoordinator", "auto-check-skipped", "Skipped the scheduled update check because automatic checks are disabled in the settings.");
            return;
        }

        if (isApplying)
        {
            AppLogger.Information("UpdateCoordinator", "auto-check-skipped", "Skipped the scheduled update check because an update is being applied.");
            return;
        }

        if (Volatile.Read(ref isChecking) != 0)
        {
            AppLogger.Information("UpdateCoordinator", "auto-check-skipped", "Skipped the scheduled update check because another check is already running.");
            return;
        }

        await CheckAsync(manual: false).ConfigureAwait(false);
    }

    public void CheckForUpdate(bool manual)
    {
        _ = CheckAsync(manual);
    }

    public void StartUpdate()
    {
        if (isApplying)
        {
            return;
        }

        if (availableRelease is null)
        {
            dispatch(() => PostFailed("没有可用的更新版本，请重新检查更新。"));
            return;
        }

        // Never replace a newer installation with an older package, even if the release feed goes backwards.
        if (!UpdateService.TryParseVersion(availableRelease.Version, out var releaseVersion) ||
            !UpdateService.IsNewerVersion(UpdateService.GetCurrentVersion(), releaseVersion))
        {
            dispatch(() => PostFailed("更新包版本不高于当前版本，已取消更新。"));
            return;
        }

        isApplying = true;
        var release = availableRelease;
        var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        downloadCancellation?.Dispose();
        downloadCancellation = cancellation;
        _ = Task.Run(async () =>
        {
            try
            {
                var progress = new Progress<UpdateProgress>(value => dispatch(() => PostProgress(value)));
                var packagePath = await updateService
                    .DownloadAsync(release, progress, token)
                    .ConfigureAwait(false);
                var stagingAppRoot = await updateService
                    .PrepareAsync(packagePath, release.Version, progress, token)
                    .ConfigureAwait(false);
                var elevated = !updateService.CanReplaceInstallDirectory();
                if (elevated)
                {
                    dispatch(() => PostProgress(new UpdateProgress("elevating", 100, 0, 0)));
                }

                // The user may have pressed cancel after preparation finished; never replace the
                // installation once the operation has been cancelled.
                token.ThrowIfCancellationRequested();
                updateService.StartApply(stagingAppRoot, release.Version, BuildLaunchArguments(), elevated);
                dispatch(() =>
                {
                    isApplying = false;
                    PostRestarting();
                    exitForUpdate();
                });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The user pressed cancel in the dialog; the frontend has already reset to "available".
                AppLogger.Information("UpdateCoordinator", "update-cancelled", "The update was cancelled before it was applied.");
                dispatch(() => isApplying = false);
            }
            catch (OperationCanceledException exception)
            {
                // Cancelled outside our token: the UAC prompt was dismissed, or the download timed out.
                AppLogger.Warning("UpdateCoordinator", "update-interrupted", "The update was interrupted.", exception);
                dispatch(() =>
                {
                    isApplying = false;
                    PostFailed(exception.Message);
                });
            }
            catch (Exception exception)
            {
                AppLogger.Error("UpdateCoordinator", "update-failed", "Unable to download or apply the update.", exception);
                dispatch(() =>
                {
                    isApplying = false;
                    PostFailed($"更新失败：{exception.Message}");
                });
            }
        });
    }

    public void Cancel()
    {
        downloadCancellation?.Cancel();
    }

    public void PostPendingPrompt()
    {
        if (!pendingPrompt || availableRelease is null)
        {
            return;
        }

        TryPostPrompt(manual: false, fromNotification: navigateToAboutOnPrompt);
    }

    /// <summary>用户点击了后台更新通知：下次提示必须切到「关于&更新」页并弹窗。</summary>
    public void PrepareNotificationNavigation()
    {
        if (availableRelease is null)
        {
            return;
        }

        pendingPrompt = true;
        navigateToAboutOnPrompt = true;
    }

    public void OpenReleasePage()
    {
        var url = availableRelease?.HtmlUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            url = UpdateSources.Get(getSettings()?.Source).ReleasePageUrl;
        }

        try
        {
            using var browser = Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            AppLogger.Warning("UpdateCoordinator", "open-release-page-failed", "Unable to open the release page.", exception);
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? autoCheck;
        lock (autoCheckGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            autoCheck = autoCheckCancellation;
            autoCheckCancellation = null;
        }

        autoCheck?.Cancel();
        autoCheck?.Dispose();
        checkCancellation?.Cancel();
        checkCancellation?.Dispose();
        checkCancellation = null;
        downloadCancellation?.Cancel();
        downloadCancellation?.Dispose();
        downloadCancellation = null;
    }

    private async Task CheckAsync(bool manual)
    {
        if (!manual && isApplying)
        {
            return;
        }

        if (Interlocked.Exchange(ref isChecking, 1) != 0)
        {
            if (manual)
            {
                Interlocked.Exchange(ref pendingManualCheck, 1);
            }

            return;
        }

        try
        {
            checkCancellation?.Dispose();
            checkCancellation = new CancellationTokenSource();
            var source = getSettings()?.Source ?? UpdateSources.Gitee;
            var result = await checkForUpdatesAsync(source, checkCancellation.Token).ConfigureAwait(false);
            dispatch(() => HandleCheckResult(result, manual));
        }
        catch (OperationCanceledException)
        {
            if (manual)
            {
                dispatch(() => PostError("检查更新已取消。"));
            }
        }
        catch (Exception exception)
        {
            AppLogger.Warning("UpdateCoordinator", "check-failed", "Unable to check for updates.", exception);
            if (manual)
            {
                dispatch(() => PostError($"检查更新失败：{exception.Message}"));
            }
        }
        finally
        {
            Interlocked.Exchange(ref isChecking, 0);
            if (Interlocked.Exchange(ref pendingManualCheck, 0) != 0)
            {
                CheckForUpdate(manual: true);
            }
        }
    }

    private void HandleCheckResult(UpdateCheckResult result, bool manual)
    {
        if (result.Error is not null)
        {
            AppLogger.Warning("UpdateCoordinator", "check-unavailable", result.Error);
            if (manual)
            {
                PostError(result.Error);
            }

            return;
        }

        if (result.Available && result.Release is not null)
        {
            AppLogger.Information(
                "UpdateCoordinator",
                "update-available",
                $"Version {result.Release.TagName} is available from {result.Release.Source}.");
            StageAvailableRelease(result.Release);
            var posted = TryPostPrompt(manual);
            if (!manual && !posted && !canPrompt())
            {
                TryNotifyUpdateAvailable(result.Release);
            }

            return;
        }

        AppLogger.Information("UpdateCoordinator", "up-to-date", "The installed version is up to date.");
        if (manual)
        {
            PostNone(result.CurrentVersion);
        }
#if DEBUG
        else
        {
            // Debug builds adopt the newest published version, so the About page must follow the
            // automatic check as well instead of staying at the initial v0.0.0.
            PostNone(result.CurrentVersion);
        }
#endif
    }

    /// <summary>
    /// 记录待提示的更新版本。检查结果和测试都走这里，避免测试通过反射直接写私有字段。
    /// </summary>
    internal void StageAvailableRelease(UpdateReleaseInfo release)
    {
        availableRelease = release;
        pendingPrompt = true;
    }

    private bool TryPostPrompt(bool manual, bool fromNotification = false)
    {
        if (availableRelease is null)
        {
            return false;
        }

        var version = availableRelease.Version;
        if (!isWebViewReady())
        {
            if (!manual)
            {
                DeferPrompt("the configuration UI is not ready yet");
            }

            return false;
        }

        if (!manual)
        {
            if (!fromNotification && string.Equals(promptedVersion, version, StringComparison.Ordinal))
            {
                return false;
            }

            if (!canPrompt())
            {
                DeferPrompt("the configuration window is hidden or minimized");
                return false;
            }
        }

        var openAbout = fromNotification || navigateToAboutOnPrompt;
        PostAvailable(availableRelease, manual, openAbout);
        promptedVersion = version;
        pendingPrompt = false;
        navigateToAboutOnPrompt = false;
        AppLogger.Information(
            "UpdateCoordinator",
            "update-prompt-posted",
            $"Showing update {version} in the configuration UI.");
        return true;
    }

    private void TryNotifyUpdateAvailable(UpdateReleaseInfo release)
    {
        if (getSettings()?.NotifyOnUpdateAvailable != true)
        {
            return;
        }

        if (string.Equals(notifiedVersion, release.Version, StringComparison.Ordinal))
        {
            return;
        }

        if (string.Equals(promptedVersion, release.Version, StringComparison.Ordinal))
        {
            return;
        }

        notifiedVersion = release.Version;
        notifyUpdateAvailable?.Invoke(release);
        AppLogger.Information(
            "UpdateCoordinator",
            "update-notification-shown",
            $"Notified about update {release.Version} through the system tray notification.");
    }

    private void DeferPrompt(string reason)
    {
        if (!pendingPrompt)
        {
            AppLogger.Information(
                "UpdateCoordinator",
                "update-prompt-deferred",
                $"Keeping update {availableRelease?.Version} for later because {reason}.");
        }

        pendingPrompt = true;
    }

    private void PostAvailable(UpdateReleaseInfo release, bool manual, bool openAbout)
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateAvailable(
            UpdateService.GetCurrentDisplayVersion(),
            release.TagName,
            release.Source,
            getSettings()?.Source ?? UpdateSources.Gitee,
            TruncateNotes(release.Notes),
            release.PublishedAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            release.HtmlUrl,
            release.Asset.Name,
            release.Asset.Size,
            manual,
            openAbout));
    }

    private void PostNone(string currentVersion)
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateNone(currentVersion));
    }

    private void PostError(string message)
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateError(message));
    }

    private void PostProgress(UpdateProgress progress)
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateProgress(
            progress.Phase,
            progress.Percent,
            progress.ReceivedBytes,
            progress.TotalBytes));
    }

    private void PostFailed(string message)
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateFailed(message));
    }

    private void PostRestarting()
    {
        PostMessage(WebViewOutboundPayloadFactory.UpdateRestarting());
    }

    private void PostMessage(string payload)
    {
        postMessage(payload);
    }

    private static string TruncateNotes(string notes)
    {
        var normalized = (notes ?? "").Replace("\r\n", "\n").Trim();
        return normalized.Length <= MaximumNotesLength
            ? normalized
            : $"{normalized[..MaximumNotesLength]}\n…";
    }

    private static string BuildLaunchArguments()
    {
        // The updater script appends --updated only when the new version is actually in place, so a rollback
        // restart keeps the previous behaviour without claiming a successful update.
        var arguments = Environment
            .GetCommandLineArgs()
            .Skip(1)
            .Where(argument =>
                !string.Equals(argument, AppIdentity.ElevatedRelaunchArgument, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(argument, AppIdentity.UpdateRestartArgument, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return CommandLineQuoting.Join(arguments);
    }
}
