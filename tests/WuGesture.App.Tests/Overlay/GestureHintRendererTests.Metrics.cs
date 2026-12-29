using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class GestureHintRendererTests
{
    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HorizontalPaddingExpandsWidth(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        const string title = "切换上一个标签页水平内边距测试";

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = 4,
            ShowGesturePath = false
        });
        renderer.Show(title, new Point(400, 300), autoHide: false);
        var narrow = renderer.ResolveBounds(graphics, Screen, Screen);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            HorizontalPadding = 36,
            ShowGesturePath = false
        });
        renderer.Show(title, new Point(400, 300), autoHide: false);
        var wide = renderer.ResolveBounds(graphics, Screen, Screen);

        // 左右各增加 32 DIP，总宽度至少增加 60（留出取整容差）。
        Assert.True(
            wide.Width >= narrow.Width + 60,
            $"theme={theme} narrow={narrow.Width} wide={wide.Width}");
    }

    [Fact]
    public void Draw_HorizontalPaddingMovesTextInsideBounds()
    {
        const string title = "测试水平内边距";
        var narrowBounds = RenderRuleHint("classic", 4, title, out var narrowMinTextX);
        var wideBounds = RenderRuleHint("classic", 40, title, out var wideMinTextX);

        var narrowInset = narrowMinTextX - narrowBounds.Left;
        var wideInset = wideMinTextX - wideBounds.Left;

        Assert.True(narrowInset >= 0, $"narrow inset={narrowInset} bounds={narrowBounds}");
        Assert.True(wideInset >= 30, $"wide inset={wideInset} bounds={wideBounds}");
        Assert.True(wideInset > narrowInset, $"narrow inset={narrowInset} wide inset={wideInset}");
    }

    [Theory]
    [InlineData("classic", true)]
    [InlineData("expressive", false)]
    [InlineData("fluent", true)]
    [InlineData("minimal", true)]
    public void Draw_HorizontalPaddingIsBalancedOnBothSides(string theme, bool showGesturePath)
    {
        const int padding = 20;
        const string title = "切换上一个标签页水平内边距测试";
        var bounds = RenderHintInkBounds(
            theme,
            title,
            showGesturePath ? "↗" : null,
            showGesturePath,
            padding,
            out var minTextX,
            out var maxTextX);

        var leftInset = minTextX - bounds.Left;
        var rightInset = (bounds.Right - 1) - maxTextX;

        // 左右内边距应都贴近配置值，仅保留字形自身边距的少量误差，右侧不再明显更宽。
        Assert.InRange(leftInset, padding - 1, padding + 4);
        Assert.InRange(rightInset, padding - 1, padding + 5);
        Assert.True(
            Math.Abs(leftInset - rightInset) <= 5,
            $"theme={theme} left={leftInset} right={rightInset} bounds={bounds}");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HeightPercentProducesMonotonicHeightAcrossRange(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        var percents = new[] { 2, 5, 10, 15, 20, 25 };
        var heights = new List<int>();

        foreach (var percent in percents)
        {
            renderer.ApplySettings(new GestureHintUiSettings
            {
                AppearanceTheme = theme,
                HeightPercent = percent
            });
            renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
            heights.Add(renderer.ResolveBounds(graphics, Screen, workArea).Height);
        }

        for (var index = 1; index < heights.Count; index++)
        {
            Assert.True(
                heights[index] > heights[index - 1],
                $"theme={theme} percent={percents[index]} height={heights[index]} previous={heights[index - 1]}");
        }

        // 默认高度百分比 5 与显式 5 一致，约等于工作区高度的 5%。
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var defaultHeight = renderer.ResolveBounds(graphics, Screen, workArea).Height;
        Assert.Equal(heights[1], defaultHeight);
        Assert.InRange(defaultHeight, 50, 58);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    public void ResolveBounds_HeightPercentClampsToTwoThroughTwentyFive(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);

        int ResolveHeight(int percent)
        {
            renderer.ApplySettings(new GestureHintUiSettings
            {
                AppearanceTheme = theme,
                HeightPercent = percent
            });
            renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
            return renderer.ResolveBounds(graphics, Screen, workArea).Height;
        }

        Assert.Equal(ResolveHeight(2), ResolveHeight(1));
        Assert.Equal(ResolveHeight(25), ResolveHeight(26));
        Assert.Equal(ResolveHeight(25), ResolveHeight(99));
    }

    [Theory]
    [InlineData("classic", 16f)]
    [InlineData("expressive", 32f)]
    [InlineData("fluent", 8f)]
    public void ResolveCornerRadius_FollowPresetUsesPresetRadius(string theme, float expected)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = theme,
            CornerRadiusFollowPreset = true,
            CornerRadius = 60f,
            HeightPercent = 20
        });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var bounds = renderer.ResolveBounds(graphics, Screen, workArea);

        Assert.Equal(expected, renderer.ResolveCornerRadius(bounds, renderer.ResolveCardStyle()), 3);
    }

    [Fact]
    public void ResolveCornerRadius_CustomValueUsesConfiguredRadiusIncludingZero()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        var workArea = new Rectangle(0, 0, 1920, 1080);
        var bounds = new Rectangle(0, 0, 300, 100);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            CornerRadiusFollowPreset = false,
            CornerRadius = 42f
        });
        Assert.Equal(42f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);

        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "classic",
            CornerRadiusFollowPreset = false,
            CornerRadius = 0f
        });
        Assert.Equal(0f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);

        // 旧配置 0 哨兵归一化为跟随预设；极简胶囊仍为高度一半。
        renderer.ApplySettings(new GestureHintUiSettings
        {
            AppearanceTheme = "minimal",
            CornerRadius = 0f,
            HeightPercent = 20
        });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false);
        var minimalBounds = renderer.ResolveBounds(graphics, Screen, workArea);
        Assert.Equal(minimalBounds.Height / 2f, renderer.ResolveCornerRadius(minimalBounds, OverlayCardStyle.Minimal), 3);
    }
}
