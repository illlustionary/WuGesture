using WuGesture.App.Configuration;
using WuGesture.App.Extensions;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class EdgeActionNameFormatterTests
{
    [Fact]
    public void GetDisplayName_PrefersUserProvidedName()
    {
        var config = CreateClickAction("  任务视图  ");

        Assert.Equal("任务视图", EdgeActionNameFormatter.GetDisplayName(config));
    }

    [Fact]
    public void GetDisplayName_FallsBackToActionDefaultName()
    {
        var config = CreateClickAction("");

        Assert.Equal("快捷键", EdgeActionNameFormatter.GetDisplayName(config));
    }

    [Fact]
    public void GetDisplayName_UsesLibraryNameAndDefaultsWhenCustomNameIsEmpty()
    {
        var config = CreateClickAction("   ");
        config.ActionId = "act_1";
        config.Action = TestData.Window("minimize");
        var context = new GestureActionNameContext(
            [new GestureActionDefinition { Id = "act_1", Name = "最小化窗口" }],
            []);

        Assert.Equal("最小化窗口", EdgeActionNameFormatter.GetDisplayName(config, context));

        config.ActionId = "missing";
        Assert.Equal("窗口：最小化", EdgeActionNameFormatter.GetDisplayName(config, context));
    }

    [Fact]
    public void GetDisplayName_PrefersExtensionDisplayNameFromContext()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension("test.extension", "hide");
        var context = new GestureActionNameContext(
            [],
            [
                new ExtensionSnapshot(
                    "test.extension",
                    "示例扩展",
                    "1.0.0",
                    "author",
                    "",
                    "MIT",
                    ExtensionStatus.Loaded,
                    true,
                    1,
                    "",
                    null,
                    [new ExtensionActionSnapshot("hide", "隐藏任务栏", null)])
            ]);

        Assert.Equal("隐藏任务栏", EdgeActionNameFormatter.GetDisplayName(config, context));
    }

    private static EdgeActionConfig CreateClickAction(string actionName)
    {
        return TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Click,
            GestureConfigContract.EdgeLocations.Right,
            mouseButton: GestureConfigContract.MouseButtons.Right,
            actionName: actionName);
    }

    [Fact]
    public void GetHintName_PrefersUserProvidedName()
    {
        var config = CreateClickAction("  任务视图  ");

        Assert.Equal("任务视图", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToHotkeySummary()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Hotkey("Win", "Tab");

        Assert.Equal("快捷键：Win + Tab", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToDefaultNameWhenActionIsEmpty()
    {
        var config = CreateClickAction("");

        Assert.Equal("快捷键", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToExtensionSummary()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension(" test.extension ", " hide ");

        Assert.Equal("扩展: test.extension/hide", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToExtensionIdentifierWhenExtensionFieldsAreIncomplete()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension("test.extension", "");

        Assert.Equal("扩展: test.extension/", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToExtensionActionWhenExtensionFieldsAreEmpty()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension(" ", " ");

        Assert.Equal("扩展动作", EdgeActionNameFormatter.GetHintName(config));
    }
}
