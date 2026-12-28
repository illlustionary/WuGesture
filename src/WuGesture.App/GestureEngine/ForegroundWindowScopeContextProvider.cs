namespace WuGesture.App.GestureEngine;

internal sealed class ForegroundWindowScopeContextProvider : IGestureScopeContextProvider
{
    public GestureScopeContext GetCurrentContext()
    {
        return GetContextForWindow(NativeMethods.GetForegroundWindow());
    }

    public GestureScopeContext GetContextForWindow(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return GestureScopeContext.Empty;
        }

        return WindowProcessCache.TryGet(window, includeExecutablePath: false, out var process)
            ? new GestureScopeContext(process.ProcessName, [])
            : GestureScopeContext.Empty;
    }

}
