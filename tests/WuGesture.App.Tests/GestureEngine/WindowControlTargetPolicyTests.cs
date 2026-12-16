using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class WindowControlTargetPolicyTests
{
    private sealed record FakeWindow(
        IntPtr Root,
        bool Visible = true,
        bool Cloaked = false,
        IntPtr Owner = default,
        string ClassName = "AppWindow",
        string ProcessName = "notepad",
        bool IsDesktop = false,
        bool Exists = true);

    private static readonly IntPtr Child = new(1);
    private static readonly IntPtr AppWindow = new(2);
    private static readonly IntPtr ShellWindow = new(3);
    private static readonly IntPtr DesktopWindow = new(4);

    [Fact]
    public void ZeroOrMissingWindow_IsRejectedBeforeAnyQuery()
    {
        var windows = new Dictionary<IntPtr, FakeWindow>();

        Assert.False(Evaluate(IntPtr.Zero, windows));
        Assert.False(Evaluate(new IntPtr(99), windows));
    }

    [Fact]
    public void UnresolvedRootWindow_IsRejected()
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [Child] = new(IntPtr.Zero)
        };

        Assert.False(Evaluate(Child, windows));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void HiddenOrCloakedRootWindow_IsRejected(bool visible, bool cloaked)
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [AppWindow] = new(AppWindow, Visible: visible, Cloaked: cloaked)
        };

        Assert.False(Evaluate(AppWindow, windows));
    }

    [Fact]
    public void OrdinaryApplicationWindow_IsAccepted()
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [AppWindow] = new(AppWindow)
        };

        Assert.True(Evaluate(AppWindow, windows));
    }

    [Fact]
    public void ChildWindow_IsEvaluatedThroughItsTopLevelRoot()
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            // Child carries a Shell class name; only the root's class/visibility may matter.
            [Child] = new(AppWindow, Visible: false, ClassName: "Shell_TrayWnd", ProcessName: "explorer"),
            [AppWindow] = new(AppWindow)
        };

        Assert.True(Evaluate(Child, windows));
    }

    [Fact]
    public void DesktopSurface_IsRejected()
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [DesktopWindow] = new(DesktopWindow, ClassName: "Progman", ProcessName: "explorer", IsDesktop: true)
        };

        Assert.False(Evaluate(DesktopWindow, windows));
    }

    [Theory]
    [InlineData("Shell_TrayWnd", "explorer")]
    [InlineData("WorkerW", "explorer")]
    [InlineData("XamlExplorerHostIslandWindow", "explorer")]
    [InlineData("RandomWindow", "SearchUI")]
    [InlineData("RandomWindow", "ShellExperienceHost")]
    [InlineData("RandomWindow", "explorer")]
    public void ShellWindowClassesAndShellHostProcesses_AreRejected(string className, string processName)
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [ShellWindow] = new(ShellWindow, ClassName: className, ProcessName: processName)
        };

        Assert.False(Evaluate(ShellWindow, windows));
    }

    [Theory]
    [InlineData("CabinetWClass")]
    [InlineData("ExploreWClass")]
    [InlineData("#32770")]
    public void ExplorerFolderAndDialogWindows_AreAccepted(string className)
    {
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [ShellWindow] = new(ShellWindow, ClassName: className, ProcessName: "explorer")
        };

        Assert.True(Evaluate(ShellWindow, windows));
    }

    [Fact]
    public void OwnerWindowInOwnedChain_IsCheckedForShellIdentity()
    {
        var shellOwner = new IntPtr(20);
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [AppWindow] = new(AppWindow, Owner: shellOwner),
            [shellOwner] = new(shellOwner, Owner: IntPtr.Zero, ClassName: "NotifyIconOverflowWindow", ProcessName: "explorer")
        };

        Assert.False(Evaluate(AppWindow, windows));
    }

    [Fact]
    public void ExplorerFolderOwnerInOwnedChain_IsAccepted()
    {
        var folderOwner = new IntPtr(21);
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [AppWindow] = new(AppWindow, Owner: folderOwner),
            [folderOwner] = new(folderOwner, Owner: IntPtr.Zero, ClassName: "CabinetWClass", ProcessName: "explorer")
        };

        Assert.True(Evaluate(AppWindow, windows));
    }

    [Fact]
    public void OwnerCycle_Terminates()
    {
        var other = new IntPtr(30);
        var windows = new Dictionary<IntPtr, FakeWindow>
        {
            [AppWindow] = new(AppWindow, Owner: other),
            [other] = new(other, Owner: AppWindow)
        };

        Assert.True(Evaluate(AppWindow, windows));
    }

    [Fact]
    public void RelatedWindowWalk_StopsAtMaximumDepth()
    {
        // The 33rd window in the owner chain is a Shell window; the existing cap only walks 32 nodes.
        var windows = new Dictionary<IntPtr, FakeWindow>();
        for (var index = 0; index < 33; index++)
        {
            var current = new IntPtr(100 + index);
            var owner = index + 1 < 33 ? new IntPtr(100 + index + 1) : IntPtr.Zero;
            windows[current] = new FakeWindow(
                current,
                Owner: owner,
                ClassName: index == 32 ? "Shell_TrayWnd" : "AppWindow",
                ProcessName: "notepad");
        }

        Assert.True(Evaluate(new IntPtr(100), windows));
    }

    private static bool Evaluate(IntPtr window, Dictionary<IntPtr, FakeWindow> windows)
    {
        return WindowControlTargetPolicy.IsWindowControlTarget(
            window,
            handle => windows.TryGetValue(handle, out var info) && info.Exists,
            handle => windows.TryGetValue(handle, out var info) ? info.Root : IntPtr.Zero,
            handle => windows.TryGetValue(handle, out var info) && info.Visible,
            handle => windows.TryGetValue(handle, out var info) && info.Cloaked,
            handle => windows.TryGetValue(handle, out var info) ? info.Owner : IntPtr.Zero,
            handle => windows.TryGetValue(handle, out var info) ? info.ClassName : "",
            handle => windows.TryGetValue(handle, out var info) ? info.ProcessName : "",
            handle => windows.TryGetValue(handle, out var info) && info.IsDesktop);
    }
}
