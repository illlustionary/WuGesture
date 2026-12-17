using System.Drawing;
using System.Threading;

namespace WuGesture.App;

internal enum LevelOsdKind
{
    Volume,
    Brightness
}

internal readonly record struct LevelOsdRequest(
    LevelOsdKind Kind,
    int Value,
    bool Muted,
    bool ForceShow = false);

internal static class LevelOsdOverlay
{
    private static readonly object Sync = new();
    private static SynchronizationContext? synchronizationContext;
    private static Action<LevelOsdRequest>? showHandler;
    private static Action<Point>? brightnessUnsupportedHandler;

    public static void Configure(
        SynchronizationContext context,
        Action<LevelOsdRequest> handler,
        Action<Point>? brightnessUnsupportedHandler = null)
    {
        lock (Sync)
        {
            synchronizationContext = context;
            showHandler = handler;
            LevelOsdOverlay.brightnessUnsupportedHandler = brightnessUnsupportedHandler;
        }
    }

    public static void Reset()
    {
        lock (Sync)
        {
            synchronizationContext = null;
            showHandler = null;
            brightnessUnsupportedHandler = null;
        }
    }

    public static void ShowVolume(int volume, bool muted)
    {
        Show(new LevelOsdRequest(LevelOsdKind.Volume, volume, muted));
    }

    public static void ShowBrightness(int brightness)
    {
        Show(new LevelOsdRequest(LevelOsdKind.Brightness, brightness, false));
    }

    public static void ShowVolumePreview(int volume)
    {
        Show(new LevelOsdRequest(LevelOsdKind.Volume, volume, false, ForceShow: true));
    }

    public static void ShowBrightnessPreview(int brightness)
    {
        Show(new LevelOsdRequest(LevelOsdKind.Brightness, brightness, false, ForceShow: true));
    }

    /// <summary>
    /// 目标显示器不支持系统亮度调节时不显示新的亮度 OSD，而是请求用手势提示样式提示动作发生位置。
    /// </summary>
    public static void ShowBrightnessUnsupported(Point anchor)
    {
        SynchronizationContext? context;
        Action<Point>? handler;
        lock (Sync)
        {
            context = synchronizationContext;
            handler = brightnessUnsupportedHandler;
        }

        if (context is null || handler is null)
        {
            return;
        }

        context.Post(_ => handler(anchor), null);
    }

    private static void Show(LevelOsdRequest request)
    {
        SynchronizationContext? context;
        Action<LevelOsdRequest>? handler;
        lock (Sync)
        {
            context = synchronizationContext;
            handler = showHandler;
        }

        if (context is null || handler is null)
        {
            return;
        }

        context.Post(_ => handler(request), null);
    }
}
