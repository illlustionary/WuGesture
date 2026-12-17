namespace WuGesture.App.GestureEngine;

/// <summary>目标显示器实际可用的系统亮度通道；不支持时绝不降级到软件调光。</summary>
internal enum BrightnessChannel
{
    Unsupported = 0,
    Ddc,
    Wmi
}

/// <summary>DDC/CI 读写自检结论。</summary>
internal enum DdcProbeOutcome
{
    Unusable = 0,
    ReadOnly,
    Writable
}

/// <summary>单次写入后回读校验的轮询结论。</summary>
internal enum ReadbackPollOutcome
{
    Retry = 0,
    Succeeded,
    Failed
}

/// <summary>
/// 亮度通道选择、DDC/WMI 读写校验和目标屏身份匹配的纯逻辑，便于单元测试覆盖各种显示器能力组合。
/// </summary>
internal static class BrightnessChannelPolicy
{
    public const int ReadbackTolerance = 1;
    public const string UnsupportedMessage = "当前显示器不支持系统亮度调节";

    /// <summary>
    /// WMI 写入后回读轮询：总时长上限约 500ms，每 35ms 读一次（最多 15 次，首末间隔 14×35=490ms）。
    /// 部分机器的 WmiSetBrightness 已生效但 WmiMonitorBrightness.CurrentBrightness 会短暂返回上一步旧值。
    /// </summary>
    public const int WmiReadbackTimeoutMilliseconds = 500;
    public const int WmiReadbackPollIntervalMilliseconds = 35;
    public const int WmiReadbackMaxAttempts = (WmiReadbackTimeoutMilliseconds / WmiReadbackPollIntervalMilliseconds) + 1;

    /// <summary>
    /// DDC/CI 写入后回读轮询：轻量重试，总时长上限约 200ms，每 30ms 读一次（最多 7 次，首末间隔 6×30=180ms），
    /// 避免显示器内部回读慢于写入时被误判为不可写。
    /// </summary>
    public const int DdcReadbackTimeoutMilliseconds = 200;
    public const int DdcReadbackPollIntervalMilliseconds = 30;
    public const int DdcReadbackMaxAttempts = (DdcReadbackTimeoutMilliseconds / DdcReadbackPollIntervalMilliseconds) + 1;

    /// <summary>
    /// 把一次 DDC/CI 自检（读当前值、写回当前值、再回读）归纳为可写 / 只读 / 不可用。
    /// 只有读成功、范围有效、写入成功且回读验证通过才算可写；只读显示器不能被选为 DDC 通道。
    /// </summary>
    public static DdcProbeOutcome EvaluateDdcProbe(
        bool readSucceeded,
        bool hasValidRange,
        bool setSucceeded,
        bool readBackVerified)
    {
        if (!readSucceeded || !hasValidRange)
        {
            return DdcProbeOutcome.Unusable;
        }

        if (!setSucceeded)
        {
            return DdcProbeOutcome.ReadOnly;
        }

        return readBackVerified ? DdcProbeOutcome.Writable : DdcProbeOutcome.Unusable;
    }

    /// <summary>
    /// DDC/CI 可写时优先走 DDC/CI；否则只有目标屏本身命中 WMI 亮度实例（通常即内置屏）才走 WMI，
    /// 外接屏不会因为系统存在 WMI 亮度实例而被误用 WMI。
    /// </summary>
    public static BrightnessChannel SelectChannel(DdcProbeOutcome ddcOutcome, bool wmiTargetMatched)
    {
        if (ddcOutcome == DdcProbeOutcome.Writable)
        {
            return BrightnessChannel.Ddc;
        }

        return wmiTargetMatched ? BrightnessChannel.Wmi : BrightnessChannel.Unsupported;
    }

    public static int ComputeNextLevel(int currentLevel, int delta)
    {
        return Math.Clamp(currentLevel + delta, 0, 100);
    }

    public static uint MapPercentToDdc(int level, uint min, uint max)
    {
        if (max <= min)
        {
            return min;
        }

        var clamped = Math.Clamp(level, 0, 100);
        return min + (uint)Math.Round((max - min) * (clamped / 100d), MidpointRounding.AwayFromZero);
    }

    public static int MapDdcToPercent(uint current, uint min, uint max)
    {
        if (max <= min)
        {
            return (int)Math.Clamp(current, 0u, 100u);
        }

        var clamped = Math.Clamp(current, min, max);
        return (int)Math.Round((clamped - min) * 100d / (max - min), MidpointRounding.AwayFromZero);
    }

    /// <summary>DDC 原始值的允许误差（范围的 10%，至少 1），兼容显示器内部亮度量化档位。</summary>
    public static uint GetDdcReadbackTolerance(uint min, uint max)
    {
        var span = max > min ? max - min : 0;
        return Math.Max(1u, span / 10u);
    }

    public static bool IsDdcReadbackAcceptable(uint expected, uint actual, uint min, uint max)
    {
        var tolerance = GetDdcReadbackTolerance(min, max);
        var difference = expected > actual ? expected - actual : actual - expected;
        return difference <= tolerance;
    }

    public static bool IsPercentReadbackAcceptable(int expected, int actual, int tolerance = ReadbackTolerance)
    {
        return Math.Abs(expected - actual) <= tolerance;
    }

    /// <summary>
    /// WMI 写入成功的判定：InvokeMethod 返回显式非 0 的 ReturnValue 视为失败；部分系统/驱动
    /// 不返回 ReturnValue（为 null），此时不视为失败，以回读 CurrentBrightness 是否匹配期望值为准。
    /// </summary>
    public static bool IsWmiWriteSuccessful(uint? returnValue, int readBack, int expected)
    {
        if (returnValue is { } status && status != 0)
        {
            return false;
        }

        return IsPercentReadbackAcceptable(expected, readBack);
    }

    /// <summary>
    /// WMI 写入后第 <paramref name="attempt"/> 次（从 1 开始）回读的轮询判定：
    /// 显式非 0 的 ReturnValue 立即判失败、不再重试；ReturnValue 为 0 或 null 时以回读值为准。
    /// 回读已匹配期望（在 <see cref="ReadbackTolerance"/> 内）判成功；回读尚未跟上（仍是旧值、
    /// 介于旧值与期望之间的中间值，或本次回读失败）且还有重试预算时返回 <see cref="ReadbackPollOutcome.Retry"/>，
    /// 达到 <paramref name="maxAttempts"/> 仍不匹配才判失败。中间值不算成功，避免把部分生效误当成写入完成。
    /// </summary>
    public static ReadbackPollOutcome EvaluateWmiWriteAttempt(
        uint? returnValue,
        int? readBack,
        int expected,
        int attempt,
        int maxAttempts)
    {
        if (returnValue is { } status && status != 0)
        {
            return ReadbackPollOutcome.Failed;
        }

        if (readBack is { } actual && IsPercentReadbackAcceptable(expected, actual))
        {
            return ReadbackPollOutcome.Succeeded;
        }

        return attempt >= maxAttempts ? ReadbackPollOutcome.Failed : ReadbackPollOutcome.Retry;
    }

    /// <summary>
    /// DDC/CI 写入后第 <paramref name="attempt"/> 次（从 1 开始）回读的轮询判定：读取成功、范围有效且
    /// 回读值在 <see cref="IsDdcReadbackAcceptable"/> 容差内判成功；否则还有重试预算时返回
    /// <see cref="ReadbackPollOutcome.Retry"/>，达到 <paramref name="maxAttempts"/> 才判失败。
    /// </summary>
    public static ReadbackPollOutcome EvaluateDdcWriteAttempt(
        bool readSucceeded,
        uint readBackRaw,
        uint min,
        uint max,
        uint expectedRaw,
        int attempt,
        int maxAttempts)
    {
        if (readSucceeded &&
            max > min &&
            IsDdcReadbackAcceptable(expectedRaw, readBackRaw, min, max))
        {
            return ReadbackPollOutcome.Succeeded;
        }

        return attempt >= maxAttempts ? ReadbackPollOutcome.Failed : ReadbackPollOutcome.Retry;
    }

    private const string DeviceInterfacePrefix = @"\\?\";

    /// <summary>
    /// 比较目标屏的 EnumDisplayDevices（EDD_GET_DEVICE_INTERFACE_NAME）设备接口路径与 WMI 的
    /// InstanceName（例如 DISPLAY\LEN9053\5&amp;13f44d0d&amp;1&amp;UID256_0），只有同一物理显示器实例
    /// 才允许使用 WMI 亮度。设备接口路径先规范化为 WMI 形式：去掉 \\?\ 前缀、# 换成 \、去掉末尾
    /// 接口类 {GUID} 段；两侧再去掉末尾的 _N 实例后缀，大小写不敏感。
    /// </summary>
    public static bool IsSameMonitorInstance(string? deviceId, string? instanceName)
    {
        var left = NormalizeInstance(deviceId);
        var right = NormalizeInstance(instanceName);
        return left.Length > 0 &&
            right.Length > 0 &&
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeInstance(string? value)
    {
        var normalized = (value ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        if (normalized.StartsWith(DeviceInterfacePrefix, StringComparison.Ordinal))
        {
            normalized = normalized[DeviceInterfacePrefix.Length..];
        }

        normalized = normalized.Replace('#', '\\').TrimEnd('\\');

        // 设备接口路径末尾带接口类 GUID（如 \{e6f07b5f-...}），WMI InstanceName 不带这一段。
        if (normalized.EndsWith('}'))
        {
            var guidStart = normalized.LastIndexOf('{');
            if (guidStart > 0 && normalized[guidStart - 1] == '\\')
            {
                normalized = normalized[..(guidStart - 1)];
            }
        }

        // WMI InstanceName 末尾带 _N 实例后缀（如 _0）；只去末尾的 _数字，保留 UID256 之类的设备段。
        var suffixStart = normalized.LastIndexOf('_');
        if (suffixStart > 0 && suffixStart < normalized.Length - 1 && AreAsciiDigits(normalized.AsSpan(suffixStart + 1)))
        {
            normalized = normalized[..suffixStart];
        }

        return normalized.TrimEnd('\\');
    }

    private static bool AreAsciiDigits(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}
