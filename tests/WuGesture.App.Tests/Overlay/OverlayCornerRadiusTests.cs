using System.Drawing;
using System.Drawing.Imaging;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class OverlayCornerRadiusTests
{
    [Theory]
    [InlineData("classic", 20f)]
    [InlineData("expressive", 28f)]
    [InlineData("fluent", 14f)]
    [InlineData("segmented", 28f)]
    [InlineData("ring", 40f)]
    public void LevelOsd_FollowPresetUsesPresetRadius(string theme, float expected)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = theme,
                CornerRadiusFollowPreset = true,
                CornerRadius = 60
            }
        });
        var bounds = new Rectangle(0, 0, 300, 120);
        var style = renderer.ResolveCardStyle();

        Assert.Equal(expected, renderer.ResolveCornerRadius(bounds, style), 3);
    }

    [Fact]
    public void LevelOsd_FollowPresetMinimalIsCapsule()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "minimal",
                CornerRadiusFollowPreset = true,
                CornerRadius = 60
            }
        });
        var bounds = new Rectangle(0, 0, 300, 64);

        Assert.Equal(bounds.Height / 2f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Minimal), 3);
    }

    [Fact]
    public void LevelOsd_CustomRadiusUsesConfiguredValueIncludingZero()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        var bounds = new Rectangle(0, 0, 300, 120);

        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                CornerRadiusFollowPreset = false,
                CornerRadius = 42
            }
        });
        Assert.Equal(42f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);

        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "classic",
                CornerRadiusFollowPreset = false,
                CornerRadius = 0
            }
        });
        Assert.Equal(0f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Classic), 3);
    }

    [Fact]
    public void LevelOsd_LegacyZeroRadiusNormalizesToFollowPreset()
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = "fluent",
                CornerRadiusFollowPreset = null,
                CornerRadius = 0
            }
        });
        var bounds = new Rectangle(0, 0, 320, 64);

        Assert.Equal(14f, renderer.ResolveCornerRadius(bounds, OverlayCardStyle.Fluent), 3);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("expressive")]
    [InlineData("fluent")]
    [InlineData("minimal")]
    [InlineData("segmented")]
    [InlineData("ring")]
    public void LevelOsd_CustomZeroRadiusRendersSharpCorners(string theme)
    {
        var sharp = RenderLevelOsd(theme, followPreset: false, cornerRadius: 0);
        var rounded = RenderLevelOsd(theme, followPreset: true, cornerRadius: 0);

        Assert.False(sharp.AsSpan().SequenceEqual(rounded), $"theme={theme} expected sharp corner pixels to differ");
    }

    private static byte[] RenderLevelOsd(string theme, bool followPreset, int cornerRadius)
    {
        using var bitmap = new Bitmap(300, 120);
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = theme,
                AutoWidth = true,
                CornerRadiusFollowPreset = followPreset,
                CornerRadius = cornerRadius,
                BackgroundOpacity = 100
            }
        });
        renderer.ApplyAppearance(new AppearanceUiSettings { UiStyle = "default", Theme = "light" });
        using (var graphics = Graphics.FromImage(bitmap))
        {
            renderer.RenderPreview(graphics, new Rectangle(0, 0, 300, 120), LevelOsdKind.Volume, 100);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}
