namespace WuGesture.App.Tests;

public sealed class BootSplashPlacementTests
{
    private const int SideAt96Dpi = 212;

    [Fact]
    public void Calculate_CentersWindowInPhysicalBoundsAt96Dpi()
    {
        var bounds = new Rectangle(0, 0, 1920, 1080);

        var layout = BootSplashPlacement.Calculate(bounds, 96);

        Assert.Equal(new Size(SideAt96Dpi, SideAt96Dpi), layout.Size);
        Assert.Equal(new Point(854, 434), layout.Location);
        Assert.Equal(960, layout.Location.X + (layout.Size.Width / 2.0));
        Assert.Equal(540, layout.Location.Y + (layout.Size.Height / 2.0));
    }

    [Fact]
    public void Calculate_CentersInPhysicalBounds_IgnoringTaskbarWorkingArea()
    {
        // 底部任务栏会把 WorkingArea 中心抬高；启动窗口仍以物理 Bounds 中心为准。
        var bounds = new Rectangle(0, 0, 1920, 1080);
        var workingArea = new Rectangle(0, 0, 1920, 1032);

        var layout = BootSplashPlacement.Calculate(bounds, 96);

        var windowCenterY = layout.Location.Y + (layout.Size.Height / 2.0);
        var workingAreaCenterY = workingArea.Top + (workingArea.Height / 2.0);
        Assert.Equal(bounds.Top + (bounds.Height / 2.0), windowCenterY);
        Assert.NotEqual(workingAreaCenterY, windowCenterY);
        Assert.Equal(434, layout.Location.Y);
    }

    [Theory]
    [InlineData(-1920, 0, 1920, 1080, -1066, 434)]
    [InlineData(0, -1080, 1920, 1080, 854, -646)]
    [InlineData(-2560, -1440, 2560, 1440, -1386, -826)]
    public void Calculate_AllowsNegativeCoordinatesOnSecondaryMonitors(
        int left,
        int top,
        int width,
        int height,
        int expectedX,
        int expectedY)
    {
        var bounds = new Rectangle(left, top, width, height);
        var layout = BootSplashPlacement.Calculate(bounds, 96);

        Assert.Equal(new Point(expectedX, expectedY), layout.Location);
        Assert.Equal(bounds.Left + (bounds.Width / 2.0), layout.Location.X + (layout.Size.Width / 2.0));
        Assert.Equal(bounds.Top + (bounds.Height / 2.0), layout.Location.Y + (layout.Size.Height / 2.0));
    }

    [Theory]
    [InlineData(96, 212)]
    [InlineData(108, 239)] // 238.5 按半点远离零取整为 239
    [InlineData(120, 265)]
    [InlineData(144, 318)]
    [InlineData(192, 424)]
    public void GetWindowSide_ScalesDipSizeWithDpiAndRoundsHalfAwayFromZero(int dpi, int expectedSide)
    {
        Assert.Equal(expectedSide, BootSplashPlacement.GetWindowSide(dpi));
    }

    [Theory]
    [InlineData(120, 265, 827, 407)]
    [InlineData(144, 318, 801, 381)]
    [InlineData(192, 424, 748, 328)]
    public void Calculate_ResizesForTargetDpiAndKeepsWindowCentered(
        int dpi,
        int expectedSide,
        int expectedX,
        int expectedY)
    {
        var bounds = new Rectangle(0, 0, 1920, 1080);

        var layout = BootSplashPlacement.Calculate(bounds, dpi);

        Assert.Equal(new Size(expectedSide, expectedSide), layout.Size);
        Assert.Equal(new Point(expectedX, expectedY), layout.Location);
        Assert.InRange(layout.Location.X + (layout.Size.Width / 2.0), 959.5, 960.5);
        Assert.InRange(layout.Location.Y + (layout.Size.Height / 2.0), 539.5, 540.5);
    }

    [Theory]
    [InlineData(2560, 1440, 1174, 614)]
    [InlineData(1366, 768, 577, 278)]
    [InlineData(1280, 720, 534, 254)]
    [InlineData(3840, 2160, 1814, 974)]
    public void Calculate_CentersAcrossDifferentScreenSizes(int width, int height, int expectedX, int expectedY)
    {
        var bounds = new Rectangle(0, 0, width, height);

        var layout = BootSplashPlacement.Calculate(bounds, 96);

        Assert.Equal(new Point(expectedX, expectedY), layout.Location);
        Assert.InRange(
            layout.Location.X + (layout.Size.Width / 2.0),
            (width / 2.0) - 0.5,
            (width / 2.0) + 0.5);
        Assert.InRange(
            layout.Location.Y + (layout.Size.Height / 2.0),
            (height / 2.0) - 0.5,
            (height / 2.0) + 0.5);
    }

    [Fact]
    public void Calculate_DoesNotClampWhenTheScreenIsSmallerThanTheSplash()
    {
        var bounds = new Rectangle(0, 0, 101, 100);

        var layout = BootSplashPlacement.Calculate(bounds, 96);

        // 剩余奇偶像素向下取整（不向零截断），窗口中心与屏幕中心误差不超过 0.5px，且不被夹回 0。
        Assert.Equal(new Point(-56, -56), layout.Location);
        Assert.InRange(
            layout.Location.X + (layout.Size.Width / 2.0),
            bounds.Left + (bounds.Width / 2.0) - 0.5,
            bounds.Left + (bounds.Width / 2.0) + 0.5);
        Assert.InRange(
            layout.Location.Y + (layout.Size.Height / 2.0),
            bounds.Top + (bounds.Height / 2.0) - 0.5,
            bounds.Top + (bounds.Height / 2.0) + 0.5);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-96)]
    public void Calculate_Uses96DpiFallbackForNonPositiveDpi(int dpi)
    {
        var layout = BootSplashPlacement.Calculate(new Rectangle(0, 0, 1920, 1080), dpi);

        Assert.Equal(new Size(SideAt96Dpi, SideAt96Dpi), layout.Size);
        Assert.Equal(new Point(854, 434), layout.Location);
    }
}
