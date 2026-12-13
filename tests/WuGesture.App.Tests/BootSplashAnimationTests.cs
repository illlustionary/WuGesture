namespace WuGesture.App.Tests;

public sealed class BootSplashAnimationTests
{
    [Fact]
    public void Progress_ClampsToTheRequestedWindow()
    {
        Assert.Equal(0, BootSplashAnimation.Progress(50, 100, 200));
        Assert.Equal(0.5, BootSplashAnimation.Progress(200, 100, 200), 6);
        Assert.Equal(1, BootSplashAnimation.Progress(500, 100, 200));
        Assert.Equal(0, BootSplashAnimation.Progress(500, 100, 0));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(0.5, 0.875)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void EaseOutCubic_StaysWithinZeroAndOne(double input, double expected)
    {
        Assert.Equal(expected, BootSplashAnimation.EaseOutCubic(input), 6);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.5, 0.5)]
    [InlineData(1, 1)]
    public void EaseInOutCubic_PassesThroughTheEndpoints(double input, double expected)
    {
        Assert.Equal(expected, BootSplashAnimation.EaseInOutCubic(input), 6);
    }

    [Fact]
    public void EaseOutBack_OvershootsThenSettles()
    {
        var overshoot = BootSplashAnimation.EaseOutBack(0.7);

        Assert.True(overshoot > 1);
        Assert.Equal(0, BootSplashAnimation.EaseOutBack(0), 6);
        Assert.Equal(1, BootSplashAnimation.EaseOutBack(1), 6);
    }

    [Fact]
    public void FadeProgress_OnlyStartsOnceADismissMomentExists()
    {
        Assert.Equal(0, BootSplashAnimation.FadeProgress(5000, -1), 6);
        Assert.Equal(0, BootSplashAnimation.FadeProgress(5000, 5000), 6);
        Assert.Equal(0.5, BootSplashAnimation.FadeProgress(
            5000 + (BootSplashAnimation.FadeDurationMs / 2),
            5000), 6);
        Assert.Equal(1, BootSplashAnimation.FadeProgress(
            5000 + (BootSplashAnimation.FadeDurationMs * 3),
            5000), 6);
    }

    [Fact]
    public void Timeline_KeepsTheAnimationFromFlickering()
    {
        // 入场至少要看得清，淡出太短会让整个启动动画像"闪一下"。
        Assert.True(BootSplashAnimation.IntroDurationMs >= 1000);
        Assert.True(BootSplashAnimation.FadeDurationMs >= 500);
    }

    [Fact]
    public void LogoGeometry_UsesTheCoordinatesFromTheIcon()
    {
        // 每个路径都是从 wu.svg 抄下来的折线，点数和包围盒用来防止重新抄写时漏点。
        Assert.Equal(61, BootSplashLogo.Letter.PointCount);
        Assert.Equal([3, 3, 28], BootSplashLogo.Accents.Select(path => path.PointCount).ToArray());

        var bounds = BootSplashLogo.LetterBounds;
        Assert.Equal(81.8, bounds.Left, 2);
        Assert.Equal(422.95, bounds.Right, 2);
        Assert.Equal(160.43, bounds.Top, 2);
        Assert.Equal(354.8, bounds.Bottom, 2);
    }
}
