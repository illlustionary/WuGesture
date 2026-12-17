using System.Drawing;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

internal readonly record struct BrightnessAdjustmentResult(bool Applied, int Level, BrightnessChannel Channel);

/// <summary>
/// 按手势发生位置定位目标显示器并调节系统亮度：先对目标屏做 DDC/CI 读写自检，可写则走 DDC/CI；
/// 否则仅当目标屏本身命中 WMI 亮度实例（通常即内置屏）时走 WMI；两者都不可用或写入失败则判定为
/// 不支持，不再降级到 Gamma 等软件调光。
/// 能力缓存只在 <see cref="BrightnessAdjustmentQueue"/> 的串行工作循环中读写；
/// <see cref="InvalidateCache"/> 允许从显示设置变化等回调线程调用，但只递增缓存代数。
/// </summary>
internal static class BrightnessController
{
    private const uint MonitorDefaultToNearest = 2;
    private const uint MonitorInfoPrimary = 1;
    private const uint EddGetDeviceInterfaceName = 1;
    private const int MaxEnumeratedMonitors = 64;
    private const string WmiNamespace = "root\\WMI";
    private static readonly MonitorCapabilityCache CapabilityCache = new();

    /// <summary>
    /// 亮度调节（串行队列）与「亮度调节检测」（后台任务）共用同一把锁，避免两边同时读写 DDC/CI
    /// 或 WMI 亮度，也保证诊断不会与队列并发访问 <see cref="CapabilityCache"/>；诊断本身不读写缓存。
    /// </summary>
    private static readonly object HardwareSync = new();

    /// <summary>显示器拓扑变化时让所有按屏能力缓存失效；下一个亮度动作会重新探测。</summary>
    public static void InvalidateCache()
    {
        CapabilityCache.Invalidate();
    }

    /// <summary>
    /// 对 <paramref name="anchor"/> 所在显示器执行一次亮度增减：每次先读取目标屏真实当前值，
    /// 再按 delta 计算目标值并写入，返回回读到的真实亮度。
    /// </summary>
    public static BrightnessAdjustmentResult Adjust(Point anchor, int delta)
    {
        lock (HardwareSync)
        {
            return AdjustCore(anchor, delta);
        }
    }

    /// <summary>
    /// 枚举当前所有活动显示器并逐屏诊断亮度支持情况（主屏优先、其余保持枚举顺序）。
    /// 检测是无破坏性的：DDC/CI 与 WMI 都只读取当前值、写回当前值并回读校验，不改变亮度、不写配置；
    /// 也不会写入调节用的 <see cref="CapabilityCache"/>，与亮度队列互不影响。
    /// </summary>
    public static IReadOnlyList<BrightnessDiagnosticDisplay> DiagnoseAll()
    {
        lock (HardwareSync)
        {
            return DiagnoseAllCore();
        }
    }

    private static BrightnessAdjustmentResult AdjustCore(Point anchor, int delta)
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
            CapabilityCache.Remove(target.CacheKey);
            channel = GetChannel(target);
        }

        if (channel == BrightnessChannel.Wmi && TryAdjustWmi(target.DeviceId, delta, out var wmiReadBack))
        {
            return new BrightnessAdjustmentResult(true, wmiReadBack, BrightnessChannel.Wmi);
        }

        return new BrightnessAdjustmentResult(false, 0, BrightnessChannel.Unsupported);
    }

    private static BrightnessChannel GetChannel(MonitorTarget target)
    {
        if (CapabilityCache.TryGet(target.CacheKey, out var cached))
        {
            return cached;
        }

        var ddcOutcome = ProbeDdc(target.Handle).Outcome;
        var wmiMatched = ddcOutcome != DdcProbeOutcome.Writable && HasWmiBrightnessTarget(target.DeviceId);
        var channel = BrightnessChannelPolicy.SelectChannel(ddcOutcome, wmiMatched);
        CapabilityCache.Set(target.CacheKey, channel);
        AppLogger.Information(
            "BrightnessController",
            "brightness-channel-probed",
            $"Monitor {target.DeviceName} ({target.DeviceId}) channel: {channel}; DDC probe: {ddcOutcome}.");
        return channel;
    }

    private static MonitorTarget ResolveTarget(Point anchor)
    {
        var handle = MonitorFromPoint(new Point(anchor.X, anchor.Y), MonitorDefaultToNearest);
        if (handle == IntPtr.Zero)
        {
            return default;
        }

        var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
        var deviceName = GetMonitorInfo(handle, ref info) ? (info.DeviceName ?? string.Empty) : string.Empty;
        var deviceId = ResolveDeviceId(deviceName);
        var cacheKey = $"{handle.ToInt64():X}|{deviceName}|{deviceId}";
        return new MonitorTarget(handle, deviceName, deviceId, cacheKey);
    }

    private static string ResolveDeviceId(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return string.Empty;
        }

        // flags=EDD_GET_DEVICE_INTERFACE_NAME 返回设备接口路径（\\?\DISPLAY#...#{GUID}），
        // 规范化后才能与 WMI 的 InstanceName（DISPLAY\...\..._N）匹配；flags=0 返回的是 PnP 设备 ID，
        // 与 WMI InstanceName 永不相同。
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        if (!EnumDisplayDevices(deviceName, 0, ref device, EddGetDeviceInterfaceName))
        {
            return string.Empty;
        }

        return device.DeviceId ?? string.Empty;
    }

    private static DdcProbeResult ProbeDdc(IntPtr hmonitor)
    {
        if (!TryGetPhysicalMonitors(hmonitor, out var monitors, out var count))
        {
            return new DdcProbeResult(DdcProbeOutcome.Unusable, null);
        }

        try
        {
            var bestOutcome = DdcProbeOutcome.Unusable;
            int? bestBrightness = null;
            foreach (var monitor in monitors)
            {
                if (monitor.Handle == IntPtr.Zero)
                {
                    continue;
                }

                var readSucceeded = GetMonitorBrightness(monitor.Handle, out var min, out var current, out var max);
                var hasValidRange = readSucceeded && max > min;
                if (!hasValidRange)
                {
                    continue;
                }

                var currentPercent = BrightnessChannelPolicy.MapDdcToPercent(current, min, max);

                // 写回当前值即可验证写通道，不造成可见亮度跳变，再回读确认值没有被改坏。
                var setSucceeded = SetMonitorBrightness(monitor.Handle, current);
                var readBackVerified = false;
                if (setSucceeded &&
                    GetMonitorBrightness(monitor.Handle, out _, out var readBackCurrent, out _))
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
        finally
        {
            DestroyPhysicalMonitors(count, monitors);
        }
    }

    private static bool TryAdjustDdc(IntPtr hmonitor, int delta, out int readBackLevel)
    {
        readBackLevel = 0;
        if (!TryGetPhysicalMonitors(hmonitor, out var monitors, out var count))
        {
            return false;
        }

        try
        {
            foreach (var monitor in monitors)
            {
                if (monitor.Handle == IntPtr.Zero)
                {
                    continue;
                }

                if (!GetMonitorBrightness(monitor.Handle, out var min, out var current, out var max) || max <= min)
                {
                    continue;
                }

                var currentLevel = BrightnessChannelPolicy.MapDdcToPercent(current, min, max);
                var nextLevel = BrightnessChannelPolicy.ComputeNextLevel(currentLevel, delta);
                var targetRaw = BrightnessChannelPolicy.MapPercentToDdc(nextLevel, min, max);
                if (!SetMonitorBrightness(monitor.Handle, targetRaw))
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
                        Thread.Sleep(BrightnessChannelPolicy.DdcReadbackPollIntervalMilliseconds);
                    }

                    var readSucceeded = GetMonitorBrightness(monitor.Handle, out _, out var readBackRaw, out var readBackMax);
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
        finally
        {
            DestroyPhysicalMonitors(count, monitors);
        }
    }

    private static bool TryGetPhysicalMonitors(IntPtr hmonitor, out PhysicalMonitor[] monitors, out uint count)
    {
        monitors = [];
        count = 0;
        try
        {
            if (hmonitor == IntPtr.Zero ||
                !GetNumberOfPhysicalMonitorsFromHMONITOR(hmonitor, out count) ||
                count == 0)
            {
                return false;
            }

            monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hmonitor, count, monitors))
            {
                monitors = [];
                count = 0;
                return false;
            }

            return true;
        }
        catch
        {
            monitors = [];
            count = 0;
            return false;
        }
    }

    private static List<IntPtr> EnumerateActiveMonitors()
    {
        var handles = new List<IntPtr>();
        MonitorEnumProc callback = (hMonitor, hdc, lprcMonitor, data) =>
        {
            if (hMonitor != IntPtr.Zero && handles.Count < MaxEnumeratedMonitors && !handles.Contains(hMonitor))
            {
                handles.Add(hMonitor);
            }

            return true;
        };

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return handles;
    }

    private static IReadOnlyList<BrightnessDiagnosticDisplay> DiagnoseAllCore()
    {
        var handles = EnumerateActiveMonitors();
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

    private static BrightnessDiagnosticDisplay DiagnoseMonitor(
        IntPtr handle,
        IReadOnlyList<string> wmiBrightnessInstances,
        IReadOnlyList<string> wmiMethodInstances,
        IReadOnlyList<WmiMonitorIdentity> wmiIdentities)
    {
        var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
        var infoAvailable = GetMonitorInfo(handle, ref info);
        var deviceName = infoAvailable ? (info.DeviceName ?? string.Empty) : string.Empty;
        var isPrimary = infoAvailable && (info.Flags & MonitorInfoPrimary) != 0;
        var deviceId = ResolveDeviceId(deviceName);
        var modelId = BrightnessDiagnosticPolicy.ExtractModelId(deviceId);
        var identity = wmiIdentities.FirstOrDefault(item =>
            BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, item.InstanceName));
        var displayName = BrightnessDiagnosticPolicy.ResolveDisplayName(
            modelId,
            identity?.ManufacturerName,
            identity?.FriendlyName,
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

    private static WmiProbeResult ProbeWmi(string deviceId)
    {
        try
        {
            if (!TryReadWmiBrightness(deviceId, out var currentLevel))
            {
                return new WmiProbeResult(WmiProbeOutcome.Unreadable, null);
            }

            using var searcher = new ManagementObjectSearcher(
                WmiNamespace,
                "SELECT * FROM WmiMonitorBrightnessMethods");
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    if (!BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, item["InstanceName"] as string))
                    {
                        continue;
                    }

                    // 写回当前值验证写通道（不改变亮度），随后回读；ReturnValue 判定与调节一致。
                    using var invokeResult = item.InvokeMethod("WmiSetBrightness", [1, (byte)currentLevel]) as ManagementBaseObject;
                    var returnValue = invokeResult is null ? null : TryReadUInt(invokeResult, "ReturnValue");
                    if (!TryReadWmiBrightness(deviceId, out var readBack))
                    {
                        return new WmiProbeResult(WmiProbeOutcome.WriteFailed, currentLevel);
                    }

                    if (!BrightnessChannelPolicy.IsWmiWriteSuccessful(returnValue, readBack, currentLevel))
                    {
                        LogWmiWriteFailure(deviceId, returnValue, currentLevel, readBack, attempts: 1, eventName: "brightness-diagnostic-wmi-write-failed");
                        return new WmiProbeResult(WmiProbeOutcome.WriteFailed, readBack);
                    }

                    return new WmiProbeResult(WmiProbeOutcome.Writable, readBack);
                }
            }

            return new WmiProbeResult(WmiProbeOutcome.WriteFailed, currentLevel);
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

    private static List<WmiMonitorIdentity> ReadWmiMonitorIdentities()
    {
        var identities = new List<WmiMonitorIdentity>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                WmiNamespace,
                "SELECT InstanceName, UserFriendlyName, ManufacturerName FROM WmiMonitorID");
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    if (item["InstanceName"] is not string instanceName || string.IsNullOrWhiteSpace(instanceName))
                    {
                        continue;
                    }

                    var friendlyName = BrightnessDiagnosticPolicy.DecodeWmiIdString(ToWmiCodePoints(item["UserFriendlyName"]));
                    var manufacturerName = BrightnessDiagnosticPolicy.DecodeWmiIdString(ToWmiCodePoints(item["ManufacturerName"]));
                    identities.Add(new WmiMonitorIdentity(instanceName, manufacturerName, friendlyName));
                }
            }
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

    private static ushort[]? ToWmiCodePoints(object? value)
    {
        if (value is ushort[] codes)
        {
            return codes;
        }

        if (value is not Array array)
        {
            return null;
        }

        var result = new ushort[array.Length];
        for (var index = 0; index < array.Length; index++)
        {
            try
            {
                result[index] = Convert.ToUInt16(array.GetValue(index), CultureInfo.InvariantCulture);
            }
            catch
            {
                return null;
            }
        }

        return result;
    }

    private static bool HasWmiBrightnessTarget(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        try
        {
            var brightnessInstances = ReadWmiInstanceNames("WmiMonitorBrightness");
            if (!brightnessInstances.Any(name => BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, name)))
            {
                return false;
            }

            var methodInstances = ReadWmiInstanceNames("WmiMonitorBrightnessMethods");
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

    private static List<string> ReadWmiInstanceNames(string className)
    {
        var names = new List<string>();
        using var searcher = new ManagementObjectSearcher(WmiNamespace, $"SELECT * FROM {className}");
        using var results = searcher.Get();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                if (item["InstanceName"] is string instanceName && !string.IsNullOrWhiteSpace(instanceName))
                {
                    names.Add(instanceName);
                }
            }
        }

        return names;
    }

    private static List<string> ReadWmiInstanceNamesSafe(string className)
    {
        try
        {
            return ReadWmiInstanceNames(className);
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

    private static void LogWmiWriteFailure(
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

    private static bool TryAdjustWmi(string deviceId, int delta, out int readBackLevel)
    {
        readBackLevel = 0;
        try
        {
            if (!TryReadWmiBrightness(deviceId, out var currentLevel))
            {
                return false;
            }

            var nextLevel = BrightnessChannelPolicy.ComputeNextLevel(currentLevel, delta);
            using var searcher = new ManagementObjectSearcher(
                WmiNamespace,
                "SELECT * FROM WmiMonitorBrightnessMethods");
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    if (!BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, item["InstanceName"] as string))
                    {
                        continue;
                    }

                    using var invokeResult = item.InvokeMethod("WmiSetBrightness", [1, (byte)nextLevel]) as ManagementBaseObject;
                    var returnValue = invokeResult is null ? null : TryReadUInt(invokeResult, "ReturnValue");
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
                            Thread.Sleep(BrightnessChannelPolicy.WmiReadbackPollIntervalMilliseconds);
                        }

                        int? readBack = TryReadWmiBrightness(deviceId, out var readBackValue) ? readBackValue : null;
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
            }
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

    private static bool TryReadWmiBrightness(string deviceId, out int level)
    {
        level = -1;
        using var searcher = new ManagementObjectSearcher(WmiNamespace, "SELECT * FROM WmiMonitorBrightness");
        using var results = searcher.Get();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                if (!BrightnessChannelPolicy.IsSameMonitorInstance(deviceId, item["InstanceName"] as string))
                {
                    continue;
                }

                if (TryReadUInt(item, "CurrentBrightness") is not { } current)
                {
                    return false;
                }

                level = (int)Math.Min(current, 100u);
                return true;
            }
        }

        return false;
    }

    private static uint? TryReadUInt(ManagementBaseObject item, string propertyName)
    {
        try
        {
            var value = item[propertyName];
            return value is null ? null : Convert.ToUInt32(value, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private readonly record struct MonitorTarget(IntPtr Handle, string DeviceName, string DeviceId, string CacheKey);

    private readonly record struct DdcProbeResult(DdcProbeOutcome Outcome, int? Brightness);

    private readonly record struct WmiProbeResult(WmiProbeOutcome Outcome, int? Brightness);

    private sealed record WmiMonitorIdentity(string InstanceName, string ManufacturerName, string FriendlyName);

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;

        public uint StateFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc,
        IntPtr lprcClip,
        MonitorEnumProc callback,
        IntPtr data);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx monitorInfo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    private static extern bool EnumDisplayDevices(
        string? device,
        uint deviceNumber,
        ref DisplayDevice displayDevice,
        uint flags);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(
        IntPtr monitor,
        uint arraySize,
        [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetMonitorBrightness(
        IntPtr physicalMonitor,
        out uint min,
        out uint current,
        out uint max);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetMonitorBrightness(IntPtr physicalMonitor, uint brightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint arraySize, [In] PhysicalMonitor[] monitors);
}
