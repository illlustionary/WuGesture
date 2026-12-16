using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class WheelGestureControllerTests
{
    [Fact]
    public void Accumulate_WaitsForAWholeNotch()
    {
        var controller = new WheelGestureController();

        Assert.Null(controller.Accumulate(60));
        var burst = controller.Accumulate(60);

        Assert.NotNull(burst);
        Assert.Equal(GestureWheelDirection.Up, burst!.Value.Direction);
        Assert.Equal(1, burst.Value.Count);
    }

    [Fact]
    public void Accumulate_KeepsTheSubNotchRemainder()
    {
        var controller = new WheelGestureController();

        Assert.Null(controller.Accumulate(100));
        var burst = controller.Accumulate(80);
        Assert.Equal(1, burst!.Value.Count);

        Assert.Null(controller.Accumulate(59));
        var next = controller.Accumulate(1);
        Assert.Equal(1, next!.Value.Count);
    }

    [Fact]
    public void Accumulate_ResetsTheRemainderWhenTheDirectionFlips()
    {
        var controller = new WheelGestureController();
        Assert.Null(controller.Accumulate(100));

        var burst = controller.Accumulate(-120);

        Assert.Equal(GestureWheelDirection.Down, burst!.Value.Direction);
        Assert.Equal(1, burst.Value.Count);
    }

    [Fact]
    public void Accumulate_CapsOneBurstAtFiveNotches()
    {
        var controller = new WheelGestureController();

        var burst = controller.Accumulate(GestureRuntimeDefaults.WheelNotchDelta * 9);

        Assert.Equal(5, burst!.Value.Count);
    }

    [Fact]
    public void Accumulate_IgnoresZeroDelta()
    {
        Assert.Null(new WheelGestureController().Accumulate(0));
    }

    [Fact]
    public void Lock_FreezesTheFirstPatternAndIgnoresLaterOnes()
    {
        var controller = new WheelGestureController();
        var first = new List<GestureDirection> { GestureDirection.Up };
        var second = new List<GestureDirection> { GestureDirection.Down };

        Assert.False(controller.HasLockedPattern);
        Assert.Equal(second, controller.ResolveOrRecognize(second));

        controller.Lock(first);
        controller.Lock(second);

        Assert.True(controller.HasLockedPattern);
        Assert.Equal(first, controller.ResolveOrRecognize(second));

        // 锁定的是副本，调用方后续修改原列表不会改变已冻结的路径。
        first.Add(GestureDirection.Left);
        Assert.Single(controller.ResolveOrRecognize(second));
    }

    [Fact]
    public void Reset_ClearsTheAccumulatorLockAndReleaseRule()
    {
        var controller = new WheelGestureController();
        var rule = new GestureRule([], "global", "动作", new HotkeyAction([Keys.A]));
        Assert.NotNull(controller.Accumulate(GestureRuntimeDefaults.WheelNotchDelta));
        controller.Lock([GestureDirection.Up]);
        controller.ReleaseRule = rule;

        controller.Reset();

        Assert.False(controller.HasLockedPattern);
        Assert.Null(controller.ReleaseRule);
        // 余量同样被清空：复位后必须重新攒满一格。
        Assert.Null(controller.Accumulate(GestureRuntimeDefaults.WheelNotchDelta - 1));
    }
}
