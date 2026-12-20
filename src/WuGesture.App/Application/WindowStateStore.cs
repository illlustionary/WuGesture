using System.Text.Json;
using System.Text.Json.Nodes;

namespace WuGesture.App;

internal sealed class WindowStateStore
{
    // Logical sizes are DIPs; the store converts them with the current monitor DPI.
    internal const int LogicalDefaultWindowWidth = 1280;
    internal const int LogicalDefaultWindowHeight = 720;
    internal const int LogicalMinimumWindowWidth = 1280;
    internal const int LogicalMinimumWindowHeight = 720;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string filePath;

    public WindowStateStore(string? settingsPath = null)
    {
        filePath = settingsPath ?? AppPaths.GetSettingsFilePath();
    }

    internal string FilePath => filePath;

    public static int Scale(int logicalPixels, int dpi)
    {
        var effectiveDpi = dpi > 0 ? dpi : 96;
        return (int)Math.Round(logicalPixels * effectiveDpi / 96.0, MidpointRounding.AwayFromZero);
    }

    // The minimum window size in physical pixels, never larger than the working area.
    public static Size GetMinimumSize(int dpi, Rectangle workingArea)
    {
        var maxWidth = Math.Max(1, workingArea.Width);
        var maxHeight = Math.Max(1, workingArea.Height);
        return new Size(
            Math.Min(Scale(LogicalMinimumWindowWidth, dpi), maxWidth),
            Math.Min(Scale(LogicalMinimumWindowHeight, dpi), maxHeight));
    }

    public static Rectangle GetPrimaryWorkingArea()
    {
        return Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
    }

    public bool TryLoad(int dpi, out Rectangle bounds, out bool maximized)
    {
        bounds = Rectangle.Empty;
        maximized = false;

        try
        {
            var root = SettingsFileStore.TryReadSettingsObject(filePath);
            if (root is null ||
                !SettingsFileStore.TryGetProperty(root, ConfigStorageContract.WindowStatePropertyName, out var node) ||
                node is not JsonObject windowState)
            {
                return false;
            }

            var state = windowState.Deserialize<WindowStateData>(JsonOptions);
            if (state?.Bounds is null)
            {
                return false;
            }

            var savedBounds = new Rectangle(
                state.Bounds.X,
                state.Bounds.Y,
                state.Bounds.Width,
                state.Bounds.Height);
            if (!HasUsableWindowSize(savedBounds))
            {
                return false;
            }

            // Saved bounds are physical pixels; use the monitor they were saved on when it still exists.
            bounds = NormalizeBounds(savedBounds, dpi, GetWorkingArea(savedBounds));
            maximized = state.Maximized;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Whether closing or hiding this instance may overwrite the persisted window state. A process that
    /// never revealed the configuration window (the elevation hand-off before the elevated instance
    /// takes over, a failed startup, or a background instance still hidden in the tray) must keep the
    /// state the last real reveal saved; a minimized window would replace the normal/maximized layout
    /// with the minimized placeholder bounds.
    /// </summary>
    public static bool ShouldPersistOnClose(bool hasRevealedWindow, FormWindowState windowState)
        => hasRevealedWindow && windowState != FormWindowState.Minimized;

    public void Save(FormWindowState windowState, Rectangle bounds, Rectangle restoreBounds)
    {
        try
        {
            var savedBounds = windowState == FormWindowState.Normal ? bounds : restoreBounds;
            if (!HasUsableWindowSize(savedBounds))
            {
                return;
            }

            var state = new WindowStateData(
                new WindowBoundsData(savedBounds.X, savedBounds.Y, savedBounds.Width, savedBounds.Height),
                windowState == FormWindowState.Maximized);
            SettingsFileStore.WriteWindowState(filePath, JsonSerializer.SerializeToNode(state, JsonOptions));
        }
        catch
        {
        }
    }

    public static Rectangle GetDefaultBounds(int dpi, Rectangle workingArea)
    {
        var maxWidth = Math.Max(1, workingArea.Width);
        var maxHeight = Math.Max(1, workingArea.Height);
        var width = Math.Min(Scale(LogicalDefaultWindowWidth, dpi), maxWidth);
        var height = Math.Min(Scale(LogicalDefaultWindowHeight, dpi), maxHeight);
        var left = workingArea.Left + Math.Max(0, (workingArea.Width - width) / 2);
        var top = workingArea.Top + Math.Max(0, (workingArea.Height - height) / 2);
        return new Rectangle(left, top, width, height);
    }

    public static Rectangle NormalizeBounds(Rectangle bounds, int dpi, Rectangle workingArea)
    {
        var minimum = GetMinimumSize(dpi, workingArea);
        var width = Math.Min(Math.Max(bounds.Width, minimum.Width), Math.Max(1, workingArea.Width));
        var height = Math.Min(Math.Max(bounds.Height, minimum.Height), Math.Max(1, workingArea.Height));
        var left = bounds.Left;
        var top = bounds.Top;

        if (left < workingArea.Left || left + width > workingArea.Right)
        {
            left = workingArea.Left + Math.Max(0, (workingArea.Width - width) / 2);
        }

        if (top < workingArea.Top || top + height > workingArea.Bottom)
        {
            top = workingArea.Top + Math.Max(0, (workingArea.Height - height) / 2);
        }

        return new Rectangle(left, top, width, height);
    }

    private static Rectangle GetWorkingArea(Rectangle anchor)
    {
        return Screen.FromRectangle(anchor)?.WorkingArea
            ?? Screen.PrimaryScreen?.WorkingArea
            ?? new Rectangle(0, 0, 1280, 720);
    }

    private static bool HasUsableWindowSize(Rectangle bounds)
    {
        return bounds.Width > 0 && bounds.Height > 0;
    }

    private sealed record WindowStateData(WindowBoundsData? Bounds, bool Maximized);

    private sealed record WindowBoundsData(int X, int Y, int Width, int Height);
}
