using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class KeyboardShortcutRecorderTests
{
    private static IntPtr InvokeCallback(
        KeyboardShortcutRecorder recorder,
        int nCode,
        int message,
        NativeKeyboardHookData data)
    {
        var size = Marshal.SizeOf<NativeKeyboardHookData>();
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(data, pointer, false);
            return recorder.ProcessHookCallback(nCode, new IntPtr(message), pointer);
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }

    private sealed class RecorderContext : IDisposable
    {
        private RecorderContext()
        {
        }

        public KeyboardShortcutRecorder Recorder { get; private set; } = null!;

        public IntPtr HookId { get; } = new(0x1001);

        public IntPtr NextResult { get; } = new(0x2002);

        public bool FailHookInstall { get; set; }

        public int SetHookCalls { get; private set; }

        public List<IntPtr> Unhooked { get; } = [];

        public List<HookCall> NextCalls { get; } = [];

        public List<HotkeyRecordedEventArgs> Recorded { get; } = [];

        public static RecorderContext Create(Func<SynchronizationContext?>? getSynchronizationContext = null)
        {
            var context = new RecorderContext();
            context.Recorder = new KeyboardShortcutRecorder(new KeyboardShortcutRecorderDependencies
            {
                SetWindowsHookEx = _ =>
                {
                    context.SetHookCalls++;
                    return context.FailHookInstall ? IntPtr.Zero : context.HookId;
                },
                UnhookWindowsHookEx = hookId =>
                {
                    context.Unhooked.Add(hookId);
                    return true;
                },
                CallNextHookEx = (hookId, nCode, wParam, lParam) =>
                {
                    context.NextCalls.Add(new HookCall(hookId, nCode, wParam, lParam));
                    return context.NextResult;
                },
                GetSynchronizationContext = getSynchronizationContext ?? (() => null)
            });
            context.Recorder.HotkeyRecorded += (_, args) => context.Recorded.Add(args);
            return context;
        }

        public void Dispose()
        {
            Recorder.Dispose();
        }
    }

    private sealed record HookCall(IntPtr HookId, int NCode, IntPtr WParam, IntPtr LParam);

    private sealed class ManualSynchronizationContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> pending = new();

        public int PendingCount => pending.Count;

        public override void Post(SendOrPostCallback d, object? state)
        {
            pending.Enqueue((d, state));
        }

        public void RunAll()
        {
            while (pending.Count > 0)
            {
                var (callback, state) = pending.Dequeue();
                callback(state);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeKeyboardHookData
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }
}
