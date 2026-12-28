using System.Drawing;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed partial class BrightnessControllerTests
{
    private static (BrightnessController Controller, List<int> Sleeps) CreateController(
        FakeBrightnessHardware hardware)
    {
        var sleeps = new List<int>();
        var controller = new BrightnessController(new BrightnessControllerDependencies
        {
            Hardware = hardware,
            Sleep = sleeps.Add
        });
        return (controller, sleeps);
    }

    private static FakeBrightnessHardware CreateDefaultTargetHardware()
    {
        var targetHandle = new IntPtr(0x100);
        var hardware = new FakeBrightnessHardware
        {
            MonitorFromPointResult = targetHandle
        };
        hardware.MonitorInfos[targetHandle] = new BrightnessMonitorInfo(
            @"\\.\DISPLAY1",
            true,
            BuiltInDeviceId);
        return hardware;
    }

    private static void ConfigureWmiMatch(FakeBrightnessHardware hardware, string instanceName)
    {
        hardware.ReadWmiInstanceNamesHandler = className => className switch
        {
            "WmiMonitorBrightness" => [instanceName],
            "WmiMonitorBrightnessMethods" => [instanceName],
            _ => []
        };
    }

    private readonly record struct DdcReadResult(bool Success, uint Min, uint Current, uint Max);

    private sealed class FakeBrightnessHardware : IBrightnessHardware
    {
        public IntPtr MonitorFromPointResult { get; set; }

        public Dictionary<IntPtr, BrightnessMonitorInfo> MonitorInfos { get; } = [];

        public List<IntPtr> ActiveMonitors { get; } = [];

        public Func<IntPtr, IBrightnessPhysicalMonitorSession?>? OpenPhysicalMonitorsHandler { get; set; }

        public Func<IntPtr, DdcReadResult>? ReadDdcHandler { get; set; }

        public Func<IntPtr, uint, bool>? SetDdcHandler { get; set; }

        public Func<string, IReadOnlyList<string>>? ReadWmiInstanceNamesHandler { get; set; }

        public Func<IReadOnlyList<BrightnessWmiMonitorIdentity>>? ReadWmiIdentitiesHandler { get; set; }

        public Func<string, int?>? ReadWmiBrightnessHandler { get; set; }

        public Func<string, int, BrightnessWmiWriteResult?>? SetWmiBrightnessHandler { get; set; }

        public List<Point> Anchors { get; } = [];

        public List<IntPtr> DdcReadHandles { get; } = [];

        public List<(IntPtr Handle, uint Brightness)> DdcWrites { get; } = [];

        public List<string> WmiInstanceNameQueries { get; } = [];

        public int WmiIdentityQueryCount { get; private set; }

        public List<string> WmiBrightnessReads { get; } = [];

        public List<(string DeviceId, int Level)> WmiWrites { get; } = [];

        public List<FakePhysicalMonitorSession> OpenedSessions { get; } = [];

        public IntPtr MonitorFromPoint(Point anchor)
        {
            Anchors.Add(anchor);
            return MonitorFromPointResult;
        }

        public BrightnessMonitorInfo GetMonitorInfo(IntPtr handle)
        {
            return MonitorInfos.TryGetValue(handle, out var info)
                ? info
                : new BrightnessMonitorInfo(string.Empty, false, string.Empty);
        }

        public IReadOnlyList<IntPtr> EnumerateActiveMonitors()
        {
            return ActiveMonitors;
        }

        public IBrightnessPhysicalMonitorSession? TryOpenPhysicalMonitors(IntPtr hmonitor)
        {
            var session = OpenPhysicalMonitorsHandler?.Invoke(hmonitor);
            if (session is FakePhysicalMonitorSession fakeSession)
            {
                OpenedSessions.Add(fakeSession);
            }

            return session;
        }

        public bool TryGetMonitorBrightness(IntPtr physicalMonitor, out uint min, out uint current, out uint max)
        {
            DdcReadHandles.Add(physicalMonitor);
            var result = ReadDdcHandler?.Invoke(physicalMonitor) ?? new DdcReadResult(false, 0, 0, 0);
            min = result.Min;
            current = result.Current;
            max = result.Max;
            return result.Success;
        }

        public bool SetMonitorBrightness(IntPtr physicalMonitor, uint brightness)
        {
            DdcWrites.Add((physicalMonitor, brightness));
            return SetDdcHandler?.Invoke(physicalMonitor, brightness) ?? false;
        }

        public IReadOnlyList<string> ReadWmiInstanceNames(string className)
        {
            WmiInstanceNameQueries.Add(className);
            return ReadWmiInstanceNamesHandler?.Invoke(className) ?? [];
        }

        public IReadOnlyList<BrightnessWmiMonitorIdentity> ReadWmiMonitorIdentities()
        {
            WmiIdentityQueryCount++;
            return ReadWmiIdentitiesHandler?.Invoke() ?? [];
        }

        public int? ReadWmiBrightness(string deviceId)
        {
            WmiBrightnessReads.Add(deviceId);
            return ReadWmiBrightnessHandler?.Invoke(deviceId);
        }

        public BrightnessWmiWriteResult? TrySetWmiBrightness(string deviceId, int level)
        {
            WmiWrites.Add((deviceId, level));
            return SetWmiBrightnessHandler?.Invoke(deviceId, level);
        }
    }

    private sealed class FakePhysicalMonitorSession : IBrightnessPhysicalMonitorSession
    {
        public FakePhysicalMonitorSession(params IntPtr[] handles)
        {
            Handles = handles;
        }

        public IReadOnlyList<IntPtr> Handles { get; }

        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
        }
    }
}
