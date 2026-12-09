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
        return new EdgeActionConfig
        {
            TriggerType = GestureConfigContract.EdgeTriggerTypes.Click,
            Location = GestureConfigContract.EdgeLocations.Right,
            MouseButton = GestureConfigContract.MouseButtons.Right,
            ActionName = actionName
        };
    }
}
