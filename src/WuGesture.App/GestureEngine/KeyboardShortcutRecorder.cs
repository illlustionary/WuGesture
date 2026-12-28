using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed class KeyboardShortcutRecorder : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint LlkInjected = 0x00000010;

    private readonly NativeMethods.HookProc proc;
    private readonly KeyboardShortcutRecorderDependencies dependencies;
    private readonly HashSet<Keys> pressedKeys = [];
    private readonly List<Keys> recordedKeys = [];
    private SynchronizationContext? synchronizationContext;
    private IntPtr hookId;
    private string requestId = "";
    private bool isRecording;
    private bool disposed;

    public KeyboardShortcutRecorder()
        : this(new KeyboardShortcutRecorderDependencies())
    {
    }

    internal KeyboardShortcutRecorder(KeyboardShortcutRecorderDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        this.dependencies = dependencies;
        proc = HookCallback;
    }

    public event EventHandler<HotkeyRecordedEventArgs>? HotkeyRecorded;

    public void Start(string nextRequestId)
    {
        if (disposed)
        {
            return;
        }

        synchronizationContext ??= dependencies.GetSynchronizationContext is { } getSynchronizationContext
            ? getSynchronizationContext()
            : SynchronizationContext.Current;
        requestId = nextRequestId;
        pressedKeys.Clear();
        recordedKeys.Clear();
        EnsureHook();
        isRecording = true;
    }

    public void Stop()
    {
        isRecording = false;
        requestId = "";
        pressedKeys.Clear();
        recordedKeys.Clear();
        // The hook is installed on the UI thread; leaving it installed after recording makes every
        // keystroke in the system pass through this window's message loop.
        if (hookId != IntPtr.Zero)
        {
            if (dependencies.UnhookWindowsHookEx is { } unhookWindowsHookEx)
            {
                unhookWindowsHookEx(hookId);
            }
            else
            {
                NativeMethods.UnhookWindowsHookEx(hookId);
            }

            hookId = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        Stop();
        GC.SuppressFinalize(this);
    }

    private void EnsureHook()
    {
        if (hookId != IntPtr.Zero)
        {
            return;
        }

        hookId = dependencies.SetWindowsHookEx is { } setWindowsHookEx
            ? setWindowsHookEx(proc)
            : InstallNativeHook();
        if (hookId == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install keyboard hook.");
        }
    }

    private IntPtr InstallNativeHook()
    {
        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        return NativeMethods.SetWindowsHookEx(
            WhKeyboardLl,
            proc,
            NativeMethods.GetModuleHandle(currentModule?.ModuleName),
            0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || !isRecording)
        {
            return CallNextHook(nCode, wParam, lParam);
        }

        var hookStruct = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
        return ProcessHookMessageCore(
            nCode,
            wParam,
            hookStruct.VirtualKeyCode,
            hookStruct.Flags,
            lParam);
    }

    /// <summary>供测试直接驱动的钩子消息入口；默认构造函数仍使用原生键盘钩子。</summary>
    internal IntPtr ProcessHookMessage(int nCode, int message, int virtualKeyCode, uint flags = 0)
    {
        var wParam = new IntPtr(message);
        if (nCode < 0 || !isRecording)
        {
            return CallNextHook(nCode, wParam, IntPtr.Zero);
        }

        return ProcessHookMessageCore(nCode, wParam, (uint)virtualKeyCode, flags, IntPtr.Zero);
    }

    /// <summary>供测试通过原生结构指针验证钩子结构解析路径。</summary>
    internal IntPtr ProcessHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        return HookCallback(nCode, wParam, lParam);
    }

    private IntPtr ProcessHookMessageCore(
        int nCode,
        IntPtr wParam,
        uint virtualKeyCode,
        uint flags,
        IntPtr lParam)
    {
        if ((flags & LlkInjected) != 0)
        {
            return CallNextHook(nCode, wParam, lParam);
        }

        var message = wParam.ToInt32();
        var key = NormalizeKey((Keys)virtualKeyCode);
        if (key == Keys.None)
        {
            return new IntPtr(1);
        }

        if (message is WmKeyDown or WmSysKeyDown)
        {
            pressedKeys.Add(key);
            if (!recordedKeys.Contains(key))
            {
                recordedKeys.Add(key);
            }
        }
        else if (message is WmKeyUp or WmSysKeyUp)
        {
            pressedKeys.Remove(key);
            if (pressedKeys.Count == 0 && recordedKeys.Count > 0)
            {
                CompleteRecording();
            }
        }

        return new IntPtr(1);
    }

    private IntPtr CallNextHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        return dependencies.CallNextHookEx is { } callNextHookEx
            ? callNextHookEx(hookId, nCode, wParam, lParam)
            : NativeMethods.CallNextHookEx(hookId, nCode, wParam, lParam);
    }

    private void CompleteRecording()
    {
        var completedRequestId = requestId;
        var keys = OrderKeys(recordedKeys).Select(ToConfigKeyName).ToArray();

        Stop();
        Post(() =>
        {
            if (!disposed)
            {
                HotkeyRecorded?.Invoke(this, new HotkeyRecordedEventArgs(completedRequestId, keys));
            }
        });
    }

    private void Post(Action action)
    {
        var context = synchronizationContext;
        if (context is null)
        {
            action();
            return;
        }

        context.Post(_ => action(), null);
    }

    private static Keys NormalizeKey(Keys key)
    {
        return key switch
        {
            Keys.LControlKey or Keys.RControlKey or Keys.ControlKey => Keys.ControlKey,
            Keys.LShiftKey or Keys.RShiftKey or Keys.ShiftKey => Keys.ShiftKey,
            Keys.LMenu or Keys.RMenu or Keys.Menu => Keys.Menu,
            Keys.LWin or Keys.RWin => Keys.LWin,
            _ => key
        };
    }

    private static IEnumerable<Keys> OrderKeys(IEnumerable<Keys> keys)
    {
        var keyList = keys.ToList();
        foreach (var modifier in new[] { Keys.ControlKey, Keys.Menu, Keys.ShiftKey, Keys.LWin })
        {
            if (keyList.Remove(modifier))
            {
                yield return modifier;
            }
        }

        foreach (var key in keyList)
        {
            yield return key;
        }
    }

    private static string ToConfigKeyName(Keys key)
    {
        return key switch
        {
            Keys.Menu => "Alt",
            Keys.ControlKey => "Control",
            Keys.ShiftKey => "Shift",
            Keys.LWin => "Win",
            _ => key.ToString()
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct KeyboardHookStruct
    {
        public readonly uint VirtualKeyCode;
        public readonly uint ScanCode;
        public readonly uint Flags;
        public readonly uint Time;
        public readonly IntPtr ExtraInfo;
    }
}

internal sealed class HotkeyRecordedEventArgs : EventArgs
{
    public HotkeyRecordedEventArgs(string requestId, IReadOnlyList<string> keys)
    {
        RequestId = requestId;
        Keys = keys;
    }

    public string RequestId { get; }

    public IReadOnlyList<string> Keys { get; }
}

/// <summary>KeyboardShortcutRecorder 的可替换系统依赖；未设置时保持现有 Win32 钩子行为。</summary>
internal sealed class KeyboardShortcutRecorderDependencies
{
    public Func<NativeMethods.HookProc, IntPtr>? SetWindowsHookEx { get; init; }

    public Func<IntPtr, bool>? UnhookWindowsHookEx { get; init; }

    public Func<IntPtr, int, IntPtr, IntPtr, IntPtr>? CallNextHookEx { get; init; }

    public Func<SynchronizationContext?>? GetSynchronizationContext { get; init; }
}
