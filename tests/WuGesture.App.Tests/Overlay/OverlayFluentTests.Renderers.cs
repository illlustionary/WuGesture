using System.Drawing;

namespace WuGesture.App.Tests;

public sealed partial class OverlayFluentTests
{
    [Fact]
    public void FluentLevelOsdRenderer_UsesPresetSizeAndPresetRadius()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true }
        });
        Assert.Equal((320, 64), renderer.GetEffectiveSize());

        var bounds = new Rectangle(0, 0, 320, 64);
        Assert.Equal(14f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));

        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true, CornerRadius = 12 }
        });
        Assert.Equal(12f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));
    }

    [Fact]
    public void FluentGestureHintRenderer_UsesDefaultHeightPercentAndPresetRadius()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = "fluent" });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);

        // 默认高度百分比 5：600 高工作区约 30px，不再被造型预设高度 48 吞掉。
        Assert.Equal(30, bounds.Height);
        Assert.Equal(8f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent));
        Assert.True(bounds.Width >= 140);
    }

    [Fact]
    public void FluentPreview_MatchesFinalSizeAndDrawsInsideBounds()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = "fluent", AutoWidth = true }
        });
        renderer.ApplyAppearance(CreateAppearance(uiStyle: "fluent", theme: "light"));
        var workArea = new Rectangle(0, 0, 1920, 1040);
        var previewBounds = renderer.ComputePreviewBounds(workArea, workArea, 0, 0);
        Assert.Equal(new Size(320, 64), previewBounds.Size);

        using var bitmap = new Bitmap(workArea.Width, workArea.Height);
        using var graphics = Graphics.FromImage(bitmap);
        renderer.RenderPreview(graphics, previewBounds, LevelOsdKind.Volume, 72);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(previewBounds, 4, 4)) > 0);
        var shadowPadding = renderer.GetShadowPadding(LevelOsdKind.Volume);
        Assert.Equal(0, CountNonTransparentPixels(bitmap, new Rectangle(0, 0, workArea.Width, previewBounds.Top - shadowPadding)));
    }

    [Theory]
    [InlineData("segmented", 184, 144)]
    [InlineData("ring", 168, 168)]
    public void NewOsdStyles_PreviewMatchesPresetSizeAndDrawsInsideBounds(string theme, int width, int height)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings { AppearanceTheme = theme, AutoWidth = true }
        });
        renderer.ApplyAppearance(CreateAppearance(uiStyle: "default", theme: "light"));
        var workArea = new Rectangle(0, 0, 1920, 1040);
        var previewBounds = renderer.ComputePreviewBounds(workArea, workArea, 0, 0);
        Assert.Equal(new Size(width, height), previewBounds.Size);

        using var bitmap = new Bitmap(workArea.Width, workArea.Height);
        using var graphics = Graphics.FromImage(bitmap);
        renderer.RenderPreview(graphics, previewBounds, LevelOsdKind.Volume, 72);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(previewBounds, 4, 4)) > 0);
        var shadowPadding = renderer.GetShadowPadding(LevelOsdKind.Volume);
        Assert.Equal(0, CountNonTransparentPixels(bitmap, new Rectangle(0, 0, workArea.Width, previewBounds.Top - shadowPadding)));
    }

    [Theory]
    [InlineData("segmented")]
    [InlineData("ring")]
    public void GestureHintRenderer_FallsBackToClassicForOsdOnlyThemes(string theme)
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = theme });
        renderer.Show("切换上一个标签页", new Point(400, 300), autoHide: false, "↗");
        var bounds = renderer.ResolveBounds(graphics, Screen, Screen);

        Assert.Equal(30, bounds.Height);
        renderer.RenderPreview(graphics, bounds);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(bounds, 4, 4)) > 0);
    }

    [Fact]
    public void FluentHintRenderer_PreviewBoundsAndFinalBoundsShareSize()
    {
        using var bitmap = new Bitmap(Screen.Width, Screen.Height);
        using var graphics = Graphics.FromImage(bitmap);
        using var renderer = new GestureHintRenderer(() => { }, () => { });
        renderer.ApplySettings(new GestureHintUiSettings { AppearanceTheme = "follow" });
        renderer.ApplyAppearance(CreateAppearance(uiStyle: "fluent", theme: "light"));
        renderer.Show("触发的规则", new Point(400, 300), autoHide: false, "↗");
        var finalBounds = renderer.ResolveBounds(graphics, Screen, Screen);
        var previewBounds = renderer.ResolvePreviewBounds(graphics, Screen, Screen, 0, 0);

        Assert.Equal(finalBounds.Size, previewBounds.Size);
        renderer.RenderPreview(graphics, previewBounds);
        Assert.True(CountNonTransparentPixels(bitmap, Rectangle.Inflate(previewBounds, 4, 4)) > 0);
    }
}
