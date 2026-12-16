using WuGesture.App.GestureEngine;

namespace WuGesture.App;

internal sealed class GestureHintRenderer : IDisposable
{
    private const int HorizontalPadding = 28;
    private const int MinimumWidth = 240;

    private readonly OverlayFadeController fadeController;
    private readonly StringFormat textFormat = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
    };
    private readonly FadeOverlaySurface fadeSurface = new();
    private GestureHintUiSettings settings = new();
    private Font? font;
    private Color textColor;
    private Color backgroundColor;
    private Color borderColor;
    private string title = "";
    private Point anchor;

    public GestureHintRenderer(Action requestRedraw, Action requestHide)
    {
        fadeController = new OverlayFadeController(
            () => HasHint,
            () => settings.FadeDurationMs,
            opacity => Opacity = opacity,
            requestRedraw,
            requestHide);
        ApplySettings(settings);
    }

    public bool HasHint { get; private set; }

    public bool IsTiming => fadeController.IsTiming;

    public byte Opacity { get; private set; } = 255;

    public void ResetOpacity()
    {
        Opacity = 255;
    }

    public void ApplySettings(GestureHintUiSettings? value)
    {
        settings = value ?? new GestureHintUiSettings();

        font?.Dispose();
        var baseBackgroundColor = GestureColorParser.Parse(settings.BackgroundColor, Color.FromArgb(18, 24, 31));
        font = CreateFont(settings.FontFamily, settings.FontSize);
        textColor = GestureColorParser.Parse(settings.TextColor, Color.White);
        backgroundColor = OverlayColor.ApplyOpacity(baseBackgroundColor, OverlayColor.ClampOpacity(settings.BackgroundOpacity));
        borderColor = Color.FromArgb(90, 255, 255, 255);
    }

    public void Show(string ruleName, Point value, bool autoHide)
    {
        fadeController.Stop();
        Opacity = 255;
        title = string.IsNullOrWhiteSpace(ruleName) ? "已触发" : ruleName;
        anchor = value;
        HasHint = true;

        if (autoHide)
        {
            ScheduleAutoHide();
        }
    }

    public bool TryExtendAutoHide()
    {
        if (!HasHint || !fadeController.IsAutoHideScheduled || fadeController.IsFading)
        {
            return false;
        }

        fadeController.RestartAutoHide(settings.DisplayDurationMs);
        return true;
    }

    public void ScheduleAutoHide()
    {
        if (!HasHint || fadeController.IsTiming)
        {
            return;
        }

        fadeController.ScheduleAutoHide(settings.DisplayDurationMs);
    }

    public bool Clear()
    {
        if (!HasHint)
        {
            return false;
        }

        fadeController.Stop();
        HasHint = false;
        Opacity = 255;
        title = "";
        return true;
    }

    public Rectangle? GetBounds(Graphics graphics, Rectangle screenBounds)
    {
        return HasHint && font is not null
            ? Rectangle.Inflate(ResolveBounds(graphics, screenBounds), 2, 2)
            : null;
    }

    public void Draw(Graphics graphics, Rectangle screenBounds)
    {
        if (!HasHint || font is null)
        {
            return;
        }

        var bounds = ResolveBounds(graphics, screenBounds);

        var surfaceBounds = Rectangle.Inflate(bounds, 2, 2);
        fadeSurface.Draw(graphics, surfaceBounds, Opacity, surfaceGraphics =>
        {
            using var bubblePath = OverlayGeometry.RoundedRect(bounds, Math.Min(Math.Min(bounds.Width, bounds.Height) / 2f, Math.Max(0f, settings.CornerRadius)));
            using var backgroundBrush = new SolidBrush(backgroundColor);
            using var borderPen = new Pen(borderColor, 1.1f);
            surfaceGraphics.FillPath(backgroundBrush, bubblePath);
            surfaceGraphics.DrawPath(borderPen, bubblePath);

            var titleBounds = new RectangleF(
                bounds.Left + HorizontalPadding,
                bounds.Top,
                bounds.Width - HorizontalPadding * 2,
                bounds.Height);
            textFormat.Trimming = settings.AutoWidth ? StringTrimming.None : StringTrimming.EllipsisCharacter;
            using var textBrush = new SolidBrush(textColor);
            surfaceGraphics.DrawString(title, font, textBrush, titleBounds, textFormat);
        });
    }

    public void Dispose()
    {
        fadeController.Dispose();
        textFormat.Dispose();
        font?.Dispose();
        fadeSurface.Dispose();
    }

    private int MeasureWidth(Graphics graphics)
    {
        var measuredSize = graphics.MeasureString(string.IsNullOrWhiteSpace(title) ? "已触发" : title, font!);
        return (int)Math.Ceiling(measuredSize.Width) + 8;
    }

    private Rectangle ResolveBounds(Graphics graphics, Rectangle screenBounds)
    {
        var area = Screen.FromPoint(anchor).WorkingArea;
        var maxWidth = Math.Max(MinimumWidth, area.Width - 24);
        var width = settings.AutoWidth
            ? Math.Min(maxWidth, Math.Max(MinimumWidth, MeasureWidth(graphics) + HorizontalPadding * 2))
            : Math.Max(MinimumWidth, ResolvePercent(area.Width, settings.WidthPercent, MinimumWidth, area.Width));
        var height = Math.Max(72, ResolvePercent(area.Height, settings.HeightPercent, 72, area.Height));
        var bottomOffset = ResolvePercent(area.Height, settings.BottomOffsetPercent, 0, area.Height);
        return new Rectangle(
            area.Left - screenBounds.Left + (area.Width - width) / 2,
            area.Bottom - screenBounds.Top - height - bottomOffset,
            width,
            height);
    }

    private static int ResolvePercent(int size, int percent, int min, int max)
    {
        var value = (int)Math.Round(size * Math.Max(0, percent) / 100d);
        return Math.Max(min, Math.Min(max, value));
    }

    private static Font CreateFont(string? familyName, float size)
    {
        var resolvedFamily = string.IsNullOrWhiteSpace(familyName) ? "Segoe UI Semibold" : familyName.Trim();
        var resolvedSize = Math.Max(8f, size);

        try
        {
            return new Font(resolvedFamily, resolvedSize, FontStyle.Bold);
        }
        catch
        {
            return new Font("Segoe UI Semibold", resolvedSize, FontStyle.Bold);
        }
    }
}
