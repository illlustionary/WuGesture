using System.Runtime.InteropServices;

namespace WuGesture.App.GestureEngine;

/// <summary>
/// 系统主音量控制。默认构造使用 Core Audio COM；测试通过 <see cref="AudioControllerDependencies"/> 注入端点与时钟。
/// </summary>
internal sealed class AudioController
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private readonly AudioControllerDependencies dependencies;
    private IMMDeviceEnumerator? enumerator;
    private long retryAfterTick;

    private const int ERender = 0;
    private const int EMultimedia = 1;
    private const uint ClsctxAll = 0x17;

    public AudioController()
        : this(new AudioControllerDependencies())
    {
    }

    internal AudioController(AudioControllerDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        this.dependencies = dependencies;
    }

    public bool IsAvailable
    {
        get
        {
            using var endpoint = TryGetEndpoint();
            return endpoint is not null;
        }
    }

    public float GetMasterVolume()
    {
        using var endpoint = TryGetEndpoint();
        if (endpoint is null)
        {
            return 0.5f;
        }

        return Math.Max(0f, Math.Min(1f, endpoint.GetMasterVolumeLevelScalar()));
    }

    public void SetMasterVolume(float level)
    {
        using var endpoint = TryGetEndpoint();
        if (endpoint is null)
        {
            return;
        }

        endpoint.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, level)));
    }

    public bool IsMuted
    {
        get
        {
            using var endpoint = TryGetEndpoint();
            return endpoint is not null && endpoint.GetMute();
        }
    }

    public void SetMute(bool mute)
    {
        using var endpoint = TryGetEndpoint();
        endpoint?.SetMute(mute);
    }

    private IAudioEndpoint? TryGetEndpoint()
    {
        if (CurrentTickCount() < Volatile.Read(ref retryAfterTick))
        {
            return null;
        }

        try
        {
            var endpoint = dependencies.CreateEndpoint is { } createEndpoint
                ? createEndpoint()
                : CreateComEndpoint();
            if (endpoint is null)
            {
                MarkUnavailable();
                return null;
            }

            Volatile.Write(ref retryAfterTick, 0);
            return endpoint;
        }
        catch
        {
            // A missing default device (Bluetooth disconnect, audio service restart) is transient. Retry
            // later instead of disabling every volume action for the rest of the process lifetime.
            MarkUnavailable();
            return null;
        }
    }

    private long CurrentTickCount()
    {
        return dependencies.TickCount64 is { } tickCount64
            ? tickCount64()
            : Environment.TickCount64;
    }

    private void MarkUnavailable()
    {
        Volatile.Write(ref retryAfterTick, CurrentTickCount() + dependencies.RetryDelayMilliseconds);
    }

    private IAudioEndpoint? CreateComEndpoint()
    {
        if (enumerator is null)
        {
            var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
            if (type is null)
            {
                return null;
            }

            enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(type)!;
        }

        var hr = enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out var device);
        if (hr < 0 || device is null)
        {
            return null;
        }

        var iid = IidIAudioEndpointVolume;
        hr = device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var volume);
        Marshal.ReleaseComObject(device);
        if (hr < 0 || volume is null)
        {
            return null;
        }

        return new ComAudioEndpoint((IAudioEndpointVolume)volume);
    }

    private sealed class ComAudioEndpoint : IAudioEndpoint
    {
        private readonly IAudioEndpointVolume volume;
        private int disposed;

        public ComAudioEndpoint(IAudioEndpointVolume volume)
        {
            this.volume = volume;
        }

        public float GetMasterVolumeLevelScalar()
        {
            volume.GetMasterVolumeLevelScalar(out var value);
            return value;
        }

        public void SetMasterVolumeLevelScalar(float level)
        {
            volume.SetMasterVolumeLevelScalar(level, IntPtr.Zero);
        }

        public bool GetMute()
        {
            volume.GetMute(out var muted);
            return muted != 0;
        }

        public void SetMute(bool mute)
        {
            volume.SetMute(mute ? 1 : 0, IntPtr.Zero);
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
            {
                Marshal.ReleaseComObject(volume);
            }
        }
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr client);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);

        [PreserveSig]
        int OpenPropertyStore(uint access, out IntPtr properties);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

        [PreserveSig]
        int GetState(out uint state);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint channelCount);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, IntPtr context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, IntPtr context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute(int mute, IntPtr context);
        [PreserveSig] int GetMute(out int mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint count);
        [PreserveSig] int VolumeStepUp(IntPtr context);
        [PreserveSig] int VolumeStepDown(IntPtr context);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float increment);
        [PreserveSig] int GetVolumeRangeChannel(uint channel, out float min, out float max, out float increment);
    }
}

/// <summary>音频主音量端点的可替换实现；未通过依赖注入时使用 Core Audio COM 端点。</summary>
internal interface IAudioEndpoint : IDisposable
{
    float GetMasterVolumeLevelScalar();

    void SetMasterVolumeLevelScalar(float level);

    bool GetMute();

    void SetMute(bool mute);
}

/// <summary>AudioController 的可替换系统依赖；未设置时保持现有 Core Audio 行为。</summary>
internal sealed class AudioControllerDependencies
{
    /// <summary>端点不可用后的重试间隔，默认 2000ms。</summary>
    public int RetryDelayMilliseconds { get; init; } = 2000;

    /// <summary>替代 <see cref="Environment.TickCount64"/> 的单调毫秒时钟。</summary>
    public Func<long>? TickCount64 { get; init; }

    /// <summary>替代 Core Audio 端点创建；返回 null 或抛异常视为端点不可用。</summary>
    public Func<IAudioEndpoint?>? CreateEndpoint { get; init; }
}
