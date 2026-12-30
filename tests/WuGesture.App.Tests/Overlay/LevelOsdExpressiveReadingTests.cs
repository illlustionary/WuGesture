using System.Drawing;
using System.Drawing.Text;
using System.Globalization;

namespace WuGesture.App.Tests;

/// <summary>
/// Expressive OSD 读数回归测试：数字与 % 必须完整绘制，不能被默认 StringFormat 的内边距裁掉。
/// </summary>
[Collection("OverlayRendering")]
public sealed class LevelOsdExpressiveReadingTests
{
    [Theory]
    [InlineData("volume")]
    [InlineData("brightness")]
    public void ExpressiveReading_RendersEveryDigitAndPercentForSingleAndMultiDigitValues(string kindName)
    {
        var kind = ResolveKind(kindName);
        foreach (var value in Enumerable.Range(0, 11).Concat([72, 100]))
        {
            AssertExpressiveReadingComplete(kind, value, dpi: 1f);
        }
    }

    [Theory]
    [InlineData("volume", 1.25f)]
    [InlineData("volume", 1.5f)]
    [InlineData("brightness", 1.25f)]
    [InlineData("brightness", 1.5f)]
    public void ExpressiveReading_RemainsCompleteAcrossDpiScales(string kindName, float dpi)
    {
        var kind = ResolveKind(kindName);
        foreach (var value in new[] { 5, 72, 100 })
        {
            AssertExpressiveReadingComplete(kind, value, dpi);
        }
    }

    private static LevelOsdKind ResolveKind(string kindName)
    {
        return kindName == "brightness" ? LevelOsdKind.Brightness : LevelOsdKind.Volume;
    }

    private static void AssertExpressiveReadingComplete(LevelOsdKind kind, int value, float dpi)
    {
        var width = (int)Math.Round(OverlayMetrics.ExpressiveWidth * dpi);
        var height = (int)Math.Round(OverlayMetrics.ExpressiveHeight * dpi);
        var bounds = new Rectangle(20, 20, width, height);
        var card = new LevelOsdCardUiSettings
        {
            AppearanceTheme = "expressive",
            AutoWidth = true,
            BackgroundColor = "#00FF00",
            BackgroundOpacity = 100,
            TextColor = "#FFFFFF",
            ShadowOpacity = 0
        };

        using var renderer = new LevelOsdRenderer(() => { }, () => { }, dpiScale: dpi);
        renderer.ApplySettings(new LevelOsdUiSettings { Volume = card, Brightness = card });
        using var bitmap = new Bitmap(bounds.Right + 20, bounds.Bottom + 20);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        renderer.RenderPreview(graphics, bounds, kind, value);

        var unit = dpi;
        var numberText = value.ToString(CultureInfo.InvariantCulture);
        using var numberFont = OverlayMetrics.CreateOverlayFont("Segoe UI", 40f * unit, FontStyle.Regular);
        using var unitFont = OverlayMetrics.CreateOverlayFont("Segoe UI", 18f * unit, FontStyle.Regular);
        using var measureFormat = (StringFormat)StringFormat.GenericTypographic.Clone();
        measureFormat.FormatFlags |= StringFormatFlags.NoWrap;

        var numberWidth = graphics.MeasureString(numberText, numberFont, PointF.Empty, measureFormat).Width;
        var unitWidth = graphics.MeasureString("%", unitFont, PointF.Empty, measureFormat).Width;
        var gap = Math.Max(1f, 2f * unit);
        var readingRight = bounds.Right - (24f * unit);
        var readingTop = bounds.Top + (20f * unit);
        var readingBottom = bounds.Top + (76f * unit);
        var startX = readingRight - (numberWidth + gap + unitWidth);
        var unitLeft = startX + numberWidth + gap;

        var cumulative = startX;
        foreach (var character in numberText)
        {
            var charWidth = graphics.MeasureString(character.ToString(), numberFont, PointF.Empty, measureFormat).Width;
            var left = (int)Math.Floor(cumulative + (charWidth * 0.2f));
            var right = (int)Math.Ceiling(cumulative + (charWidth * 0.85f));
            var ink = CountInk(bitmap, new Rectangle(left, (int)Math.Floor(readingTop), Math.Max(1, right - left), (int)Math.Ceiling(readingBottom - readingTop)));
            Assert.True(
                ink > 0,
                $"Expressive {kind} reading '{numberText}' is missing digit '{character}' at dpi {dpi}: expected ink in x=[{left},{right}] but found {ink} pixels.");
            cumulative += charWidth;
        }

        var unitLeftPixel = (int)Math.Floor(unitLeft - (2f * unit));
        var unitRightPixel = (int)Math.Ceiling(readingRight + (2f * unit));
        var unitInkBounds = GetInkBounds(bitmap, new Rectangle(
            unitLeftPixel,
            (int)Math.Floor(readingTop),
            Math.Max(1, unitRightPixel - unitLeftPixel),
            (int)Math.Ceiling(readingBottom - readingTop)));
        Assert.True(
            unitInkBounds is not null,
            $"Expressive {kind} reading '{numberText}' is missing the percent unit at dpi {dpi}.");
        Assert.True(
            unitInkBounds!.Value.Width >= unitWidth * 0.45f,
            $"Expressive {kind} reading '{numberText}' percent unit is clipped at dpi {dpi}: ink width {unitInkBounds.Value.Width} vs measured {unitWidth:0.##}.");
    }

    private static bool IsInk(Color pixel)
    {
        return pixel.A > 8 && (pixel.R > 4 || pixel.B > 4 || pixel.G < 250);
    }

    private static int CountInk(Bitmap bitmap, Rectangle area)
    {
        var count = 0;
        var left = Math.Max(0, area.Left);
        var top = Math.Max(0, area.Top);
        var right = Math.Min(bitmap.Width, area.Right);
        var bottom = Math.Min(bitmap.Height, area.Bottom);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                if (IsInk(bitmap.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Rectangle? GetInkBounds(Bitmap bitmap, Rectangle area)
    {
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = -1;
        var maxY = -1;
        var left = Math.Max(0, area.Left);
        var top = Math.Max(0, area.Top);
        var right = Math.Min(bitmap.Width, area.Right);
        var bottom = Math.Min(bitmap.Height, area.Bottom);
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                if (!IsInk(bitmap.GetPixel(x, y)))
                {
                    continue;
                }

                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        return maxX < minX ? null : Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
    }
}
