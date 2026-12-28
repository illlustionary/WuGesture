using WuGesture.App.Configuration;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureServiceTests
{
    [Fact]
    public void ConfigurationUpdates_BeforeStart_AreAccepted()
    {
        using var service = new GestureService(new GestureMatcher([]));

        var exception = Record.Exception(() =>
        {
            service.UpdateMatcher(new GestureMatcher([]));
            service.ApplyGestureSensitivity(new GestureSensitivityUiSettings { Percent = 120 });
            service.UpdateExcludedApplications([]);
            service.UpdateExcludedApplications(null);
            service.UpdateEdgeClickActions(null);
            service.UpdateEdgeClickThickness(8);
            service.UpdateEdgeClickHintEnabled(true);
            service.UpdateEdgeFullscreenBehavior(true);
            service.SuppressEdgeClicksFor(TimeSpan.FromMilliseconds(10));
            service.UpdateFullscreenBehavior(true);
            service.UpdateDesktopBehavior(true);
            service.UpdateTargetWindowMode(null);
            service.SetPaused(false);
            service.StartRecording("recording-1");
            service.StopRecording();
        });

        Assert.Null(exception);
    }

    [Fact]
    public void Stop_BeforeStart_DoesNotThrowAndStillReleasesOnDispose()
    {
        var service = new GestureService(new GestureMatcher([]));
        service.UpdateMatcher(new GestureMatcher([]));

        var exception = Record.Exception(() =>
        {
            service.Stop();
            service.Dispose();
            service.Dispose();
        });

        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_IgnoresSubsequentLifecycleAndUpdateCalls()
    {
        var service = new GestureService(new GestureMatcher([]));
        service.Dispose();

        var exception = Record.Exception(() =>
        {
            service.UpdateMatcher(new GestureMatcher([]));
            service.ApplyGestureSensitivity(new GestureSensitivityUiSettings { Percent = 100 });
            service.UpdateExcludedApplications([]);
            service.UpdateEdgeClickActions([]);
            service.UpdateEdgeClickThickness(4);
            service.UpdateEdgeClickHintEnabled(false);
            service.UpdateEdgeFullscreenBehavior(false);
            service.SuppressEdgeClicksFor(TimeSpan.Zero);
            service.UpdateFullscreenBehavior(false);
            service.UpdateDesktopBehavior(false);
            service.UpdateTargetWindowMode("current-window");
            service.SetPaused(true);
            service.StartRecording("recording-2");
            service.StopRecording();
            service.Start();
            service.Stop();
        });

        Assert.Null(exception);
    }

    [Fact]
    public void HasNewerSession_ComparesAgainstNextSessionId()
    {
        using var service = new GestureService(new GestureMatcher([]));

        Assert.False(service.HasNewerSession(0));
        Assert.True(service.HasNewerSession(-1));
    }
}
