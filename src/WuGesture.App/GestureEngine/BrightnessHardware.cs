using System.Drawing;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

/// <summary>单块显示器的设备名、主屏标志与解析后的设备接口路径。</summary>
internal readonly record struct BrightnessMonitorInfo(string DeviceName, bool IsPrimary, string DeviceId);

/// <summary>WMI <c>WmiMonitorID</c> 提供的显示器身份信息（已解码）。</summary>
internal readonly record struct BrightnessWmiMonitorIdentity(
    string InstanceName,
    string ManufacturerName,
    string FriendlyName);

/// <summary>WMI <c>WmiSetBrightness</c> 调用结果；<see cref="ReturnValue"/> 可能为 null（部分驱动不返回）。</summary>
internal readonly record struct BrightnessWmiWriteResult(uint? ReturnValue);

/// <summary>一次 <c>GetPhysicalMonitorsFromHMONITOR</c> 打开的物理显示器句柄集合。</summary>
internal interface IBrightnessPhysicalMonitorSession : IDisposable
{
    IReadOnlyList<IntPtr> Handles { get; }
}

/// <summary>亮度控制依赖的系统硬件访问；测试通过替换实现覆盖显示器、DDC 与 WMI 逻辑。</summary>
internal interface IBrightnessHardware
{
    IntPtr MonitorFromPoint(Point anchor);

    BrightnessMonitorInfo GetMonitorInfo(IntPtr handle);

    IReadOnlyList<IntPtr> EnumerateActiveMonitors();

    IBrightnessPhysicalMonitorSession? TryOpenPhysicalMonitors(IntPtr hmonitor);

    bool TryGetMonitorBrightness(IntPtr physicalMonitor, out uint min, out uint current, out uint max);

    bool SetMonitorBrightness(IntPtr physicalMonitor, uint brightness);

    IReadOnlyList<string> ReadWmiInstanceNames(string className);

    IReadOnlyList<BrightnessWmiMonitorIdentity> ReadWmiMonitorIdentities();

    int? ReadWmiBrightness(string deviceId);

    BrightnessWmiWriteResult? TrySetWmiBrightness(string deviceId, int level);
}

/// <summary><see cref="BrightnessController"/> 的可替换系统依赖；未设置时保持现有系统调用行为。</summary>
internal sealed class BrightnessControllerDependencies
{
    public IBrightnessHardware Hardware { get; init; } = new NativeBrightnessHardware();

    /// <summary>回读轮询等待；测试可替换为避免真实等待。</summary>
    public Action<int> Sleep { get; init; } = Thread.Sleep;
}

/// <summary>基于 Win32 显示器/DDC 接口与 WMI 的原生亮度硬件访问实现。</summary>
internal sealed class NativeBrightnessHardware : IBrightnessHardware
{
    private const uint MonitorInfoPrimary = 1;
    private const uint EddGetDeviceInterfaceName = 1;
    private const int MaxEnumeratedMonitors = 64;
    private const string WmiNamespace = "root\\WMI";

    public IntPtr MonitorFromPoint(Point anchor)
    {
        return NativeMethods.MonitorFromPoint(
            new NativeMethods.Point { X = anchor.X, Y = anchor.Y },
            NativeMethods.MonitorDefaultToNearest);
    }

    public BrightnessMonitorInfo GetMonitorInfo(IntPtr handle)
    {
        var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>() };
        var available = NativeMethods.GetMonitorInfo(handle, ref info);
        var deviceName = available ? info.DeviceName ?? string.Empty : string.Empty;
        var isPrimary = available && (info.Flags & MonitorInfoPrimary) != 0;
        return new BrightnessMonitorInfo(deviceName, isPrimary, ResolveDeviceId(deviceName));
    }

    public IReadOnlyList<IntPtr> EnumerateActiveMonitors()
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

    public IBrightnessPhysicalMonitorSession? TryOpenPhysicalMonitors(IntPtr hmonitor)
    {
        try
        {
            if (hmonitor == IntPtr.Zero ||
                !GetNumberOfPhysicalMonitorsFromHMONITOR(hmonitor, out var count) ||
                count == 0)
            {
                return null;
            }

            var monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hmonitor, count, monitors))
            {
                return null;
            }

            return new NativePhysicalMonitorSession(monitors, count);
        }
        catch
        {
            return null;
        }
    }

    public bool TryGetMonitorBrightness(IntPtr physicalMonitor, out uint min, out uint current, out uint max)
    {
        return GetMonitorBrightness(physicalMonitor, out min, out current, out max);
    }

    public bool SetMonitorBrightness(IntPtr physicalMonitor, uint brightness)
    {
        return SetMonitorBrightnessNative(physicalMonitor, brightness);
    }

    public IReadOnlyList<string> ReadWmiInstanceNames(string className)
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

    public IReadOnlyList<BrightnessWmiMonitorIdentity> ReadWmiMonitorIdentities()
    {
        var identities = new List<BrightnessWmiMonitorIdentity>();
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
                    identities.Add(new BrightnessWmiMonitorIdentity(instanceName, manufacturerName, friendlyName));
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

    public int? ReadWmiBrightness(string deviceId)
    {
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
                    return null;
                }

                return (int)Math.Min(current, 100u);
            }
        }

        return null;
    }

    public BrightnessWmiWriteResult? TrySetWmiBrightness(string deviceId, int level)
    {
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

                using var invokeResult = item.InvokeMethod("WmiSetBrightness", [1, (byte)level]) as ManagementBaseObject;
                var returnValue = invokeResult is null ? null : TryReadUInt(invokeResult, "ReturnValue");
                return new BrightnessWmiWriteResult(returnValue);
            }
        }

        return null;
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

    private sealed class NativePhysicalMonitorSession : IBrightnessPhysicalMonitorSession
    {
        private readonly PhysicalMonitor[] monitors;
        private readonly uint count;
        private int disposed;

        public NativePhysicalMonitorSession(PhysicalMonitor[] monitors, uint count)
        {
            this.monitors = monitors;
            this.count = count;
            Handles = Array.ConvertAll(monitors, monitor => monitor.Handle);
        }

        public IReadOnlyList<IntPtr> Handles { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr data);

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

    [DllImport("dxva2.dll", SetLastError = true, EntryPoint = "GetMonitorBrightness")]
    private static extern bool GetMonitorBrightness(IntPtr physicalMonitor, out uint min, out uint current, out uint max);

    [DllImport("dxva2.dll", SetLastError = true, EntryPoint = "SetMonitorBrightness")]
    private static extern bool SetMonitorBrightnessNative(IntPtr physicalMonitor, uint brightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint arraySize, [In] PhysicalMonitor[] monitors);
}
