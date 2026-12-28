using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed partial class EdgeActionService : IDisposable
{
    private static readonly TimeSpan PollFailureLogInterval = TimeSpan.FromSeconds(10);

    private readonly object stateLock = new();
    private readonly MouseHook mouseHook = new();
    private readonly ActionExecutor actionExecutor = new();
    private readonly EdgeActionExecutor edgeActionExecutor;
    private readonly EdgeActionServiceDependencies dependencies;
    private readonly ApplicationExclusionMatcher exclusionMatcher = new();
    private readonly ManualResetEventSlim mousePollStop = new(initialState: true);
    private readonly object wheelQueueLock = new();
    private readonly LinkedList<WheelActionWorkItem> wheelActionQueue = new();
    private IReadOnlyList<EdgeActionConfig> actions;
    private SynchronizationContext? synchronizationContext;
    private EdgeLocation activeCorner = EdgeLocation.None;
    private EdgeLocation activeFrictionEdge = EdgeLocation.None;
    private readonly FrictionTracker frictionTracker = new();
    private Thread? mousePollThread;
    private readonly ThrottledLogGate pollFailureLogGate = new();
    private bool started;
    private volatile bool paused;
    private bool disableEdgeActionsInFullscreen;
    private volatile bool wheelActionsBlocked = true;
    private bool wheelWorkerRunning;
    private volatile bool disposed;
    private long suppressUntilTimestamp;

    public EdgeActionService(IEnumerable<EdgeActionConfig> actions)
        : this(actions, new EdgeActionServiceDependencies())
    {
    }

    internal EdgeActionService(IEnumerable<EdgeActionConfig> actions, EdgeActionServiceDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        this.actions = EdgeActionConfigNormalizer.Normalize(actions);
        this.dependencies = dependencies;
        edgeActionExecutor = new EdgeActionExecutor(actionExecutor);
    }

    public event EventHandler<EdgeActionFailedEventArgs>? EdgeActionFailed;

    public event EventHandler<EdgeScrollHintEventArgs>? EdgeScrollHintRequested;

    public void UpdateActions(IEnumerable<EdgeActionConfig> nextActions)
    {
        lock (stateLock)
        {
            actions = EdgeActionConfigNormalizer.Normalize(nextActions);
            frictionTracker.Reset();
        }
    }

    public void UpdateExcludedApplications(IEnumerable<ExcludedApplicationConfig>? applications)
    {
        lock (stateLock)
        {
            exclusionMatcher.Update(applications);
            wheelActionsBlocked = true;
            if (IsEdgeActionExcluded())
            {
                activeCorner = EdgeLocation.None;
                activeFrictionEdge = EdgeLocation.None;
                frictionTracker.Reset();
            }
        }
    }

    public void UpdateFullscreenBehavior(bool disableEdgeActions)
    {
        lock (stateLock)
        {
            disableEdgeActionsInFullscreen = disableEdgeActions;
            wheelActionsBlocked = true;
            if (IsDisabledInFullscreen())
            {
                ResetActiveState();
            }
        }
    }

    public void SetPaused(bool isPaused)
    {
        lock (stateLock)
        {
            paused = isPaused;
            wheelActionsBlocked = isPaused;
            if (paused)
            {
                ResetActiveState();
            }
        }
    }

    public void Start()
    {
        if (disposed || started)
        {
            return;
        }

        synchronizationContext = SynchronizationContext.Current;
        mouseHook.MouseWheel += OnMouseWheel;
        StartMousePolling();
        try
        {
            mouseHook.Start();
        }
        catch
        {
            StopMousePolling();
            mouseHook.MouseWheel -= OnMouseWheel;
            throw;
        }

        started = true;
    }

    public void Stop()
    {
        if (!started)
        {
            return;
        }

        StopMousePolling();
        mouseHook.MouseWheel -= OnMouseWheel;
        mouseHook.Dispose();
        lock (wheelQueueLock)
        {
            wheelActionQueue.Clear();
        }
        started = false;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        Stop();
        mousePollStop.Dispose();
    }

    private void Post(Action action)
    {
        if (dependencies.Post is { } post)
        {
            post(action);
            return;
        }

        UiThreadDispatcher.Post(synchronizationContext, action);
    }
}
