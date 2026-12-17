using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 已解析手势规则的派发器：解析目标窗口 → 拒绝桌面/Shell 窗口 → 后台队列或前台激活 → 执行。
/// 滚轮规则和松键规则共用这份实现；识别事件、日志键和诊断上报仍由 <see cref="GestureService"/>
/// 负责，失败事件经 <see cref="ActionFailed"/> 回到调用方。
/// </summary>
internal sealed class ActionDispatcher
{
    /// <summary>日志来源保持 <c>GestureService</c>，避免拆分后日志检索方式发生变化。</summary>
    private const string LogSource = "GestureService";

    private const int HotkeyForegroundWaitMilliseconds = 150;
    private const int HotkeyForegroundPollMilliseconds = 10;

    private readonly ActionExecutor actionExecutor;
    private readonly Action<Action> post;
    private readonly Func<bool> isDisposed;
    private readonly ConcurrentQueue<PendingAction> pendingActions = new();
    private int workerScheduled;

    public ActionDispatcher(ActionExecutor actionExecutor, Action<Action> post, Func<bool> isDisposed)
    {
        this.actionExecutor = actionExecutor;
        this.post = post;
        this.isDisposed = isDisposed;
    }

    /// <summary>后台动作执行失败时触发；事件已投递到 UI 线程，并已校验服务未释放。</summary>
    public event EventHandler<GestureActionFailedEventArgs>? ActionFailed;

    /// <summary>
    /// 解析目标窗口并派发一次动作。<paramref name="usesStartWindow"/> 为 true 时使用抬手窗口，
    /// 否则取当前前台窗口；返回值的两个时间戳供调用方上报启动诊断。
    /// </summary>
    public ActionDispatchResult Dispatch(
        GestureRule rule,
        bool usesStartWindow,
        IntPtr startWindow,
        long sessionId,
        IReadOnlyList<Point> path,
        IReadOnlyList<GestureDirection> pattern)
    {
        var targetWindow = usesStartWindow ? startWindow : NativeMethods.GetForegroundWindow();
        // Only real application windows may receive window control. Desktop, taskbar,
        // task view, Alt+Tab switcher, start menu, search, shell flyouts and hidden or
        // cloaked windows are rejected: sending them ShowWindow/WM_CLOSE can hang or
        // crash explorer.exe.
        var isRejectedWindowControlTarget = rule.Action is WindowControlAction &&
                                            targetWindow != IntPtr.Zero &&
                                            !WindowControlTargetPolicy.IsWindowControlTarget(targetWindow);
        var targetCheckedAt = Stopwatch.GetTimestamp();
        if (isRejectedWindowControlTarget)
        {
            return new ActionDispatchResult(
                ActionDispatchOutcome.NonApplicationWindowControlIgnored,
                targetCheckedAt,
                targetCheckedAt);
        }

        if (RunsInBackground(rule))
        {
            if (usesStartWindow && startWindow == IntPtr.Zero)
            {
                return new ActionDispatchResult(
                    ActionDispatchOutcome.StartWindowUnresolved,
                    targetCheckedAt,
                    targetCheckedAt);
            }

            Enqueue(new PendingAction(
                sessionId,
                path,
                pattern,
                rule,
                targetWindow,
                usesStartWindow,
                path.Count > 0 ? path[^1] : null));
            return new ActionDispatchResult(
                ActionDispatchOutcome.Dispatched,
                targetCheckedAt,
                Stopwatch.GetTimestamp());
        }

        if (usesStartWindow)
        {
            if (startWindow == IntPtr.Zero)
            {
                return new ActionDispatchResult(
                    ActionDispatchOutcome.StartWindowUnresolved,
                    targetCheckedAt,
                    targetCheckedAt);
            }

            SetForegroundWindowForAction(startWindow);
        }

        var foregroundActivatedAt = Stopwatch.GetTimestamp();
        actionExecutor.Execute(rule, targetWindow, location: path.Count > 0 ? path[^1] : null);
        return new ActionDispatchResult(
            ActionDispatchOutcome.Executed,
            targetCheckedAt,
            foregroundActivatedAt);
    }

    private void Enqueue(PendingAction action)
    {
        pendingActions.Enqueue(action);
        ScheduleWorker();
    }

    private void ScheduleWorker()
    {
        if (Interlocked.Exchange(ref workerScheduled, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem<object?>(static state =>
            {
                ((ActionDispatcher)state!).ProcessPendingActions();
            }, this, preferLocal: false);
        }
    }

    private void ProcessPendingActions()
    {
        try
        {
            while (pendingActions.TryDequeue(out var pendingAction))
            {
                if (isDisposed())
                {
                    continue;
                }

                var startedAt = Stopwatch.GetTimestamp();
                var outcome = "completed";
                try
                {
                    if (pendingAction.ActivateTargetWindow)
                    {
                        SetForegroundWindowForAction(pendingAction.TargetWindow);
                    }

                    // Shortcut injection is delivered to whichever window owns the foreground
                    // queue. If activation was denied (foreground lock, another app stealing
                    // focus), sending anyway would type into the wrong window or nowhere at all,
                    // so give the target a short chance to become foreground. A minimized UWP
                    // frame or a shell surface cannot be replaced at all, so that is detected
                    // without waiting. When activation is impossible, a single-key action is
                    // posted straight to the target window instead of being dropped.
                    if (pendingAction.Rule.Action is HotkeyAction hotkey &&
                        !EnsureHotkeyTargetForeground(pendingAction.TargetWindow, out var foregroundOutcome))
                    {
                        var reason = HotkeyDeliveryPolicy.Describe(foregroundOutcome);
                        if (ActionExecutor.TryPostHotkeyToTarget(hotkey, pendingAction.TargetWindow))
                        {
                            outcome = "hotkey-posted-to-target";
                            AppLogger.Information(
                                LogSource,
                                "hotkey-posted-to-target",
                                $"Posted hotkey action '{pendingAction.Rule.ActionName}' for session {pendingAction.SessionId} to target window 0x{pendingAction.TargetWindow.ToInt64():X} ({reason}).");
                            continue;
                        }
                        else
                        {
                            outcome = "hotkey-target-not-foreground";
                            AppLogger.Warning(
                                LogSource,
                                "hotkey-target-not-foreground",
                                $"Skipped hotkey action '{pendingAction.Rule.ActionName}' for session {pendingAction.SessionId}: target window 0x{pendingAction.TargetWindow.ToInt64():X} did not become foreground ({reason}).");
                            continue;
                        }
                    }

                    actionExecutor.Execute(pendingAction.Rule, pendingAction.TargetWindow, location: pendingAction.Location);
                }
                catch (Exception exception)
                {
                    outcome = $"failed:{exception.GetType().Name}";
                    AppLogger.Error(LogSource, "background-action-failed", $"Background gesture action failed. Session: {pendingAction.SessionId}; action: {pendingAction.Rule.ActionName}; pattern: {string.Join(",", pendingAction.Pattern)}.", exception);
                    var failedAction = pendingAction;
                    post(() =>
                    {
                        if (!isDisposed())
                        {
                            ActionFailed?.Invoke(
                                this,
                                new GestureActionFailedEventArgs(
                                    failedAction.SessionId,
                                    failedAction.Path,
                                    failedAction.Pattern,
                                    failedAction.Rule.ActionName,
                                    exception));
                        }
                    });
                }
                finally
                {
                    GestureStartDiagnostics.ReportActionExecution(
                        pendingAction.SessionId,
                        startedAt,
                        Stopwatch.GetTimestamp(),
                        pendingAction.Rule.ActionName,
                        outcome);
                }
            }
        }
        finally
        {
            Volatile.Write(ref workerScheduled, 0);
            if (!pendingActions.IsEmpty)
            {
                ScheduleWorker();
            }
        }
    }

    private static bool RunsInBackground(GestureRule rule)
    {
        return rule.Action is HotkeyAction or WindowControlAction or ProgramAction;
    }

    /// <summary>
    /// Activates the gesture start window before running the matched action. Shell surfaces (task
    /// view, Alt+Tab switcher, taskbar, start menu, desktop) and non-interactive windows are skipped:
    /// activating them is meaningless and can make the shell dismiss or redraw the surface the user
    /// is currently interacting with.
    /// </summary>
    private static void SetForegroundWindowForAction(IntPtr window)
    {
        if (!WindowControlTargetPolicy.IsWindowControlTarget(window))
        {
            return;
        }

        NativeMethods.SetForegroundWindow(window);
    }

    /// <summary>
    /// Makes sure a hotkey action is injected into the intended window. The check only applies to
    /// real application windows: shell surfaces and unresolved targets keep the previous
    /// best-effort behavior. Returns false when the target could not be brought to the foreground
    /// within the short grace period (or cannot be brought forward at all).
    /// </summary>
    private static bool EnsureHotkeyTargetForeground(IntPtr window, out HotkeyForegroundOutcome outcome)
    {
        if (window == IntPtr.Zero || !WindowControlTargetPolicy.IsWindowControlTarget(window))
        {
            outcome = HotkeyForegroundOutcome.NotApplicable;
            return true;
        }

        if (IsForegroundWindow(window))
        {
            outcome = HotkeyForegroundOutcome.AlreadyForeground;
            return true;
        }

        if (HasUnrecoverableForeground())
        {
            // A minimized foreground window (UWP ApplicationFrameHost frames stay foreground after
            // SW_MINIMIZE) or a shell surface (taskbar, task view, ForegroundStaging) cannot be
            // replaced by a background process. Skip the grace period and let the caller fall back.
            outcome = HotkeyForegroundOutcome.ForegroundUnrecoverable;
            return false;
        }

        NativeMethods.SetForegroundWindow(window);
        var deadline = Environment.TickCount64 + HotkeyForegroundWaitMilliseconds;
        while (Environment.TickCount64 < deadline)
        {
            if (IsForegroundWindow(window))
            {
                outcome = HotkeyForegroundOutcome.Activated;
                return true;
            }

            Thread.Sleep(HotkeyForegroundPollMilliseconds);
        }

        outcome = IsForegroundWindow(window)
            ? HotkeyForegroundOutcome.Activated
            : HotkeyForegroundOutcome.ActivationDenied;
        return outcome == HotkeyForegroundOutcome.Activated;
    }

    private static bool HasUnrecoverableForeground()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            // No foreground window means the system allows SetForegroundWindow, keep trying.
            return false;
        }

        return HotkeyDeliveryPolicy.IsForegroundUnrecoverable(
            NativeMethods.IsIconic(foreground),
            ShellUiWindowHeuristics.IsShellUiWindow(
                NativeMethods.GetWindowClassName(foreground),
                WindowProcessCache.GetProcessName(foreground)));
    }

    private static bool IsForegroundWindow(IntPtr window)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == window)
        {
            return true;
        }

        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        if (NativeMethods.GetAncestor(foreground, NativeMethods.GetAncestorRoot) == window)
        {
            return true;
        }

        // An owned popup or modal dialog is still served by the target's UI thread, so injected
        // keys reach the same input queue even though the foreground handle differs.
        var foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        return foregroundThread != 0 &&
               foregroundThread == NativeMethods.GetWindowThreadProcessId(window, out _);
    }

    private sealed record PendingAction(
        long SessionId,
        IReadOnlyList<Point> Path,
        IReadOnlyList<GestureDirection> Pattern,
        GestureRule Rule,
        IntPtr TargetWindow,
        bool ActivateTargetWindow,
        Point? Location);
}

internal enum ActionDispatchOutcome
{
    Executed,
    Dispatched,
    NonApplicationWindowControlIgnored,
    StartWindowUnresolved
}

internal readonly record struct ActionDispatchResult(
    ActionDispatchOutcome Outcome,
    long TargetCheckedAt,
    long ForegroundActivatedAt)
{
    /// <summary>诊断字符串保持第 1 批之前的取值，日志消费方不需要跟着改。</summary>
    public string DescribeOutcome()
    {
        return Outcome switch
        {
            ActionDispatchOutcome.Dispatched => "dispatched",
            ActionDispatchOutcome.NonApplicationWindowControlIgnored => "non-application-window-control-ignored",
            ActionDispatchOutcome.StartWindowUnresolved => "start-window-unresolved",
            _ => "completed"
        };
    }
}
