using System.Drawing;
using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class EdgeClickControllerTests
{
    private static readonly Point LeftEdgePoint = new(2, 400);

    [Fact]
    public void ResolveAtRelease_MatchesClickBindingWithinSlopAndRejectsOutsideConditions()
    {
        var binding = CreateClickBinding();
        var controller = CreateController();
        controller.UpdateActions([binding]);

        var resolved = controller.ResolveAtRelease(
            GestureInputButton.Left,
            LeftEdgePoint,
            new Point(4, 405));

        Assert.Same(binding, resolved);
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, new Point(9, 400)));
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Right, LeftEdgePoint, LeftEdgePoint));
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, new Point(30, 400), new Point(30, 400)));
    }

    [Fact]
    public void ResolveAtRelease_DisabledBindingDoesNotMatch()
    {
        var binding = CreateClickBinding();
        binding.Enabled = false;
        var controller = CreateController();
        controller.UpdateActions([binding]);

        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, LeftEdgePoint));
    }

    [Fact]
    public void ResolveAtRelease_HonorsSuspendedDisposedAndSuppressedGating()
    {
        var suspended = false;
        var disposed = false;
        var controller = CreateController(
            isDisposed: () => disposed,
            isSuspended: () => suspended);
        controller.UpdateActions([CreateClickBinding()]);

        Assert.NotNull(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, LeftEdgePoint));

        suspended = true;
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, LeftEdgePoint));
        suspended = false;

        disposed = true;
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, LeftEdgePoint));
        disposed = false;

        controller.SuppressFor(TimeSpan.FromSeconds(1));
        Assert.Null(controller.ResolveAtRelease(GestureInputButton.Left, LeftEdgePoint, LeftEdgePoint));
    }

    [Fact]
    public void TryBegin_WithoutClickBinding_DoesNotSwallowPress()
    {
        var controller = CreateController();
        var press = new MouseHookEventArgs(LeftEdgePoint);

        controller.TryBegin(press);

        Assert.False(press.Handled);
    }

    [Fact]
    public void TryBegin_CancelStillSwallowsReleaseWithoutExecutingOrHinting()
    {
        var callbacks = new List<Action>();
        var controller = CreateController(post: action => callbacks.Add(action));
        var binding = CreateClickBinding(hintEnabled: false);
        controller.UpdateActions([binding]);

        var press = new MouseHookEventArgs(LeftEdgePoint);
        controller.TryBegin(press);
        Assert.True(press.Handled);
        Assert.Empty(callbacks);

        controller.Cancel();
        var release = new MouseHookEventArgs(LeftEdgePoint);
        Assert.True(controller.TryComplete(release));
        Assert.True(release.Handled);
        Assert.Empty(callbacks);

        var lateRelease = new MouseHookEventArgs(LeftEdgePoint);
        Assert.False(controller.TryComplete(lateRelease));
        Assert.False(lateRelease.Handled);
    }

    [Fact]
    public void ShowSessionHint_HonorsGlobalAndPerBindingHintSwitches()
    {
        var controller = CreateController(post: action => action());
        var globalBinding = CreateClickBinding(mouseButton: GestureConfigContract.MouseButtons.Right);
        controller.UpdateActions([globalBinding]);

        var shown = new List<EdgeClickHintEventArgs>();
        var clearedCount = 0;
        controller.HintShown += (_, args) => shown.Add(args);
        controller.HintCleared += (_, _) => clearedCount++;

        controller.ShowSessionHint(LeftEdgePoint, GestureInputButton.Right);
        Assert.Single(shown);
        Assert.Equal(EdgeActionNameFormatter.GetHintName(globalBinding), shown[0].ActionName);
        Assert.Equal(LeftEdgePoint, shown[0].Location);

        controller.ShowSessionHint(LeftEdgePoint, GestureInputButton.Left);
        Assert.Single(shown);

        controller.UpdateHintEnabled(false);
        Assert.Equal(1, clearedCount);
        controller.ShowSessionHint(LeftEdgePoint, GestureInputButton.Right);
        Assert.Single(shown);

        var explicitHintBinding = CreateClickBinding(
            mouseButton: GestureConfigContract.MouseButtons.Right,
            hintEnabled: true);
        controller.UpdateActions([explicitHintBinding]);
        controller.ShowSessionHint(LeftEdgePoint, GestureInputButton.Right);
        Assert.Equal(2, shown.Count);
        Assert.Equal(EdgeActionNameFormatter.GetHintName(explicitHintBinding), shown[1].ActionName);
    }

    private static EdgeActionConfig CreateClickBinding(
        string mouseButton = GestureConfigContract.MouseButtons.Left,
        bool? hintEnabled = null)
    {
        return TestData.Edge(
            GestureConfigContract.EdgeTriggerTypes.Click,
            GestureConfigContract.EdgeLocations.Left,
            TestData.Window(GestureConfigContract.Operations.Minimize),
            mouseButton: mouseButton,
            hintEnabled: hintEnabled);
    }

    private static EdgeClickController CreateController(
        Action<Action>? post = null,
        Func<bool>? isDisposed = null,
        Func<bool>? isSuspended = null)
    {
        return new EdgeClickController(
            new ActionExecutor(),
            post ?? (action => action()),
            isDisposed ?? (() => false),
            isSuspended ?? (() => false));
    }
}
