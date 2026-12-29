using System.Drawing;
using System.Drawing.Imaging;

namespace WuGesture.App.Tests;

[Collection("OverlayRendering")]
public sealed class LevelOsdClassicRowGapTests
{
    [Fact]
    public void ClassicRowGap_DefaultKeepsLegacyLayout_AndClampsToCardHeight()
    {
        var preset = new Rectangle(0, 0, 260, 120);

        Assert.Equal(24f, LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, 24), 3);
        Assert.Equal(0f, LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, 0), 3);
        // 预设高度 120u 时进度条下方至少保留 8u：最大行距 = 120 - 16 - 52 - 4 - 8 = 40u。
        Assert.Equal(40f, LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, 48), 3);
        // 越界值按契约范围 0–48 夹紧。
        Assert.Equal(0f, LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, -10), 3);
        Assert.Equal(40f, LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, 999), 3);
        // 默认布局：顶行 16–68、进度条 92–96、底部留白 24，与旧版一致。
        var trackTopDefault = 16f + 52f + LevelOsdRenderer.ComputeClassicRowGap(preset, 1f, 24);
        Assert.Equal(92f, trackTopDefault, 3);
        Assert.Equal(24f, 120f - trackTopDefault - 4f, 3);
    }

    [Fact]
    public void ClassicRowGap_ConvergesOnShortCards()
    {
        var shortCard = new Rectangle(0, 0, 260, 90);
        var gap = LevelOsdRenderer.ComputeClassicRowGap(shortCard, 1f, 48);

        Assert.Equal(10f, gap, 3);
        Assert.True(16f + 52f + gap + 4f <= 90f - 8f + 0.001f);
        Assert.Equal(0f, LevelOsdRenderer.ComputeClassicRowGap(new Rectangle(0, 0, 260, 70), 1f, 24));
    }

    [Fact]
    public void ClassicRenderer_DrawsDifferentlyWithDifferentRowGap()
    {
        var defaultGap = RenderLevelOsd("classic", 24, 100, 100, 260, 120);
        var tightGap = RenderLevelOsd("classic", 0, 100, 100, 260, 120);

        Assert.False(defaultGap.AsSpan().SequenceEqual(tightGap));
        Assert.True(CountOpaquePixels(RenderLevelOsdBitmap("classic", 24, 100, 100, 260, 120)) > 0);
    }

    [Theory]
    [InlineData("expressive", 292, 156)]
    [InlineData("fluent", 320, 64)]
    [InlineData("minimal", 312, 54)]
    [InlineData("segmented", 184, 144)]
    [InlineData("ring", 168, 168)]
    public void OtherStyles_IgnoreClassicRowGap(string theme, int width, int height)
    {
        var wide = RenderLevelOsd(theme, 24, 100, 100, width, height);
        var tight = RenderLevelOsd(theme, 0, 100, 100, width, height);

        Assert.True(wide.AsSpan().SequenceEqual(tight));
    }

    [Theory]
    [InlineData("classic", 260, 120)]
    [InlineData("expressive", 292, 156)]
    [InlineData("fluent", 320, 64)]
    [InlineData("minimal", 312, 54)]
    [InlineData("segmented", 184, 144)]
    [InlineData("ring", 168, 168)]
    public void TextAndIconScale_AffectAllStylesWithinBounds(string theme, int width, int height)
    {
        var normal = RenderLevelOsd(theme, 24, 100, 100, width, height);
        var large = RenderLevelOsd(theme, 24, 150, 150, width, height);
        var capped = RenderLevelOsd(theme, 24, 400, 400, width, height);
        var small = RenderLevelOsd(theme, 24, 25, 25, width, height);

        Assert.False(normal.AsSpan().SequenceEqual(large));
        Assert.False(normal.AsSpan().SequenceEqual(small));
        // 配置与滑块允许到 400%，渲染侧实际生效缩放上限 150%，避免溢出/严重重叠。
        Assert.True(large.AsSpan().SequenceEqual(capped));
        Assert.True(CountOpaquePixels(RenderLevelOsdBitmap(theme, 24, 400, 400, width, height)) > 0);
    }

    private static byte[] RenderLevelOsd(
        string theme,
        int classicRowGap,
        int textScale,
        int iconScale,
        int width,
        int height)
    {
        using var bitmap = RenderLevelOsdBitmap(theme, classicRowGap, textScale, iconScale, width, height);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static Bitmap RenderLevelOsdBitmap(
        string theme,
        int classicRowGap,
        int textScale,
        int iconScale,
        int width,
        int height)
    {
        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: 1f);
        renderer.ApplySettings(new LevelOsdUiSettings
        {
            Volume = new LevelOsdCardUiSettings
            {
                AppearanceTheme = theme,
                AutoWidth = true,
                ClassicRowGap = classicRowGap,
                TextScale = textScale,
                IconScale = iconScale,
                BackgroundOpacity = 100
            }
        });
        renderer.ApplyAppearance(new AppearanceUiSettings { UiStyle = "default", Theme = "light" });
        var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            renderer.RenderPreview(graphics, new Rectangle(0, 0, width, height), LevelOsdKind.Volume, 100);
        }

        return bitmap;
    }

    private static int CountOpaquePixels(Bitmap bitmap)
    {
        using (bitmap)
        {
            var count = 0;
            for (var y = 0; y < bitmap.Height; y++)
            {
                for (var x = 0; x < bitmap.Width; x++)
                {
                    if (bitmap.GetPixel(x, y).A > 0)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
