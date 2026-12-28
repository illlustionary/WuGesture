using System.Drawing;
using System.Runtime.InteropServices;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class MouseHookTests
{
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmMouseWheel = 0x020A;
    private const int WmMouseHWheel = 0x020E;
    private const uint LlmhfInjected = 0x00000001;

    [Fact]
    public void ProcessHookMessage_DispatchesPointerEventsWithLocation()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var seen = new List<(string Name, Point Location)>();
        hook.LeftButtonDown += (_, e) => seen.Add(("LeftDown", e.Location));
        hook.RightButtonDown += (_, e) => seen.Add(("RightDown", e.Location));
        hook.MouseMove += (_, e) => seen.Add(("Move", e.Location));
        hook.LeftButtonUp += (_, e) => seen.Add(("LeftUp", e.Location));
        hook.RightButtonUp += (_, e) => seen.Add(("RightUp", e.Location));
        hook.MiddleButtonDown += (_, e) => seen.Add(("MiddleDown", e.Location));
        hook.MiddleButtonUp += (_, e) => seen.Add(("MiddleUp", e.Location));

        var point = new Point(12, 34);
        var messages = new[]
        {
            WmLButtonDown,
            WmRButtonDown,
            WmMouseMove,
            WmLButtonUp,
            WmRButtonUp,
            WmMButtonDown,
            WmMButtonUp
        };
        foreach (var message in messages)
        {
            Assert.Equal(context.NextResult, hook.ProcessHookMessage(0, message, point));
        }

        Assert.Equal(
            ["LeftDown", "RightDown", "Move", "LeftUp", "RightUp", "MiddleDown", "MiddleUp"],
            seen.Select(item => item.Name));
        Assert.All(seen, item => Assert.Equal(point, item.Location));
        Assert.Equal(messages.Length, context.Calls.Count);
    }

    [Fact]
    public void ProcessHookMessage_WheelExtractsSignedDeltaAndCopiesHandled()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var wheelEvents = new List<(Point Location, int Delta)>();
        var horizontalEvents = 0;
        hook.MouseWheel += (_, e) =>
        {
            wheelEvents.Add((e.Location, e.Delta));
            e.Handled = true;
        };
        hook.MouseHorizontalWheel += (_, _) => horizontalEvents++;

        var positive = hook.ProcessHookMessage(0, WmMouseWheel, new Point(1, 2), WheelData(120));
        var negative = hook.ProcessHookMessage(0, WmMouseWheel, new Point(3, 4), WheelData(-240));

        Assert.Equal(new IntPtr(1), positive);
        Assert.Equal(new IntPtr(1), negative);
        Assert.Equal([(new Point(1, 2), 120), (new Point(3, 4), -240)], wheelEvents);
        Assert.Equal(0, horizontalEvents);
        Assert.Empty(context.Calls);
    }

    [Fact]
    public void ProcessHookMessage_HorizontalWheelUsesSignedDeltaAndCopiesHandled()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var horizontalEvents = new List<(Point Location, int Delta)>();
        var wheelEvents = 0;
        hook.MouseHorizontalWheel += (_, e) =>
        {
            horizontalEvents.Add((e.Location, e.Delta));
            e.Handled = true;
        };
        hook.MouseWheel += (_, _) => wheelEvents++;

        var result = hook.ProcessHookMessage(0, WmMouseHWheel, new Point(7, 8), WheelData(-120));

        Assert.Equal(new IntPtr(1), result);
        Assert.Equal([(new Point(7, 8), -120)], horizontalEvents);
        Assert.Equal(0, wheelEvents);
        Assert.Empty(context.Calls);
    }

    [Fact]
    public void ProcessHookMessage_ButtonHandlerCanSwallowEvent()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        hook.LeftButtonDown += (_, e) => e.Handled = true;

        var result = hook.ProcessHookMessage(0, WmLButtonDown, new Point(1, 1));

        Assert.Equal(new IntPtr(1), result);
        Assert.Empty(context.Calls);
    }

    [Fact]
    public void ProcessHookMessage_InjectedEventIsPassthrough()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var raised = 0;
        hook.LeftButtonDown += (_, _) => raised++;

        var result = hook.ProcessHookMessage(
            5,
            WmLButtonDown,
            new Point(9, 9),
            injected: true);

        Assert.Equal(context.NextResult, result);
        Assert.Equal(0, raised);
        var call = Assert.Single(context.Calls);
        Assert.Equal(5, call.NCode);
        Assert.Equal(new IntPtr(WmLButtonDown), call.WParam);
    }

    [Fact]
    public void ProcessHookMessage_NegativeCodeIsPassthroughEvenWhenInjected()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var raised = 0;
        hook.MouseWheel += (_, _) => raised++;

        var result = hook.ProcessHookMessage(
            -1,
            WmMouseWheel,
            new Point(9, 9),
            WheelData(120),
            injected: true);

        Assert.Equal(context.NextResult, result);
        Assert.Equal(0, raised);
        var call = Assert.Single(context.Calls);
        Assert.Equal(-1, call.NCode);
        Assert.Equal(new IntPtr(WmMouseWheel), call.WParam);
    }

    [Fact]
    public void ProcessHookMessage_UnknownMessageIsPassthroughWithoutInvokingHandlers()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var raised = 0;
        hook.LeftButtonDown += (_, _) => raised++;
        hook.MouseMove += (_, _) => raised++;
        hook.MouseWheel += (_, _) => raised++;

        var result = hook.ProcessHookMessage(0, 0x0400, new Point(5, 6));

        Assert.Equal(context.NextResult, result);
        Assert.Equal(0, raised);
        Assert.Single(context.Calls);
    }

    [Fact]
    public void ProcessHookMessage_HandlerExceptionIsSwallowedAndEventIsNotHandled()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        hook.LeftButtonDown += (_, _) => throw new InvalidOperationException("boom");
        hook.MouseWheel += (_, e) =>
        {
            e.Handled = true;
            throw new InvalidOperationException("wheel boom");
        };

        var buttonResult = hook.ProcessHookMessage(0, WmLButtonDown, new Point(1, 1));
        var wheelResult = hook.ProcessHookMessage(0, WmMouseWheel, new Point(2, 2), WheelData(120));

        Assert.Equal(context.NextResult, buttonResult);
        Assert.Equal(context.NextResult, wheelResult);
        Assert.Equal(2, context.Calls.Count);
    }

    [Fact]
    public void ProcessHookCallback_ReadsNativePointerStructAndInjectedFlag()
    {
        var context = CreateHook();
        using var hook = context.Hook;
        var wheelEvents = new List<(Point Location, int Delta)>();
        hook.MouseWheel += (_, e) =>
        {
            wheelEvents.Add((e.Location, e.Delta));
            e.Handled = true;
        };

        var data = new NativeMouseHookData
        {
            Point = new NativePoint { X = 100, Y = 200 },
            MouseData = WheelData(-240),
            Flags = 0
        };
        var handled = InvokeCallback(hook, 0, WmMouseWheel, data);

        Assert.Equal(new IntPtr(1), handled);
        Assert.Equal([(new Point(100, 200), -240)], wheelEvents);
        Assert.Empty(context.Calls);

        data.Flags = LlmhfInjected;
        var passthrough = InvokeCallback(hook, 0, WmMouseWheel, data);

        Assert.Equal(context.NextResult, passthrough);
        Assert.Single(wheelEvents);
        var call = Assert.Single(context.Calls);
        Assert.Equal(0, call.NCode);
        Assert.Equal(new IntPtr(WmMouseWheel), call.WParam);
    }

    [Fact]
    public void Lifecycle_DisposeBeforeStartIsIdempotentAndStartAfterDisposeThrows()
    {
        var context = CreateHook();

        context.Hook.Dispose();
        context.Hook.Dispose();

        Assert.Throws<ObjectDisposedException>(() => context.Hook.Start());
    }

    private static HookContext CreateHook()
    {
        var calls = new List<HookCall>();
        var nextResult = new IntPtr(0x1234);
        var hook = new MouseHook(new MouseHookDependencies
        {
            CallNextHookEx = (hookId, nCode, wParam, lParam) =>
            {
                calls.Add(new HookCall(hookId, nCode, wParam, lParam));
                return nextResult;
            }
        });
        return new HookContext(hook, calls, nextResult);
    }

    private static uint WheelData(int delta)
    {
        return unchecked((uint)(ushort)(short)delta << 16);
    }

    private static IntPtr InvokeCallback(MouseHook hook, int nCode, int message, NativeMouseHookData data)
    {
        var size = Marshal.SizeOf<NativeMouseHookData>();
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(data, pointer, false);
            return hook.ProcessHookCallback(nCode, new IntPtr(message), pointer);
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }

    private sealed record HookContext(MouseHook Hook, List<HookCall> Calls, IntPtr NextResult);

    private sealed record HookCall(IntPtr HookId, int NCode, IntPtr WParam, IntPtr LParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMouseHookData
    {
        public NativePoint Point;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }
}
