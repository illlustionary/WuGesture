namespace WuGesture.App.Tests;

public sealed class OverlayPositioningTests
{
    private static readonly Rectangle WorkArea = new(0, 0, 1920, 1040);
    private static readonly Size OverlaySize = new(260, 120);

    [Fact]
    public void ResolveBounds_CentersAtZeroOffsetAndStaysInsideWorkArea()
    {
        var centered = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, 0, 0);

        Assert.Equal(new Rectangle(830, 460, 260, 120), centered);

        var farRight = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, 5000, 5000);
        Assert.Equal(WorkArea.Right, farRight.Right);
        Assert.Equal(WorkArea.Bottom, farRight.Bottom);

        var farLeft = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, -5000, -5000);
        Assert.Equal(WorkArea.Left, farLeft.Left);
        Assert.Equal(WorkArea.Top, farLeft.Top);
    }

    [Fact]
    public void ResolveBounds_HandlesNegativeOriginWorkAreas()
    {
        var workArea = new Rectangle(-1680, 40, 1680, 1010);

        var bounds = OverlayPositionGeometry.ResolveBounds(workArea, OverlaySize, 0, 0);

        Assert.True(workArea.Contains(bounds));
        Assert.Equal(workArea.Left + ((workArea.Width - OverlaySize.Width) / 2), bounds.Left);
    }

    [Fact]
    public void ResolveOffset_IsRelativeToCenterAndClampsToContractRange()
    {
        var centered = OverlayPositionGeometry.ResolveBounds(WorkArea, OverlaySize, 0, 0);

        var (offsetX, offsetY) = OverlayPositionGeometry.ResolveOffset(WorkArea, OverlaySize, centered.Location);
        Assert.Equal(0, offsetX);
        Assert.Equal(0, offsetY);

        (offsetX, offsetY) = OverlayPositionGeometry.ResolveOffset(WorkArea, OverlaySize, new Point(5000, -5000));
        Assert.Equal(OverlayPositionGeometry.MaxOffset, offsetX);
        Assert.Equal(OverlayPositionGeometry.MinOffset, offsetY);
    }

    [Fact]
    public void Session_DragMovesWithinWorkAreaAndCompleteReportsChangedOffsets()
    {
        var session = OverlayPositioningSession.Begin(OverlayPositionTarget.Volume, WorkArea, OverlaySize, 0, 0);

        Assert.True(session.IsActive);
        Assert.False(session.IsDragging);
        Assert.True(session.Contains(session.Bounds.Location + new Size(10, 10)));
        Assert.False(session.Contains(new Point(WorkArea.Right + 10, 0)));

        Assert.False(session.TryBeginDrag(new Point(WorkArea.Right + 50, 0)));
        Assert.False(session.DragTo(new Point(100, 100)));

        var start = session.Bounds.Location;
        Assert.True(session.TryBeginDrag(start + new Size(20, 10)));
        Assert.True(session.IsDragging);
        Assert.True(session.DragTo(start + new Size(120, 60)));
        Assert.Equal(100, session.OffsetX);
        Assert.Equal(50, session.OffsetY);
        Assert.Equal(new Point(start.X + 100, start.Y + 50), session.Bounds.Location);

        // 拖出工作区时位置被夹在工作区内，偏移也夹在契约范围内。
        session.DragTo(new Point(100000, 100000));
        Assert.Equal(OverlayPositionGeometry.MaxOffset, session.OffsetX);
        Assert.Equal(OverlayPositionGeometry.MaxOffset, session.OffsetY);
        Assert.True(WorkArea.Contains(session.Bounds));

        session.DragTo(new Point(-100000, -100000));
        Assert.Equal(OverlayPositionGeometry.MinOffset, session.OffsetX);
        Assert.Equal(OverlayPositionGeometry.MinOffset, session.OffsetY);
        Assert.True(WorkArea.Contains(session.Bounds));

        var result = session.Complete();
        Assert.False(session.IsActive);
        Assert.False(session.IsDragging);
        Assert.True(result.Changed);
        Assert.Equal(session.OffsetX, result.OffsetX);
        Assert.Equal(session.OffsetY, result.OffsetY);
        Assert.False(session.DragTo(start));
    }

    [Fact]
    public void Session_CancelRestoresStartingOffsetsAndKeepsBoundsInSync()
    {
        var session = OverlayPositioningSession.Begin(OverlayPositionTarget.Brightness, WorkArea, OverlaySize, -40, 70);
        var originalBounds = session.Bounds;

        Assert.True(session.TryBeginDrag(session.Bounds.Location + new Size(5, 5)));
        Assert.True(session.DragTo(session.Bounds.Location + new Size(80, 40)));
        Assert.NotEqual(-40, session.OffsetX);

        var result = session.Cancel();
        Assert.False(result.Changed);
        Assert.Equal(-40, result.OffsetX);
        Assert.Equal(70, result.OffsetY);
        Assert.Equal(originalBounds, session.Bounds);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void Session_ClampsStartingOffsetsToContractRange()
    {
        var session = OverlayPositioningSession.Begin(OverlayPositionTarget.GestureHint, WorkArea, OverlaySize, 99999, -99999);

        Assert.Equal(OverlayPositionGeometry.MaxOffset, session.StartOffsetX);
        Assert.Equal(OverlayPositionGeometry.MinOffset, session.StartOffsetY);
        Assert.True(WorkArea.Contains(session.Bounds));
    }

    [Theory]
    [InlineData("volume", "volume")]
    [InlineData("Brightness", "brightness")]
    [InlineData("gestureHint", "gestureHint")]
    [InlineData("gesture-hint", "gestureHint")]
    public void TargetParsing_AcceptsKnownTargets(string wireValue, string expectedWire)
    {
        Assert.True(OverlayPositioningTargets.TryParse(wireValue, out var target));
        Assert.Equal(expectedWire, OverlayPositioningTargets.ToWire(target));
    }

    [Theory]
    [InlineData("")]
    [InlineData("position")]
    [InlineData("null")]
    public void TargetParsing_RejectsUnknownValues(string wireValue)
    {
        Assert.False(OverlayPositioningTargets.TryParse(wireValue, out _));
    }

    [Fact]
    public void TargetMapping_ReadsAndWritesIndependentVolumeBrightnessAndHintOffsets()
    {
        var uiSettings = new GestureUiSettings { LevelOsd = { ShareConfig = false } };

        OverlayPositioningTargets.SetOffsets(uiSettings, OverlayPositionTarget.Volume, 12, -34);
        OverlayPositioningTargets.SetOffsets(uiSettings, OverlayPositionTarget.Brightness, -56, 78);
        OverlayPositioningTargets.SetOffsets(uiSettings, OverlayPositionTarget.GestureHint, 90, -100);

        Assert.Equal((12, -34), OverlayPositioningTargets.GetOffsets(uiSettings, OverlayPositionTarget.Volume));
        Assert.Equal((-56, 78), OverlayPositioningTargets.GetOffsets(uiSettings, OverlayPositionTarget.Brightness));
        Assert.Equal((90, -100), OverlayPositioningTargets.GetOffsets(uiSettings, OverlayPositionTarget.GestureHint));
        Assert.Equal("volume", OverlayPositioningTargets.ToWire(OverlayPositionTarget.Volume));
        Assert.Equal("brightness", OverlayPositioningTargets.ToWire(OverlayPositionTarget.Brightness));
        Assert.Equal("gestureHint", OverlayPositioningTargets.ToWire(OverlayPositionTarget.GestureHint));
    }

    [Fact]
    public void TargetMapping_SharedLevelOsdConfigMapsBrightnessOffsetsToVolume()
    {
        var uiSettings = new GestureUiSettings();

        OverlayPositioningTargets.SetOffsets(uiSettings, OverlayPositionTarget.Volume, 12, -34);
        OverlayPositioningTargets.SetOffsets(uiSettings, OverlayPositionTarget.Brightness, -56, 78);

        Assert.Equal((-56, 78), OverlayPositioningTargets.GetOffsets(uiSettings, OverlayPositionTarget.Volume));
        Assert.Equal((-56, 78), OverlayPositioningTargets.GetOffsets(uiSettings, OverlayPositionTarget.Brightness));
        Assert.Equal((0, 0), OverlayPositioningTargets.GetOffsets(
            new GestureUiSettings { LevelOsd = { ShareConfig = true, Brightness = { OffsetX = 40, OffsetY = -20 } } },
            OverlayPositionTarget.Brightness));
    }

    [Theory]
    [InlineData("Started", "started")]
    [InlineData("Moved", "moved")]
    [InlineData("Ended", "ended")]
    [InlineData("Canceled", "canceled")]
    public void PhaseWireNames_MatchWebViewContract(string phaseName, string expected)
    {
        Assert.Equal(expected, OverlayPositioningPhases.ToWire(Enum.Parse<OverlayPositioningPhase>(phaseName)));
    }
}
