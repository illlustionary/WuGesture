using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

internal sealed class MouseHook : IDisposable
{
    private const int WhMouseLl = 14;
    private const uint WmQuit = 0x0012;
    private const uint PmNoRemove = 0x0000;
    private const uint LlmhfInjected = 0x00000001;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmMouseWheel = 0x020A;
    private const int WmMouseHWheel = 0x020E;
    private const int SlowCallbackThresholdMilliseconds = 10;
    private static readonly TimeSpan SlowCallbackLogInterval = TimeSpan.FromSeconds(1);
    private static readonly ThrottledLogGate SlowCallbackLogGate = new();

    private readonly object lifecycleLock = new();
    private readonly NativeMethods.HookProc proc;
    private readonly MouseHookDependencies dependencies;
    private readonly ManualResetEventSlim startupCompleted = new(initialState: false);
    private IntPtr hookId;
    private Thread? hookThread;
    private uint hookThreadId;
    private Exception? startupException;
    private int stopRequested;
    private bool disposed;

    public MouseHook()
        : this(new MouseHookDependencies())
    {
    }

    internal MouseHook(MouseHookDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        this.dependencies = dependencies;
        proc = HookCallback;
    }

    public event EventHandler<MouseHookEventArgs>? LeftButtonDown;

    public event EventHandler<MouseHookEventArgs>? RightButtonDown;

    public event EventHandler<MouseHookEventArgs>? MouseMove;

    public event EventHandler<MouseHookEventArgs>? LeftButtonUp;

    public event EventHandler<MouseHookEventArgs>? RightButtonUp;

    public event EventHandler<MouseHookEventArgs>? MiddleButtonDown;

    public event EventHandler<MouseHookEventArgs>? MiddleButtonUp;

    public event EventHandler<MouseWheelHookEventArgs>? MouseWheel;

    /// <summary>
    /// Horizontal wheel events are only used to swallow sideways scrolling while a gesture is
    /// held; they never act as a gesture modifier.
    /// </summary>
    public event EventHandler<MouseWheelHookEventArgs>? MouseHorizontalWheel;

    public void Start()
    {
        lock (lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (hookThread is not null)
            {
                return;
            }

            startupCompleted.Reset();
            startupException = null;
            Volatile.Write(ref stopRequested, 0);
            hookThread = new Thread(HookThreadMain)
            {
                IsBackground = true,
                Priority = ThreadPriority.Highest,
                Name = "WuGesture MouseHook"
            };
            hookThread.Start();
        }

        if (!startupCompleted.Wait(TimeSpan.FromSeconds(5)))
        {
            Dispose();
            throw new TimeoutException("Timed out while starting the mouse hook thread.");
        }

        if (startupException is { } exception)
        {
            Dispose();
            throw new InvalidOperationException("Failed to install mouse hook.", exception);
        }
    }

    public void Dispose()
    {
        Thread? thread;
        uint threadId;
        lock (lifecycleLock)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            thread = hookThread;
            threadId = hookThreadId;
        }

        Volatile.Write(ref stopRequested, 1);
        if (thread == Thread.CurrentThread)
        {
            PostQuitMessage(0);
        }
        else if (thread is not null)
        {
            if (threadId != 0)
            {
                PostThreadMessage(threadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
            }

            thread.Join(TimeSpan.FromSeconds(3));
        }

        GC.SuppressFinalize(this);
    }

    private void HookThreadMain()
    {
        try
        {
            // A thread message queue does not exist until one of the queue APIs runs.
            PeekMessage(out _, IntPtr.Zero, 0, 0, PmNoRemove);
            lock (lifecycleLock)
            {
                hookThreadId = NativeMethods.GetCurrentThreadId();
            }

            if (Volatile.Read(ref stopRequested) != 0)
            {
                startupCompleted.Set();
                return;
            }

            var installedHook = NativeMethods.SetWindowsHookEx(
                WhMouseLl,
                proc,
                NativeMethods.GetModuleHandle(null),
                0);
            if (installedHook == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install mouse hook.");
            }

            lock (lifecycleLock)
            {
                hookId = installedHook;
            }

            startupCompleted.Set();
            var result = 0;
            while ((result = GetMessage(out var message, IntPtr.Zero, 0, 0)) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessage(ref message);
            }

            if (result == -1)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Mouse hook message loop failed.");
            }
        }
        catch (Exception exception)
        {
            if (!startupCompleted.IsSet)
            {
                startupException = exception;
            }
            else if (!disposed)
            {
                AppLogger.Error("MouseHook", "message-loop-failed", "The dedicated mouse hook message loop stopped unexpectedly.", exception);
            }

            startupCompleted.Set();
        }
        finally
        {
            IntPtr installedHook;
            lock (lifecycleLock)
            {
                installedHook = hookId;
                hookId = IntPtr.Zero;
                hookThreadId = 0;
                hookThread = null;
            }

            if (installedHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(installedHook);
            }
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return CallNextHook(nCode, wParam, lParam);
        }

        var hookStruct = Marshal.PtrToStructure<MouseHookStruct>(lParam);
        return ProcessHookMessageCore(
            nCode,
            wParam.ToInt32(),
            new Point(hookStruct.Point.X, hookStruct.Point.Y),
            hookStruct.MouseData,
            (hookStruct.Flags & LlmhfInjected) != 0,
            wParam,
            lParam);
    }

    /// <summary>供测试直接驱动的钩子回调入口；默认构造函数仍使用原生消息循环。</summary>
    internal IntPtr ProcessHookMessage(int nCode, int message, Point location, uint mouseData = 0, bool injected = false)
    {
        var wParam = new IntPtr(message);
        if (nCode < 0)
        {
            return CallNextHook(nCode, wParam, IntPtr.Zero);
        }

        return ProcessHookMessageCore(nCode, message, location, mouseData, injected, wParam, IntPtr.Zero);
    }

    /// <summary>供测试通过原生结构指针验证钩子结构解析路径。</summary>
    internal IntPtr ProcessHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        return HookCallback(nCode, wParam, lParam);
    }

    private IntPtr ProcessHookMessageCore(
        int nCode,
        int message,
        Point location,
        uint mouseData,
        bool injected,
        IntPtr wParam,
        IntPtr lParam)
    {
        if (injected)
        {
            return CallNextHook(nCode, wParam, lParam);
        }

        var args = new MouseHookEventArgs(location);
        var callbackStartedAt = Stopwatch.GetTimestamp();

        try
        {
            switch (message)
            {
                case WmLButtonDown:
                    LeftButtonDown?.Invoke(this, args);
                    break;
                case WmRButtonDown:
                    RightButtonDown?.Invoke(this, args);
                    break;
                case WmMouseMove:
                    MouseMove?.Invoke(this, args);
                    break;
                case WmLButtonUp:
                    LeftButtonUp?.Invoke(this, args);
                    break;
                case WmRButtonUp:
                    RightButtonUp?.Invoke(this, args);
                    break;
                case WmMButtonDown:
                    MiddleButtonDown?.Invoke(this, args);
                    break;
                case WmMButtonUp:
                    MiddleButtonUp?.Invoke(this, args);
                    break;
                case WmMouseWheel:
                    var wheelArgs = new MouseWheelHookEventArgs(location, ExtractWheelDelta(mouseData));
                    MouseWheel?.Invoke(this, wheelArgs);
                    args.Handled = wheelArgs.Handled;
                    break;
                case WmMouseHWheel:
                    var horizontalWheelArgs = new MouseWheelHookEventArgs(location, ExtractWheelDelta(mouseData));
                    MouseHorizontalWheel?.Invoke(this, horizontalWheelArgs);
                    args.Handled = horizontalWheelArgs.Handled;
                    break;
            }
        }
        catch
        {
            args.Handled = false;
        }

        LogSlowCallback(message, callbackStartedAt);
        return args.Handled
            ? new IntPtr(1)
            : CallNextHook(nCode, wParam, lParam);
    }

    private static int ExtractWheelDelta(uint mouseData)
    {
        return unchecked((short)((mouseData >> 16) & 0xffff));
    }

    private IntPtr CallNextHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        return dependencies.CallNextHookEx is { } callNextHookEx
            ? callNextHookEx(hookId, nCode, wParam, lParam)
            : NativeMethods.CallNextHookEx(hookId, nCode, wParam, lParam);
    }

    /// <summary>
    /// Every millisecond spent here delays system-wide mouse input, so any callback that
    /// exceeds the budget is logged (at most once per second) to make regressions visible.
    /// </summary>
    private static void LogSlowCallback(int message, long startedAt)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        if (elapsedMs < SlowCallbackThresholdMilliseconds)
        {
            return;
        }

        if (!SlowCallbackLogGate.TryAcquire(Stopwatch.GetTimestamp(), SlowCallbackLogInterval))
        {
            return;
        }

        AppLogger.Warning(
            "MouseHook",
            "slow-hook-callback",
            $"A low-level mouse hook callback for message 0x{message:X4} took {elapsedMs:F1} ms.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct MouseHookStruct
    {
        public readonly NativeMethods.Point Point;
        public readonly uint MouseData;
        public readonly uint Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr Hwnd;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public NativeMethods.Point Point;
        public uint Private;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetMessage(out NativeMessage lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(ref NativeMessage lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref NativeMessage lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(
        out NativeMessage lpMsg,
        IntPtr hWnd,
        uint wMsgFilterMin,
        uint wMsgFilterMax,
        uint wRemoveMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int exitCode);
}

/// <summary>MouseHook 的可替换原生依赖；未设置时保持现有 Win32 行为。</summary>
internal sealed class MouseHookDependencies
{
    /// <summary>替代 <see cref="NativeMethods.CallNextHookEx"/>；参数依次为 hookId、nCode、wParam、lParam。</summary>
    public Func<IntPtr, int, IntPtr, IntPtr, IntPtr>? CallNextHookEx { get; init; }
}
