using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureDpiScaleTests
{
    [Theory]
    [InlineData(96, 1.0)]
    [InlineData(144, 1.5)]
    [InlineData(192, 2.0)]
    [InlineData(0, 1.0)]
    [InlineData(-96, 1.0)]
    [InlineData(1, 0.5)]
    [InlineData(48, 0.5)]
    [InlineData(384, 4.0)]
    [InlineData(960, 4.0)]
    public void FromDpi_ConvertsDpiToClampedScale(int dpi, double expected)
    {
        Assert.Equal(expected, GestureDpiScale.FromDpi(dpi), precision: 6);
    }
}
