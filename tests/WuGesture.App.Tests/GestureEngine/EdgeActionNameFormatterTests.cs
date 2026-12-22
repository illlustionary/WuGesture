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
    public void GetDisplayName_FallsBackToTriggerDescription()
    {
        var config = CreateClickAction("");

        Assert.Equal("边缘点击 右边 右键", EdgeActionNameFormatter.GetDisplayName(config));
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

        Assert.Equal("Win + Tab", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToTriggerDescriptionWhenActionIsEmpty()
    {
        var config = CreateClickAction("");

        Assert.Equal("边缘点击 右边 右键", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToExtensionSummary()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension(" test.extension ", " hide ");

        Assert.Equal("扩展: test.extension/hide", EdgeActionNameFormatter.GetHintName(config));
    }

    [Fact]
    public void GetHintName_FallsBackToTriggerDescriptionWhenExtensionFieldsAreIncomplete()
    {
        var config = CreateClickAction("");
        config.Action = TestData.Extension("test.extension", "");

        Assert.Equal("边缘点击 右边 右键", EdgeActionNameFormatter.GetHintName(config));
    }
}
