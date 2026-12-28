namespace WuGesture.App.GestureEngine;

internal sealed record GestureScopeContext(string AppName, IReadOnlyList<string> CategoryNames)
{
    public static GestureScopeContext Empty { get; } = new("", []);
}

internal interface IGestureScopeContextProvider
{
    GestureScopeContext GetCurrentContext();

    GestureScopeContext GetContextForWindow(IntPtr window);
}
