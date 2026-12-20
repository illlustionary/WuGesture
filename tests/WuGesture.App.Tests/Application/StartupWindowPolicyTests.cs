namespace WuGesture.App.Tests;

public sealed class StartupWindowPolicyTests
{
    [Theory]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    public void ShouldHideConfigWindowOnLaunch_KeepsBackgroundStartupAndUpdateRestartRules(
        bool isUpdateRestart,
        bool startHiddenToTray,
        bool showConfigWindowOnLaunch,
        bool expected)
    {
        Assert.Equal(
            expected,
            StartupWindowPolicy.ShouldHideConfigWindowOnLaunch(
                isUpdateRestart,
                startHiddenToTray,
                showConfigWindowOnLaunch));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ShouldWaitForWebUiBeforeReveal_OnlyDefersWhenTheWindowWillBeShown(
        bool hideConfigWindowOnLaunch,
        bool expected)
    {
        Assert.Equal(expected, StartupWindowPolicy.ShouldWaitForWebUiBeforeReveal(hideConfigWindowOnLaunch));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void ShouldSuppressShow_BlocksOnlyUntilTheStartupWindowIsRevealed(
        bool waitForWebUiBeforeReveal,
        bool startupShowAllowed,
        bool expected)
    {
        Assert.Equal(expected, StartupWindowPolicy.ShouldSuppressShow(waitForWebUiBeforeReveal, startupShowAllowed));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void ShouldMaximizeOnFirstReveal_AppliesTheSavedStateOnlyOnce(
        bool pendingStartupMaximized,
        bool alreadyMaximized,
        bool expected)
    {
        Assert.Equal(
            expected,
            StartupWindowPolicy.ShouldMaximizeOnFirstReveal(pendingStartupMaximized, alreadyMaximized));
    }
}
