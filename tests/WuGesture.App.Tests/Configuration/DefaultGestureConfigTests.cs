namespace WuGesture.App.Tests;

public sealed class DefaultGestureConfigTests
{
    [Fact]
    public void Create_RulesIncludeCopyAndPasteAndExpectedDefaults()
    {
        var rules = DefaultGestureConfig.Create().Rules;

        Assert.Equal(8, rules.Count);
        Assert.Equal(
            ["返回", "前进", "复制", "粘贴", "关闭窗口", "最小化", "Enter", "最大化"],
            rules.Select(rule => rule.ActionName));
        Assert.All(rules, rule =>
        {
            Assert.Equal(GestureConfigContract.Scopes.Global, rule.Scope);
            Assert.Equal(GestureConfigContract.MouseButtons.Right, rule.MouseButton);
        });

        var copy = rules.Single(rule => rule.Pattern.SequenceEqual(["Up"]));
        Assert.Equal("复制", copy.ActionName);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, copy.Action.Type);
        Assert.Equal(["Control", "C"], copy.Action.Keys);

        var paste = rules.Single(rule => rule.Pattern.SequenceEqual(["Down"]));
        Assert.Equal("粘贴", paste.ActionName);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, paste.Action.Type);
        Assert.Equal(["Control", "V"], paste.Action.Keys);
    }

    [Fact]
    public void Create_EnablesOnlyRequestedDefaultEdgeActions()
    {
        var edgeActions = DefaultGestureConfig.Create().EdgeActions;

        Assert.Equal(28, edgeActions.Count);
        Assert.Equal(
            [
                "corner:top-left:",
                "corner:top-right:",
                "corner:bottom-left:",
                "friction:right:",
                "wheel:right:up",
                "wheel:right:down",
                "wheel:top:up",
                "wheel:top:down"
            ],
            edgeActions
                .Where(action => action.Enabled)
                .Select(action => $"{action.TriggerType}:{action.Location}:{action.WheelDirection}"));

        EdgeActionConfig Find(string triggerType, string location, string wheelDirection = "")
        {
            return edgeActions.Single(action =>
                action.TriggerType == triggerType &&
                action.Location == location &&
                action.WheelDirection == wheelDirection);
        }

        var topLeft = Find(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.TopLeft);
        Assert.True(topLeft.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, topLeft.Action.Type);
        Assert.Equal(["Win", "Tab"], topLeft.Action.Keys);

        var topRight = Find(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.TopRight);
        Assert.True(topRight.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, topRight.Action.Type);
        Assert.Equal(["Win", "Tab"], topRight.Action.Keys);

        var bottomLeft = Find(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.BottomLeft);
        Assert.True(bottomLeft.Enabled);
        Assert.Equal(["Win"], bottomLeft.Action.Keys);

        var bottomRight = Find(GestureConfigContract.EdgeTriggerTypes.Corner, GestureConfigContract.EdgeLocations.BottomRight);
        Assert.False(bottomRight.Enabled);
        Assert.Equal(["Win", "D"], bottomRight.Action.Keys);

        foreach (var location in new[]
        {
            GestureConfigContract.EdgeLocations.Left,
            GestureConfigContract.EdgeLocations.Top,
            GestureConfigContract.EdgeLocations.Bottom
        })
        {
            var friction = Find(GestureConfigContract.EdgeTriggerTypes.Friction, location);
            Assert.False(friction.Enabled);
            Assert.Empty(friction.Action.Keys);
        }

        var rightFriction = Find(GestureConfigContract.EdgeTriggerTypes.Friction, GestureConfigContract.EdgeLocations.Right);
        Assert.True(rightFriction.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Hotkey, rightFriction.Action.Type);
        Assert.Equal(["Control", "Shift", "Escape"], rightFriction.Action.Keys);

        foreach (var location in new[]
        {
            GestureConfigContract.EdgeLocations.Left,
            GestureConfigContract.EdgeLocations.Bottom
        })
        {
            foreach (var direction in new[]
            {
                GestureConfigContract.WheelDirections.Up,
                GestureConfigContract.WheelDirections.Down
            })
            {
                var wheel = Find(GestureConfigContract.EdgeTriggerTypes.Wheel, location, direction);
                Assert.False(wheel.Enabled);
                Assert.Empty(wheel.Action.Keys);
            }
        }

        var rightVolumeUp = Find(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Right, GestureConfigContract.WheelDirections.Up);
        Assert.True(rightVolumeUp.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Volume, rightVolumeUp.Action.Type);
        Assert.Equal(GestureConfigContract.Operations.Increase, rightVolumeUp.Action.Operation);
        Assert.Equal(2, rightVolumeUp.Action.Amount);

        var rightVolumeDown = Find(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Right, GestureConfigContract.WheelDirections.Down);
        Assert.True(rightVolumeDown.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Volume, rightVolumeDown.Action.Type);
        Assert.Equal(GestureConfigContract.Operations.Decrease, rightVolumeDown.Action.Operation);
        Assert.Equal(2, rightVolumeDown.Action.Amount);

        var topBrightnessUp = Find(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Top, GestureConfigContract.WheelDirections.Up);
        Assert.True(topBrightnessUp.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Brightness, topBrightnessUp.Action.Type);
        Assert.Equal(GestureConfigContract.Operations.Increase, topBrightnessUp.Action.Operation);
        Assert.Equal(5, topBrightnessUp.Action.Amount);

        var topBrightnessDown = Find(GestureConfigContract.EdgeTriggerTypes.Wheel, GestureConfigContract.EdgeLocations.Top, GestureConfigContract.WheelDirections.Down);
        Assert.True(topBrightnessDown.Enabled);
        Assert.Equal(GestureConfigContract.ActionTypes.Brightness, topBrightnessDown.Action.Type);
        Assert.Equal(GestureConfigContract.Operations.Decrease, topBrightnessDown.Action.Operation);
        Assert.Equal(5, topBrightnessDown.Action.Amount);

        var clicks = edgeActions
            .Where(action => action.TriggerType == GestureConfigContract.EdgeTriggerTypes.Click)
            .ToArray();
        Assert.Equal(12, clicks.Length);
        Assert.All(clicks, click =>
        {
            Assert.False(click.Enabled);
            Assert.Empty(click.Action.Keys);
        });
    }

    [Fact]
    public void Create_LevelOsdDisplayDurationDefaultsToThreeHundredMilliseconds()
    {
        var levelOsd = DefaultGestureConfig.Create().UiSettings.LevelOsd;

        Assert.Equal(300, new LevelOsdCardUiSettings().DisplayDurationMs);
        Assert.Equal(300, levelOsd.Volume.DisplayDurationMs);
        Assert.Equal(300, levelOsd.Brightness.DisplayDurationMs);
    }
}
