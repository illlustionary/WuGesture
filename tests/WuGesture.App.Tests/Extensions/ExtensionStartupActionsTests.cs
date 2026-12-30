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

    private const string TaskbarEntryType = "WuGesture.ExtensionTestFixtures.TaskbarControlTestExtension";

    private void WriteTaskbarPlugin()
    {
        env.WriteDefaultPlugin(
            folderName: ExtensionStartupActions.TaskbarControlExtensionId,
            id: ExtensionStartupActions.TaskbarControlExtensionId,
            entryType: TaskbarEntryType);
    }

    [Fact]
    public void TryApplyStartupTaskbarState_NotHidden_DoesNothing()
    {
        WriteTaskbarPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryApplyStartupTaskbarState(new ExtensionsUiSettings());

        Assert.False(executed);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void TryApplyStartupTaskbarState_Hidden_ExecutesHideAction()
    {
        WriteTaskbarPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryApplyStartupTaskbarState(
            new ExtensionsUiSettings { TaskbarHidden = true });

        Assert.True(executed);
        Assert.Equal(["hide"], env.MarkerLines);
    }

    [Fact]
    public void TryApplyStartupTaskbarState_WithoutManagerOrExtension_SkipsGracefully()
    {
        var settings = new ExtensionsUiSettings { TaskbarHidden = true };
        Assert.False(ExtensionStartupActions.TryApplyStartupTaskbarState(settings));

        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;
        Assert.False(ExtensionStartupActions.TryApplyStartupTaskbarState(settings));
    }

    [Fact]
    public void TryApplyStartupTaskbarState_ExtensionWithoutHideAction_SkipsGracefully()
    {
        env.WriteDefaultPlugin(
            folderName: ExtensionStartupActions.TaskbarControlExtensionId,
            id: ExtensionStartupActions.TaskbarControlExtensionId);
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryApplyStartupTaskbarState(
            new ExtensionsUiSettings { TaskbarHidden = true });

        Assert.False(executed);
        Assert.Empty(env.MarkerLines);
    }

    [Fact]
    public void TryRestoreTaskbar_LoadedExtension_ExecutesShowAction()
    {
        WriteTaskbarPlugin();
        using var manager = env.CreateManager();
        manager.Load();
        ExtensionRuntime.Manager = manager;

        var executed = ExtensionStartupActions.TryRestoreTaskbar("disabled");

        Assert.True(executed);
        Assert.Equal(["show"], env.MarkerLines);
    }

    [Fact]
    public void TryRestoreTaskbar_DisabledOrWithoutManager_SkipsGracefully()
    {
        Assert.False(ExtensionStartupActions.TryRestoreTaskbar("exit"));

        WriteTaskbarPlugin();
        using var manager = env.CreateManager(initiallyDisabledIds: [ExtensionStartupActions.TaskbarControlExtensionId]);
        manager.Load();
        ExtensionRuntime.Manager = manager;

        Assert.False(ExtensionStartupActions.TryRestoreTaskbar("exit"));
        Assert.Empty(env.MarkerLines);
    }

    [Theory]
    [InlineData("hide", true, true)]
    [InlineData(" HIDE ", true, true)]
    [InlineData("show", false, true)]
    [InlineData("echo", false, false)]
    [InlineData("", false, false)]
    public void TryMapTaskbarHiddenState_MapsHideAndShowOnly(string actionId, bool expectedHidden, bool expectedMapped)
    {
        var mapped = ExtensionStartupActions.TryMapTaskbarHiddenState(actionId, out var hidden);

        Assert.Equal(expectedMapped, mapped);
        Assert.Equal(expectedHidden, hidden);
    }

    [Theory]
    [InlineData("wugesture.taskbar-control", true)]
    [InlineData(" WUGESTURE.TASKBAR-CONTROL ", true)]
    [InlineData("test.extension", false)]
    [InlineData("", false)]
    public void IsTaskbarControlExtension_MatchesIgnoringCaseAndWhitespace(string extensionId, bool expected)
    {
        Assert.Equal(expected, ExtensionStartupActions.IsTaskbarControlExtension(extensionId));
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
