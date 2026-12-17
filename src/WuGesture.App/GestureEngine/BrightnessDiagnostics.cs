using System.Text;

namespace WuGesture.App.GestureEngine;

/// <summary>诊断时对 WMI 亮度通道的自检结论。</summary>
internal enum WmiProbeOutcome
{
    Unmatched = 0,
    Unreadable,
    WriteFailed,
    Writable
}

/// <summary>亮度诊断结果的线协议取值，与前端 <c>utils/brightnessDiagnostics.js</c> 约定一致。</summary>
internal static class BrightnessDiagnosticValues
{
    public const string ChannelWmi = "wmi";
    public const string ChannelDdc = "ddc";
    public const string ChannelUnsupported = "unsupported";

    public const string DdcWritable = "writable";
    public const string DdcReadOnly = "readonly";
    public const string DdcUnusable = "unusable";

    public const string WmiWritable = "writable";
    public const string WmiUnmatched = "unmatched";
    public const string WmiUnreadable = "unreadable";
    public const string WmiWriteFailed = "write-failed";
}

/// <summary>「亮度调节检测」中单块活动显示器的诊断结果。</summary>
internal sealed record BrightnessDiagnosticDisplay
{
    public string DeviceName { get; init; } = string.Empty;

    public string DeviceId { get; init; } = string.Empty;

    public string ModelId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public bool IsPrimary { get; init; }

    public bool IsWmiMatched { get; init; }

    public string WmiOutcome { get; init; } = BrightnessDiagnosticValues.WmiUnmatched;

    public string DdcOutcome { get; init; } = BrightnessDiagnosticValues.DdcUnusable;

    public string Channel { get; init; } = BrightnessDiagnosticValues.ChannelUnsupported;

    public int? CurrentBrightness { get; init; }

    public bool Supported { get; init; }

    public string Reason { get; init; } = string.Empty;
}

/// <summary>单块屏的三项探测原始结论，供纯逻辑归纳为展示结果。</summary>
internal readonly record struct BrightnessDiagnosticProbe(
    DdcProbeOutcome DdcOutcome,
    int? DdcBrightness,
    bool WmiMatched,
    WmiProbeOutcome WmiOutcome,
    int? WmiBrightness);

internal readonly record struct BrightnessDiagnosticDecision(
    string Channel,
    int? CurrentBrightness,
    bool Supported,
    string DdcOutcome,
    string WmiOutcome,
    string Reason);

/// <summary>
/// 亮度调节检测的纯逻辑：归纳 DDC/CI 与 WMI 自检结论、生成失败原因、解析设备型号/可读名称、
/// 解码 WMI 显示器名称以及按主屏优先稳定排序。系统调用留在 <see cref="BrightnessController"/>。
/// </summary>
internal static class BrightnessDiagnosticPolicy
{
    private const int MaxDisplayNameLength = 64;
    private const string DeviceInterfacePrefix = @"\\?\";

    public static BrightnessDiagnosticDecision Evaluate(BrightnessDiagnosticProbe probe)
    {
        var ddcOutcome = ToWireDdcOutcome(probe.DdcOutcome);
        var wmiOutcome = probe.WmiMatched ? ToWireWmiOutcome(probe.WmiOutcome) : BrightnessDiagnosticValues.WmiUnmatched;
        var wmiUsable = probe.WmiMatched && probe.WmiOutcome == WmiProbeOutcome.Writable;

        string channel;
        int? currentBrightness;
        if (probe.DdcOutcome == DdcProbeOutcome.Writable)
        {
            channel = BrightnessDiagnosticValues.ChannelDdc;
            currentBrightness = ClampLevel(probe.DdcBrightness);
        }
        else if (wmiUsable)
        {
            channel = BrightnessDiagnosticValues.ChannelWmi;
            currentBrightness = ClampLevel(probe.WmiBrightness);
        }
        else
        {
            channel = BrightnessDiagnosticValues.ChannelUnsupported;
            // 外接屏（WMI 实例不匹配）不展示 WMI 亮度，即使调用方误传了该值。
            currentBrightness = ClampLevel(probe.DdcBrightness ?? (probe.WmiMatched ? probe.WmiBrightness : null));
        }

        var supported = channel != BrightnessDiagnosticValues.ChannelUnsupported;
        var reason = BuildReason(channel, probe.DdcOutcome, probe.WmiMatched, wmiOutcome);
        return new BrightnessDiagnosticDecision(channel, currentBrightness, supported, ddcOutcome, wmiOutcome, reason);
    }

    public static string ToWireDdcOutcome(DdcProbeOutcome outcome)
    {
        return outcome switch
        {
            DdcProbeOutcome.Writable => BrightnessDiagnosticValues.DdcWritable,
            DdcProbeOutcome.ReadOnly => BrightnessDiagnosticValues.DdcReadOnly,
            _ => BrightnessDiagnosticValues.DdcUnusable
        };
    }

    public static string ToWireWmiOutcome(WmiProbeOutcome outcome)
    {
        return outcome switch
        {
            WmiProbeOutcome.Writable => BrightnessDiagnosticValues.WmiWritable,
            WmiProbeOutcome.Unreadable => BrightnessDiagnosticValues.WmiUnreadable,
            WmiProbeOutcome.WriteFailed => BrightnessDiagnosticValues.WmiWriteFailed,
            _ => BrightnessDiagnosticValues.WmiUnmatched
        };
    }

    /// <summary>
    /// 从设备接口路径（<c>\\?\DISPLAY#LEN9053#...#{GUID}</c>）或 WMI InstanceName
    /// （<c>DISPLAY\LEN9053\..._0</c>）中提取厂商标识/型号段作为展示名，如 <c>LEN9053</c>。
    /// </summary>
    public static string ExtractModelId(string? deviceIdentifier)
    {
        var normalized = (deviceIdentifier ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        if (normalized.StartsWith(DeviceInterfacePrefix, StringComparison.Ordinal))
        {
            normalized = normalized[DeviceInterfacePrefix.Length..];
        }

        var parts = normalized.Split(['#', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !string.Equals(parts[0], "DISPLAY", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var candidate = parts[1].Trim();
        if (candidate.Length == 0 ||
            candidate.Length > 32 ||
            candidate.Contains('&') ||
            candidate.Contains('{') ||
            candidate.Contains('}'))
        {
            return string.Empty;
        }

        return candidate.ToUpperInvariant();
    }

    /// <summary>
    /// 组合可读显示名：优先 WMI <c>WmiMonitorID</c> 的厂商 + 友好名称，其次型号段，再回退设备名/设备接口路径。
    /// </summary>
    public static string ResolveDisplayName(
        string? modelId,
        string? manufacturerName,
        string? friendlyName,
        string? deviceName,
        string? deviceId)
    {
        var model = FirstNonEmpty(modelId, ExtractModelId(deviceId));
        var manufacturer = (manufacturerName ?? string.Empty).Trim();
        var friendly = (friendlyName ?? string.Empty).Trim();

        if (friendly.Length > 0)
        {
            return Combine(manufacturer, friendly);
        }

        if (manufacturer.Length > 0 && model.Length > 0)
        {
            return Combine(manufacturer, model);
        }

        return FirstNonEmpty(model, manufacturer, deviceName, deviceId);
    }

    /// <summary>解码 WMI <c>WmiMonitorID</c> 的 uint16 字符串数组（0 结尾）。</summary>
    public static string DecodeWmiIdString(ushort[]? values)
    {
        if (values is null || values.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(values.Length, MaxDisplayNameLength));
        foreach (var value in values)
        {
            if (value == 0 || builder.Length >= MaxDisplayNameLength)
            {
                break;
            }

            if (value is >= 0xD800 and <= 0xDFFF)
            {
                continue;
            }

            builder.Append((char)value);
        }

        return builder.ToString().Trim();
    }

    /// <summary>主屏排在最前，其余保持系统枚举顺序（稳定排序）。</summary>
    public static IReadOnlyList<BrightnessDiagnosticDisplay> Sort(IEnumerable<BrightnessDiagnosticDisplay> displays)
    {
        return displays.OrderByDescending(display => display.IsPrimary).ToArray();
    }

    private static string BuildReason(string channel, DdcProbeOutcome ddcOutcome, bool wmiMatched, string wmiOutcome)
    {
        if (channel == BrightnessDiagnosticValues.ChannelDdc)
        {
            return "DDC/CI 读写自检通过，可直接调节亮度。";
        }

        if (channel == BrightnessDiagnosticValues.ChannelWmi)
        {
            return ddcOutcome == DdcProbeOutcome.Unusable
                ? "DDC/CI 不可用；WMI 实例匹配内置屏且读写自检通过，可调节亮度。"
                : "DDC/CI 只读或不支持写入；WMI 实例匹配内置屏且读写自检通过，可调节亮度。";
        }

        var ddcReason = ddcOutcome == DdcProbeOutcome.ReadOnly
            ? "DDC/CI 只读（能读到亮度但写入被拒绝，可能未开启 DDC/CI 或被显示器 OSD 锁定）"
            : "未检测到可用的 DDC/CI 亮度接口（可能未开启 DDC/CI、显示器不支持，或线材/扩展坞未透传 DDC/CI）";

        string wmiReason;
        if (!wmiMatched)
        {
            wmiReason = "WMI 实例不匹配内置屏（外接屏不会使用 WMI 亮度）";
        }
        else
        {
            wmiReason = wmiOutcome switch
            {
                BrightnessDiagnosticValues.WmiWriteFailed => "WMI 实例匹配内置屏，但写回当前值后回读校验失败",
                BrightnessDiagnosticValues.WmiUnreadable => "WMI 实例匹配内置屏，但无法读取当前亮度",
                _ => "WMI 实例匹配内置屏但写入不可用"
            };
        }

        return $"{ddcReason}；{wmiReason}。";
    }

    private static int? ClampLevel(int? level)
    {
        return level is { } value ? Math.Clamp(value, 0, 100) : null;
    }

    private static string Combine(params string[] parts)
    {
        return string.Join(" ", parts.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));
    }

    private static string FirstNonEmpty(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            var trimmed = (candidate ?? string.Empty).Trim();
            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return string.Empty;
    }
}
