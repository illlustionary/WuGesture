using WuGesture.App.Configuration;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionStartupActionsTests : IDisposable
{
    private readonly ExtensionTestEnvironment env = new();
    private readonly ExtensionManager? previousManager = ExtensionRuntime.Manager;

    public ExtensionStartupActionsTests()
    {
        ExtensionRuntime.Manager = null;
    }

    public void Dispose()
    {
        ExtensionRuntime.Manager = previousManager;
        env.Dispose();
    }

    [Fact]
    public void TryHideTaskbarOnLaunch_DisabledSetting_DoesNothing()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryHideTaskbarOnLaunch(new ExtensionsUiSettings());

        Assert.False(executed);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void TryHideTaskbarOnLaunch_WithoutManagerOrExtension_SkipsGracefully()
    {
        var settings = new ExtensionsUiSettings { HideTaskbarOnLaunch = true };
        Assert.False(ExtensionStartupActions.TryHideTaskbarOnLaunch(settings));

        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        Assert.False(ExtensionStartupActions.TryHideTaskbarOnLaunch(settings));
    }

    [Fact]
    public void TryHideTaskbarOnLaunch_ExtensionWithoutHideAction_SkipsGracefully()
    {
        env.WriteDefaultPlugin(
            folderName: ExtensionStartupActions.TaskbarControlExtensionId,
            id: ExtensionStartupActions.TaskbarControlExtensionId);
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryHideTaskbarOnLaunch(
            new ExtensionsUiSettings { HideTaskbarOnLaunch = true });

        Assert.False(executed);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void TryExecuteLaunchAction_LoadedExtensionWithAction_ExecutesAndReportsApplicable()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var executed = ExtensionStartupActions.TryExecuteLaunchAction(
            ExtensionTestEnvironment.DefaultExtensionId,
            "echo",
            manager,
            out var applicable,
            out var error);

        Assert.True(applicable);
        Assert.True(executed);
        Assert.Equal("", error);
        Assert.Equal(["echo:1:0:0:0"], env.MarkerLines);
    }

    [Fact]
    public void TryExecuteLaunchAction_FailingAction_ReportsApplicableAndFailure()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager();
        manager.Load();

        var executed = ExtensionStartupActions.TryExecuteLaunchAction(
            ExtensionTestEnvironment.DefaultExtensionId,
            "fail",
            manager,
            out var applicable,
            out var error);

        Assert.True(applicable);
        Assert.False(executed);
        Assert.Contains("fail action threw", error);
    }

    [Fact]
    public void TryExecuteLaunchAction_DisabledOrMissingAction_IsNotApplicable()
    {
        env.WriteDefaultPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionTestEnvironment.DefaultExtensionId]);
        manager.Load();

        Assert.False(ExtensionStartupActions.TryExecuteLaunchAction(
            ExtensionTestEnvironment.DefaultExtensionId,
            "echo",
            manager,
            out var disabledApplicable,
            out var disabledError));
        Assert.False(disabledApplicable);
        Assert.Contains("禁用", disabledError);

        manager.SetEnabled(ExtensionTestEnvironment.DefaultExtensionId, true);
        Assert.False(ExtensionStartupActions.TryExecuteLaunchAction(
            ExtensionTestEnvironment.DefaultExtensionId,
            "missing-action",
            manager,
            out var missingApplicable,
            out var missingError));
        Assert.False(missingApplicable);
        Assert.Contains("missing-action", missingError);

        Assert.False(ExtensionStartupActions.TryExecuteLaunchAction(
            "missing.extension",
            "echo",
            manager,
            out var unknownApplicable,
            out var unknownError));
        Assert.False(unknownApplicable);
        Assert.Contains("missing.extension", unknownError);
        Assert.Empty(env.MarkerLines);
    }
}
