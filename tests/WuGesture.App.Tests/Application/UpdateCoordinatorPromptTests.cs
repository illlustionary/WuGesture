using System.Collections.Concurrent;
using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Updater;

namespace WuGesture.App.Tests;

public sealed class UpdateCoordinatorPromptTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(2);

    [Fact]
    public void PendingPromptIsDeferredWhileTheWindowIsMinimized()
    {
        var messages = new List<string>();
        var canPrompt = false;
        using var coordinator = CreateCoordinator(messages, () => true, () => canPrompt);
        StageAvailableRelease(coordinator);

        coordinator.PostPendingPrompt();
        Assert.Empty(messages);

        canPrompt = true;
        coordinator.PostPendingPrompt();

        var message = Assert.Single(messages);
        using var document = JsonDocument.Parse(message);
        Assert.Equal("update-available", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("v9.9.9", document.RootElement.GetProperty("latestVersion").GetString());

        // The prompt has been delivered; restoring the window again must not show it twice.
        coordinator.PostPendingPrompt();
        Assert.Single(messages);
    }

    [Fact]
    public void PendingPromptWaitsForTheReloadedWebView()
    {
        var messages = new List<string>();
        var webViewReady = false;
        using var coordinator = CreateCoordinator(messages, () => webViewReady, () => true);
        StageAvailableRelease(coordinator);

        coordinator.PostPendingPrompt();
        Assert.Empty(messages);

        webViewReady = true;
        coordinator.PostPendingPrompt();

        var message = Assert.Single(messages);
        using var document = JsonDocument.Parse(message);
        Assert.Equal("update-available", document.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task BackgroundCheck_NotifiesOncePerVersionWhileTheWindowCannotPrompt()
    {
        var messages = new List<string>();
        var notifications = new ConcurrentQueue<UpdateReleaseInfo>();
        var checks = 0;
        var release = CreateAvailableRelease();
        using var coordinator = CreateCoordinator(
            messages,
            () => true,
            () => false,
            () => new UpdateUiSettings { CheckForUpdates = true, NotifyOnUpdateAvailable = true },
            (_, _) =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(new UpdateCheckResult(true, "0.0.0", release, null));
            },
            notifications.Enqueue);

        coordinator.CheckForUpdate(manual: false);
        Assert.True(await WaitUntilAsync(() => notifications.Count == 1), "the update notification was not shown");
        Assert.Empty(messages);

        var notified = Assert.Single(notifications);
        Assert.Equal("9.9.9", notified.Version);

        // A second automatic check for the same version must not notify again.
        coordinator.CheckForUpdate(manual: false);
        Assert.True(await WaitUntilAsync(() => Volatile.Read(ref checks) >= 2), "the second check did not run");
        Assert.Single(notifications);
    }

    [Fact]
    public void NotificationDisabled_StillPostsTheDeferredPromptWithoutOpeningAbout()
    {
        var messages = new List<string>();
        var notifications = new ConcurrentQueue<UpdateReleaseInfo>();
        var canPrompt = false;
        var release = CreateAvailableRelease();
        using var coordinator = CreateCoordinator(
            messages,
            () => true,
            () => canPrompt,
            () => new UpdateUiSettings { CheckForUpdates = true, NotifyOnUpdateAvailable = false },
            (_, _) => Task.FromResult(new UpdateCheckResult(true, "0.0.0", release, null)),
            notifications.Enqueue);

        coordinator.CheckForUpdate(manual: false);
        Assert.Empty(notifications);
        Assert.Empty(messages);

        canPrompt = true;
        coordinator.PostPendingPrompt();

        using var document = ParseSingleUpdateAvailable(messages);
        Assert.False(document.RootElement.GetProperty("openAbout").GetBoolean());
    }

    [Fact]
    public void NotificationNavigation_PostsPromptWithOpenAboutAndDoesNotRepeat()
    {
        var messages = new List<string>();
        var notifications = new ConcurrentQueue<UpdateReleaseInfo>();
        var canPrompt = false;
        var release = CreateAvailableRelease();
        using var coordinator = CreateCoordinator(
            messages,
            () => true,
            () => canPrompt,
            () => new UpdateUiSettings { CheckForUpdates = true, NotifyOnUpdateAvailable = true },
            (_, _) => Task.FromResult(new UpdateCheckResult(true, "0.0.0", release, null)),
            notifications.Enqueue);

        coordinator.CheckForUpdate(manual: false);
        Assert.Single(notifications);
        Assert.Empty(messages);

        // The user clicked the tray notification: the window is now restored and the prompt must
        // carry openAbout so the front end navigates to the About page before showing the dialog.
        canPrompt = true;
        coordinator.PrepareNotificationNavigation();
        coordinator.PostPendingPrompt();

        using var document = ParseSingleUpdateAvailable(messages);
        Assert.True(document.RootElement.GetProperty("openAbout").GetBoolean());

        coordinator.PostPendingPrompt();
        Assert.Single(messages);
    }

    [Fact]
    public void PromptableWindow_PostsThePromptDirectlyWithoutNotifying()
    {
        var messages = new List<string>();
        var notifications = new ConcurrentQueue<UpdateReleaseInfo>();
        var release = CreateAvailableRelease();
        using var coordinator = CreateCoordinator(
            messages,
            () => true,
            () => true,
            () => new UpdateUiSettings { CheckForUpdates = true, NotifyOnUpdateAvailable = true },
            (_, _) => Task.FromResult(new UpdateCheckResult(true, "0.0.0", release, null)),
            notifications.Enqueue);

        coordinator.CheckForUpdate(manual: false);

        Assert.Empty(notifications);
        using var document = ParseSingleUpdateAvailable(messages);
        Assert.False(document.RootElement.GetProperty("openAbout").GetBoolean());
    }

    private static UpdateCoordinator CreateCoordinator(
        List<string> messages,
        Func<bool> isWebViewReady,
        Func<bool> canPrompt)
    {
        return new UpdateCoordinator(
            () => null,
            messages.Add,
            action => action(),
            isWebViewReady,
            canPrompt,
            () => { });
    }

    private static UpdateCoordinator CreateCoordinator(
        List<string> messages,
        Func<bool> isWebViewReady,
        Func<bool> canPrompt,
        Func<UpdateUiSettings?> getSettings,
        Func<string?, CancellationToken, Task<UpdateCheckResult>> checkForUpdatesAsync,
        Action<UpdateReleaseInfo> notifyUpdateAvailable)
    {
        return new UpdateCoordinator(
            getSettings,
            messages.Add,
            action => action(),
            isWebViewReady,
            canPrompt,
            () => { },
            TimeSpan.FromMilliseconds(10),
            TimeSpan.FromMilliseconds(40),
            () => { },
            checkForUpdatesAsync,
            notifyUpdateAvailable);
    }

    private static JsonDocument ParseSingleUpdateAvailable(List<string> messages)
    {
        var message = Assert.Single(messages);
        var document = JsonDocument.Parse(message);
        Assert.Equal("update-available", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("v9.9.9", document.RootElement.GetProperty("latestVersion").GetString());
        return document;
    }

    private static UpdateReleaseInfo CreateAvailableRelease()
    {
        return new UpdateReleaseInfo(
            "gitee",
            "v9.9.9",
            "9.9.9",
            "notes",
            "https://example.invalid/releases/v9.9.9",
            null,
            new UpdateAssetInfo("WuGesture-9.9.9.zip", "https://example.invalid/WuGesture-9.9.9.zip", 1024));
    }

    private static void StageAvailableRelease(UpdateCoordinator coordinator)
    {
        coordinator.StageAvailableRelease(CreateAvailableRelease());
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + WaitTimeout;
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(10);
        }

        return true;
    }

    [Fact]
    public void QuoteArgument_KeepsArgumentsThatOnlyNeedQuotingWhenTheyContainSpacesOrQuotes()
    {
        Assert.Equal("--updated", CommandLineQuoting.Quote("--updated"));
        Assert.Equal(
            "\"C:\\Program Files\\WuGesture\\WuGesture.exe\"",
            CommandLineQuoting.Quote(@"C:\Program Files\WuGesture\WuGesture.exe"));
        // A trailing backslash must be doubled, otherwise it would escape the closing quote.
        Assert.Equal(
            "\"C:\\My Folder\\\\\"",
            CommandLineQuoting.Quote(@"C:\My Folder\"));
        Assert.Equal(
            "\"say \\\"hi\\\"\"",
            CommandLineQuoting.Quote("say \"hi\""));
        Assert.Equal("\"\"", CommandLineQuoting.Quote(""));
    }
}
