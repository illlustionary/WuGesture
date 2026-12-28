using System.Drawing;
using System.Globalization;

namespace WuGesture.App.GestureEngine;

internal readonly record struct BrightnessAdjustmentResult(bool Applied, int Level, BrightnessChannel Channel);

/// <summary>
/// 按手势发生位置定位目标显示器并调节系统亮度：先对目标屏做 DDC/CI 读写自检，可写则走 DDC/CI；
/// 否则仅当目标屏本身命中 WMI 亮度实例（通常即内置屏）时走 WMI；两者都不可用或写入失败则判定为
/// 不支持，不再降级到 Gamma 等软件调光。
/// 能力缓存只在 <see cref="BrightnessAdjustmentQueue"/> 的串行工作循环中读写；
/// <see cref="InvalidateCache"/> 允许从显示设置变化等回调线程调用，但只递增缓存代数。
/// </summary>
internal sealed class BrightnessController
{
    private readonly BrightnessControllerDependencies dependencies;
    private readonly MonitorCapabilityCache capabilityCache = new();

    /// <summary>
    /// 亮度调节（串行队列）与「亮度调节检测」（后台任务）共用同一把锁，避免两边同时读写 DDC/CI
    /// 或 WMI 亮度，也保证诊断不会与队列并发访问 <see cref="capabilityCache"/>；诊断本身不读写缓存。
    /// </summary>
    private readonly object hardwareSync = new();

    public BrightnessController()
        : this(new BrightnessControllerDependencies())
    {
    }

    internal BrightnessController(BrightnessControllerDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        this.dependencies = dependencies;
    }

    /// <summary>应用内共享实例，让调节队列与显示设置变化的缓存失效作用于同一份能力缓存。</summary>
    internal static BrightnessController Shared { get; } = new();

    /// <summary>显示器拓扑变化时让所有按屏能力缓存失效；下一个亮度动作会重新探测。</summary>
    public void InvalidateCache()
    {
        capabilityCache.Invalidate();
    }

    /// <summary>
    /// 对 <paramref name="anchor"/> 所在显示器执行一次亮度增减：每次先读取目标屏真实当前值，
    /// 再按 delta 计算目标值并写入，返回回读到的真实亮度。
    /// </summary>
    public BrightnessAdjustmentResult Adjust(Point anchor, int delta)
    {
        lock (hardwareSync)
        {
            return AdjustCore(anchor, delta);
        }
    }

    /// <summary>
    /// 枚举当前所有活动显示器并逐屏诊断亮度支持情况（主屏优先、其余保持枚举顺序）。
    /// 检测是无破坏性的：DDC/CI 与 WMI 都只读取当前值、写回当前值并回读校验，不改变亮度、不写配置；
    /// 也不会写入调节用的 <see cref="capabilityCache"/>，与亮度队列互不影响。
    /// </summary>
    public IReadOnlyList<BrightnessDiagnosticDisplay> DiagnoseAll()
    {
        lock (hardwareSync)
        {
            return DiagnoseAllCore();
        }
    }

    private BrightnessAdjustmentResult AdjustCore(Point anchor, int delta)
    {
        var target = ResolveTarget(anchor);
        if (target.Handle == IntPtr.Zero)
        {
            return new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported);
        }

        var channel = GetChannel(target);
        if (channel == BrightnessChannel.Ddc)
        {
            if (TryAdjustDdc(target.Handle, delta, out var readBack))
            {
                return new BrightnessAdjustmentResult(true, readBack, BrightnessChannel.Ddc);
            }

            // 探测时可用但本次读写失败（接触不良、OSD 锁定等）：丢弃缓存按最新能力再判定一次。
            capabilityCache.Remove(target.CacheKey);
            channel = GetChannel(target);
        }

        if (channel == BrightnessChannel.Wmi && TryAdjustWmi(target.DeviceId, delta, out var wmiReadBack))
        {
            return new BrightnessAdjustmentResult(true, wmiReadBack, BrightnessChannel.Wmi);
        }

        return new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported);
    }

    private BrightnessChannel GetChannel(MonitorTarget target)
    {
        if (capabilityCache.TryGet(target.CacheKey, out var cached))
        {
            return cached;
        }

        var ddcOutcome = ProbeDdc(target.Handle).Outcome;
        var wmiMatched = ddcOutcome != DdcProbeOutcome.Writable && HasWmiBrightnessTarget(target.DeviceId);
        var channel = BrightnessChannelPolicy.SelectChannel(ddcOutcome, wmiMatched);
        capabilityCache.Set(target.CacheKey, channel);
        AppLogger.Information(
            "BrightnessController",
            "brightness-channel-probed",
            $"Monitor {target.DeviceName} ({target.DeviceId}) channel: {channel}; DDC probe: {ddcOutcome}.");
        return channel;
    }

    private MonitorTarget ResolveTarget(Point anchor)
    {
        var handle = dependencies.Hardware.MonitorFromPoint(anchor);
        if (handle == IntPtr.Zero)
        {
            return default;
        }

        var info = dependencies.Hardware.GetMonitorInfo(handle);
        var deviceName = info.DeviceName;
        var deviceId = info.DeviceId;
        var cacheKey = $"{handle.ToInt64():X}|{deviceName}|{deviceId}";
        return new MonitorTarget(handle, deviceName, deviceId, cacheKey);
    }

    private DdcProbeResult ProbeDdc(IntPtr hmonitor)
    {
        using var session = dependencies.Hardware.TryOpenPhysicalMonitors(hmonitor);
        if (session is null)
        {
            return new DdcProbeResult(DdcProbeOutcome.Unusable, null);
        }

        var bestOutcome = DdcProbeOutcome.Unusable;
        int? bestBrightness = null;
        foreach (var monitorHandle in session.Handles)
        {
            if (monitorHandle == IntPtr.Zero)
            {
                continue;
            }

            var readSucceeded = dependencies.Hardware.TryGetMonitorBrightness(
                monitorHandle,
                out var min,
                out var current,
                out var max);
            var hasValidRange = readSucceeded && max > min;
            if (!hasValidRange)
            {
                continue;
            }

            var currentPercent = BrightnessChannelPolicy.MapDdcToPercent(current, min, max);

            // 写回当前值即可验证写通道，不造成可见亮度跳变，再回读确认值没有被改坏。
            var setSucceeded = dependencies.Hardware.SetMonitorBrightness(monitorHandle, current);
            var readBackVerified = false;
            if (setSucceeded &&
                dependencies.Hardware.TryGetMonitorBrightness(monitorHandle, out _, out var readBackCurrent, out _))
            {
                readBackVerified = BrightnessChannelPolicy.IsDdcReadbackAcceptable(current, readBackCurrent, min, max);
            }

            var outcome = BrightnessChannelPolicy.EvaluateDdcProbe(
                readSucceeded,
                hasValidRange,
                setSucceeded,
                readBackVerified);
            if (outcome == DdcProbeOutcome.Writable)
            {
                return new DdcProbeResult(DdcProbeOutcome.Writable, currentPercent);
            }

            if (outcome == DdcProbeOutcome.ReadOnly)
            {
                if (bestOutcome != DdcProbeOutcome.ReadOnly)
                {
                    bestOutcome = DdcProbeOutcome.ReadOnly;
                    bestBrightness = currentPercent;
                }
            }
            else if (bestOutcome == DdcProbeOutcome.Unusable && bestBrightness is null)
            {
                // 读取成功但写回/回读校验失败时，仍可展示读到的当前亮度。
                bestBrightness = currentPercent;
            }
        }

        return new DdcProbeResult(bestOutcome, bestBrightness);
    }

    private bool TryAdjustDdc(IntPtr hmonitor, int delta, out int readBackLevel)
    {
        readBackLevel = 0;
        using var session = dependencies.Hardware.TryOpenPhysicalMonitors(hmonitor);
        if (session is null)
        {
            return false;
        }

        foreach (var monitorHandle in session.Handles)
        {
            if (monitorHandle == IntPtr.Zero)
            {
                continue;
            }

            if (!dependencies.Hardware.TryGetMonitorBrightness(monitorHandle, out var min, out var current, out var max) ||
                max <= min)
            {
                continue;
            }

            var currentLevel = BrightnessChannelPolicy.MapDdcToPercent(current, min, max);
            var nextLevel = BrightnessChannelPolicy.ComputeNextLevel(currentLevel, delta);
            var targetRaw = BrightnessChannelPolicy.MapPercentToDdc(nextLevel, min, max);
            if (!dependencies.Hardware.SetMonitorBrightness(monitorHandle, targetRaw))
            {
                continue;
            }

            // DDC/CI 写入后显示器内部回读也可能短暂滞后：在约 200ms 上限内轮询回读，
            // 仍按原有容差判定；超限仍不匹配才尝试下一个物理显示器。
            var readBackLevelCandidate = 0;
            var readBackVerified = false;
            for (var attempt = 1; attempt <= BrightnessChannelPolicy.DdcReadbackMaxAttempts; attempt++)
            {
                if (attempt > 1)
                {
                    dependencies.Sleep(BrightnessChannelPolicy.DdcReadbackPollIntervalMilliseconds);
                }

                var readSucceeded = dependencies.Hardware.TryGetMonitorBrightness(
                    monitorHandle,
                    out _,
                    out var readBackRaw,
                    out var readBackMax);
                var decision = BrightnessChannelPolicy.EvaluateDdcWriteAttempt(
                    readSucceeded,
                    readBackRaw,
                    min,
                    readBackMax,
                    targetRaw,
                    attempt,
                    BrightnessChannelPolicy.DdcReadbackMaxAttempts);
                if (decision == ReadbackPollOutcome.Succeeded)
                {
                    readBackLevelCandidate = BrightnessChannelPolicy.MapDdcToPercent(readBackRaw, min, readBackMax);
                    readBackVerified = true;
                    break;
                }

                if (decision == ReadbackPollOutcome.Failed)
                {
                    break;
                }
            }

            if (!readBackVerified)
            {
                continue;
            }

            readBackLevel = readBackLevelCandidate;
            return true;
        }

        return false;
    }

    private IReadOnlyList<BrightnessDiagnosticDisplay> DiagnoseAllCore()
    {
        var handles = dependencies.Hardware.EnumerateActiveMonitors();
        if (handles.Count == 0)
        {
            AppLogger.Warning(
                "BrightnessController",
                "brightness-diagnostic-no-monitors",
                "No active monitors were found during brightness diagnostics.");
            return [];
        }

        var brightnessInstances = ReadWmiInstanceNamesSafe("WmiMonitorBrightness");
        var methodInstances = ReadWmiInstanceNamesSafe("WmiMonitorBrightnessMethods");
        var identities = ReadWmiMonitorIdentities();
        var results = new List<BrightnessDiagnosticDisplay>(handles.Count);
        foreach (var handle in handles)
        {
            results.Add(DiagnoseMonitor(handle, brightnessInstances, methodInstances, identities));
        }

        return BrightnessDiagnosticPolicy.Sort(results);
    }

    private BrightnessDiagnosticDisplay DiagnoseMonitor(
        IntPtr handle,
        IReadOnlyList<string> wmiBrightnessInstances,
        IReadOnlyList<string> wmiMethodInstances,
        IReadOnlyList<BrightnessWmiMonitorIdentity> wmiIdentities)
    {
        var info = dependencies.Hardware.GetMonitorInfo(handle);
        var deviceName = info.DeviceName;
        var isPrimary = info.IsPrimary;
        var deviceId = info.DeviceId;
        var modelId = BrightnessDiagnosticPolicy.ExtractModelId(deviceId);
        var identity = wmiIdentities.FirstOrDefault(item =>
            BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, item.InstanceName));
        var displayName = BrightnessDiagnosticPolicy.ResolveDisplayName(
            modelId,
            identity.ManufacturerName,
            identity.FriendlyName,
            deviceName,
            deviceId);

        var ddc = ProbeDdc(handle);
        var wmiMatched = deviceId.Length > 0 &&
            wmiBrightnessInstances.Any(name => BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, name)) &&
            wmiMethodInstances.Any(name => BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, name));
        var wmiOutcome = WmiProbeOutcome.Unmatched;
        int? wmiBrightness = null;
        if (wmiMatched)
        {
            var probe = ProbeWmi(deviceId);
            wmiOutcome = probe.Outcome;
            wmiBrightness = probe.Brightness;
        }

        var decision = BrightnessDiagnosticPolicy.Evaluate(new BrightnessDiagnosticProbe(
            ddc.Outcome,
            ddc.Brightness,
            wmiMatched,
            wmiOutcome,
            wmiBrightness));

        AppLogger.Information(
            "BrightnessController",
            "brightness-diagnostic-probed",
            $"Monitor {deviceName} ({deviceId}) channel: {decision.Channel}; DDC probe: {ddc.Outcome}; WMI matched: {wmiMatched}; WMI probe: {wmiOutcome}.");

        return new BrightnessDiagnosticDisplay
        {
            DeviceName = deviceName,
            DeviceId = deviceId,
            ModelId = modelId,
            DisplayName = displayName,
            IsPrimary = isPrimary,
            IsWmiMatched = wmiMatched,
            WmiOutcome = decision.WmiOutcome,
            DdcOutcome = decision.DdcOutcome,
            Channel = decision.Channel,
            CurrentBrightness = decision.CurrentBrightness,
            Supported = decision.Supported,
            Reason = decision.Reason
        };
    }

    private WmiProbeResult ProbeWmi(string deviceId)
    {
        try
        {
            var currentLevel = dependencies.Hardware.ReadWmiBrightness(deviceId);
            if (currentLevel is null)
            {
                return new WmiProbeResult(WmiProbeOutcome.Unreadable, null);
            }

            var current = currentLevel.Value;
            var writeResult = dependencies.Hardware.TrySetWmiBrightness(deviceId, current);
            if (writeResult is null)
            {
                return new WmiProbeResult(WmiProbeOutcome.WriteFailed, current);
            }

            // 写回当前值验证写通道（不改变亮度），随后回读；ReturnValue 判定与调节一致。
            var returnValue = writeResult.Value.ReturnValue;
            var readBack = dependencies.Hardware.ReadWmiBrightness(deviceId);
            if (readBack is null)
            {
                return new WmiProbeResult(WmiProbeOutcome.WriteFailed, current);
            }

            if (!BrightnessChannelPolicy.IsWmiWriteSuccessful(returnValue, readBack.Value, current))
            {
                LogWmiWriteFailure(deviceId, returnValue, current, readBack, attempts: 1, eventName: "brightness-diagnostic-wmi-write-failed");
                return new WmiProbeResult(WmiProbeOutcome.WriteFailed, readBack);
            }

            return new WmiProbeResult(WmiProbeOutcome.Writable, readBack);
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "BrightnessController",
                "wmi-brightness-diagnostic-failed",
                $"Failed to probe brightness through WMI for {deviceId}: {exception.Message}");
            return new WmiProbeResult(WmiProbeOutcome.WriteFailed, null);
        }
    }

    private List<BrightnessWmiMonitorIdentity> ReadWmiMonitorIdentities()
    {
        var identities = new List<BrightnessWmiMonitorIdentity>();
        try
        {
            identities.AddRange(dependencies.Hardware.ReadWmiMonitorIdentities());
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "BrightnessController",
                "wmi-monitor-id-read-failed",
                $"Failed to query WMI monitor identities: {exception.Message}");
        }

        return identities;
    }

    private bool HasWmiBrightnessTarget(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        try
        {
            var brightnessInstances = dependencies.Hardware.ReadWmiInstanceNames("WmiMonitorBrightness");
            if (!brightnessInstances.Any(name => BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, name)))
            {
                return false;
            }

            var methodInstances = dependencies.Hardware.ReadWmiInstanceNames("WmiMonitorBrightnessMethods");
            return methodInstances.Any(name => BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, name));
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "BrightnessController",
                "wmi-brightness-probe-failed",
                $"Failed to query WMI brightness instances for {deviceId}: {exception.Message}");
            return false;
        }
    }

    private IReadOnlyList<string> ReadWmiInstanceNamesSafe(string className)
    {
        try
        {
            return dependencies.Hardware.ReadWmiInstanceNames(className);
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "BrightnessController",
                "wmi-brightness-probe-failed",
                $"Failed to query WMI brightness instances ({className}): {exception.Message}");
            return [];
        }
    }

    private void LogWmiWriteFailure(
        string deviceId,
        uint? returnValue,
        int expected,
        int? readBack,
        int attempts,
        string eventName)
    {
        var readBackText = readBack?.ToString(CultureInfo.InvariantCulture) ?? "unavailable";
        AppLogger.Warning(
            "BrightnessController",
            eventName,
            string.Create(
                CultureInfo.InvariantCulture,
                $"WMI brightness write for {deviceId} failed: ReturnValue={returnValue?.ToString(CultureInfo.InvariantCulture) ?? "null"}, expected {expected}, read back {readBackText}, attempts {attempts}."));
    }

    private bool TryAdjustWmi(string deviceId, int delta, out int readBackLevel)
    {
        readBackLevel = 0;
        try
        {
            var currentLevel = dependencies.Hardware.ReadWmiBrightness(deviceId);
            if (currentLevel is null)
            {
                return false;
            }

            var nextLevel = BrightnessChannelPolicy.ComputeNextLevel(currentLevel.Value, delta);
            var writeResult = dependencies.Hardware.TrySetWmiBrightness(deviceId, nextLevel);
            if (writeResult is null)
            {
                return false;
            }

            var returnValue = writeResult.Value.ReturnValue;
            if (returnValue is { } status && status != 0)
            {
                // 显式非 0：驱动/固件明确拒绝写入，立即失败不重试。
                LogWmiWriteFailure(deviceId, returnValue, nextLevel, readBack: null, attempts: 1, eventName: "wmi-brightness-write-failed");
                return false;
            }

            // ReturnValue 可能为 null（部分系统/驱动不返回），此时以回读值为准。
            // WmiSetBrightness 生效与 WmiMonitorBrightness.CurrentBrightness 刷新之间存在短暂延迟：
            // 刚写完回读往往还是上一步旧值，因此在约 500ms 上限内轮询回读，直到匹配期望值
            // （容差内）或重试耗尽；中间值不算成功，避免把部分生效误当成写入完成。
            var maxAttempts = BrightnessChannelPolicy.WmiReadbackMaxAttempts;
            int? lastReadBack = null;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                if (attempt > 1)
                {
                    dependencies.Sleep(BrightnessChannelPolicy.WmiReadbackPollIntervalMilliseconds);
                }

                var readBack = dependencies.Hardware.ReadWmiBrightness(deviceId);
                if (readBack is not null)
                {
                    lastReadBack = readBack;
                }

                var decision = BrightnessChannelPolicy.EvaluateWmiWriteAttempt(
                    returnValue,
                    readBack,
                    nextLevel,
                    attempt,
                    maxAttempts);
                if (decision == ReadbackPollOutcome.Succeeded)
                {
                    readBackLevel = readBack.GetValueOrDefault();
                    return true;
                }

                if (decision == ReadbackPollOutcome.Failed)
                {
                    LogWmiWriteFailure(deviceId, returnValue, nextLevel, lastReadBack, attempt, eventName: "wmi-brightness-write-failed");
                    return false;
                }
            }

            LogWmiWriteFailure(deviceId, returnValue, nextLevel, lastReadBack, maxAttempts, eventName: "wmi-brightness-write-failed");
            return false;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                "BrightnessController",
                "wmi-brightness-adjust-failed",
                $"Failed to adjust brightness through WMI for {deviceId}: {exception.Message}");
        }

        return false;
    }

    private readonly record struct MonitorTarget(IntPtr Handle, string DeviceName, string DeviceId, string CacheKey);

    private readonly record struct DdcProbeResult(DdcProbeOutcome Outcome, int? Brightness);

    private readonly record struct WmiProbeResult(WmiProbeOutcome Outcome, int? Brightness);
}
