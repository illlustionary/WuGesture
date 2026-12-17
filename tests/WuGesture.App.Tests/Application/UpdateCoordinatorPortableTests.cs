using System.Text.Json;
using WuGesture.App;
using WuGesture.App.Updater;

namespace WuGesture.App.Tests;

/// <summary>
/// Portable mode no longer blocks in-app updates: the updater script preserves and restores the data\
/// directory from the previous installation backup. These tests keep the normal coordinator flow covered
/// without any portable-mode rejection branch.
/// </summary>
public sealed class UpdateCoordinatorPortableTests
{
    [Fact]
    public void StartUpdate_WithoutAvailableRelease_ReportsTheNormalNoReleaseMessage()
    {
        var messages = new List<string>();
        using var coordinator = CreateCoordinator(messages);

        coordinator.StartUpdate();

        using var failed = JsonDocument.Parse(Assert.Single(messages));
        Assert.Equal("update-failed", failed.RootElement.GetProperty("type").GetString());
        Assert.Equal("没有可用的更新版本，请重新检查更新。", failed.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public void PendingPrompt_IsPostedNormallyWithoutPortableSuppression()
    {
        var messages = new List<string>();
        using var coordinator = CreateCoordinator(messages);
        coordinator.StageAvailableRelease(new UpdateReleaseInfo(
            "gitee",
            "v9.9.9",
            "9.9.9",
            "notes",
            "https://example.invalid/releases/v9.9.9",
            null,
            new UpdateAssetInfo("WuGesture-9.9.9.zip", "https://example.invalid/WuGesture-9.9.9.zip", 1024)));

        coordinator.PostPendingPrompt();

        using var available = JsonDocument.Parse(Assert.Single(messages));
        Assert.Equal("update-available", available.RootElement.GetProperty("type").GetString());
        Assert.Equal("v9.9.9", available.RootElement.GetProperty("latestVersion").GetString());
    }

    [Fact]
    public void StartAutoCheck_ReadsSettingsNormally()
    {
        var messages = new List<string>();
        var settingsRequested = 0;
        using var coordinator = new UpdateCoordinator(
            () =>
            {
                settingsRequested++;
                return new UpdateUiSettings { CheckForUpdates = false };
            },
            messages.Add,
            action => action(),
            () => true,
            () => true,
            () => { });

        coordinator.StartAutoCheck();

        Assert.Equal(1, settingsRequested);
        Assert.Empty(messages);
    }

    private static UpdateCoordinator CreateCoordinator(List<string> messages)
    {
        return new UpdateCoordinator(
            () => null,
            messages.Add,
            action => action(),
            () => true,
            () => true,
            () => { });
    }
}
