using System.Runtime.InteropServices;

namespace WuGesture.App;

/// <summary>
/// 基于 Windows 自带 DirectShow（<c>quartz.dll</c> 的 FilterGraph COM 对象，零第三方依赖）的
/// 一次性彩蛋语音播放器：
/// 按需把嵌入的 mp3 释放到 <c>%LocalAppData%\WuGesture\sounds\</c>，通过 <c>RenderFile</c> 构建
/// 默认 MP3 解码 + 音频渲染管线，用 <c>IBasicAudio::put_Volume</c> 把本进程音频会话音量设为
/// 相对系统音量的 50%（-6.02 dB，即线性振幅 ×0.5，不修改系统总音量），再 <c>Run</c> 异步单次播放；
/// <see cref="Stop"/> 调用 <c>IMediaControl::Stop</c> 并释放 FilterGraph 立即停止。
/// 本机实测 <c>mciSendStringW</c> 的 <c>mpegvideo</c> 驱动不可用（<c>sysinfo mpegvideo quantity</c>
/// 返回 287、<c>open ... type mpegvideo</c> 返回 266），<c>waveaudio</c> 不支持 <c>setaudio</c> 音量（261），
/// 因此改用 DirectShow；播放需在 STA 线程（覆盖层 UI 线程）调用。
/// 任何解码器缺失、文件占用或 COM 失败只记录警告日志，不抛异常、不影响手势与提示弹窗。
/// </summary>
internal sealed class DirectShowUnmatchedHintAudioPlayer : IUnmatchedHintAudioPlayer
{
    public const int PlaybackVolumePercent = 50;
    internal const int PlaybackVolumeHundredthsDb = -602;
    private const int VolumeSilenceHundredthsDb = -10000;
    private const int VolumeFullHundredthsDb = 0;
    private const string LogSource = "UnmatchedHintAudio";
    private static readonly Guid FilterGraphClsid = new("e436ebb3-524f-11ce-9f53-0020af0ba770");

    private readonly object syncRoot = new();
    private object? activeGraphObject;
    private DirectShowMediaControl? activeControl;
    private bool disposed;

    public void Play(UnmatchedHintAudioClip clip)
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            StopLocked();
            if (!TryPrepareSoundFile(clip, out var soundPath))
            {
                return;
            }

            if (!TryStartPlayback(soundPath, out var graphObject, out var control))
            {
                return;
            }

            activeGraphObject = graphObject;
            activeControl = control;
        }
    }

    public void Stop()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            StopLocked();
        }
    }

    public void Dispose()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            StopLocked();
            disposed = true;
        }
    }

    /// <summary>
    /// 把相对音量百分比换算成 DirectShow <c>IBasicAudio</c> 的百分之一分贝值（0 = 满音量，-10000 = 静音）。
    /// 50% 线性振幅 = 20×log10(0.5) ≈ -6.02 dB → -602。
    /// </summary>
    internal static int ResolveVolumeHundredthsDb(int volumePercent)
    {
        var percent = Math.Clamp(volumePercent, 0, 100);
        if (percent == 0)
        {
            return VolumeSilenceHundredthsDb;
        }

        if (percent == 100)
        {
            return VolumeFullHundredthsDb;
        }

        var decibels = 20.0 * Math.Log10(percent / 100.0);
        return Math.Clamp(
            (int)Math.Round(decibels * 100.0, MidpointRounding.AwayFromZero),
            VolumeSilenceHundredthsDb,
            VolumeFullHundredthsDb);
    }

    /// <summary>
    /// 把嵌入的 mp3 释放到指定缓存目录（幂等：目标已存在且长度一致时不重写）。
    /// 独立成静态方法便于用临时目录测试，不依赖真实音频设备。
    /// </summary>
    internal static bool TryPrepareSoundFile(UnmatchedHintAudioClip clip, string soundsDirectory, out string soundPath)
    {
        soundPath = "";
        var resourceName = UnmatchedHintAudioMap.GetResourceName(clip);
        var fileName = UnmatchedHintAudioMap.GetCacheFileName(clip);
        try
        {
            using var resource = typeof(DirectShowUnmatchedHintAudioPlayer).Assembly.GetManifestResourceStream(resourceName);
            if (resource is null)
            {
                AppLogger.Warning(LogSource, "sound-resource-missing", $"Embedded sound resource was not found: {resourceName}.");
                return false;
            }

            Directory.CreateDirectory(soundsDirectory);
            var targetPath = Path.Combine(soundsDirectory, fileName);
            var expectedLength = resource.Length;
            if (IsUsableSoundFile(targetPath, expectedLength))
            {
                soundPath = targetPath;
                return true;
            }

            var tempPath = Path.Combine(soundsDirectory, $"{fileName}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");
            try
            {
                using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    resource.CopyTo(output);
                }

                File.Move(tempPath, targetPath, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TryDeleteFile(tempPath);
                if (IsUsableSoundFile(targetPath, expectedLength))
                {
                    soundPath = targetPath;
                    return true;
                }

                AppLogger.Warning(
                    LogSource,
                    "sound-extract-failed",
                    $"Unable to extract embedded sound '{fileName}' to '{soundsDirectory}'.",
                    exception);
                return false;
            }

            soundPath = targetPath;
            return true;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                LogSource,
                "sound-extract-failed",
                $"Unable to prepare embedded sound '{resourceName}'.",
                exception);
            return false;
        }
    }

    private static bool TryPrepareSoundFile(UnmatchedHintAudioClip clip, out string soundPath)
    {
        soundPath = "";
        string soundsDirectory;
        try
        {
            soundsDirectory = AppPaths.GetLocalAppDataDirectory(UnmatchedHintAudioMap.SoundsDirectoryName);
        }
        catch (Exception exception)
        {
            AppLogger.Warning(
                LogSource,
                "sound-directory-failed",
                "Unable to resolve the sound cache directory.",
                exception);
            return false;
        }

        return TryPrepareSoundFile(clip, soundsDirectory, out soundPath);
    }

    private static bool TryStartPlayback(
        string soundPath,
        out object? graphObject,
        out DirectShowMediaControl? control)
    {
        graphObject = null;
        control = null;
        try
        {
            var graphType = Type.GetTypeFromCLSID(FilterGraphClsid);
            if (graphType is null)
            {
                AppLogger.Warning(LogSource, "directshow-unavailable", "DirectShow FilterGraph COM class is not registered.");
                return false;
            }

            var instance = Activator.CreateInstance(graphType);
            if (instance is null)
            {
                AppLogger.Warning(LogSource, "directshow-unavailable", "Unable to create the DirectShow FilterGraph instance.");
                return false;
            }

            graphObject = instance;
            var graph = (DirectShowGraphBuilder)instance;
            var renderResult = graph.RenderFile(soundPath, null);
            if (renderResult < 0)
            {
                AppLogger.Warning(
                    LogSource,
                    "directshow-render-failed",
                    $"DirectShow RenderFile failed (0x{renderResult:X8}).");
                ReleaseGraph(ref graphObject);
                return false;
            }

            if (instance is DirectShowBasicAudio audio)
            {
                var volumeResult = audio.put_Volume(ResolveVolumeHundredthsDb(PlaybackVolumePercent));
                if (volumeResult < 0)
                {
                    // 音量设置失败仍继续播放，只记录警告。
                    AppLogger.Warning(
                        LogSource,
                        "directshow-volume-failed",
                        $"DirectShow IBasicAudio::put_Volume failed (0x{volumeResult:X8}); continuing at default volume.");
                }
            }
            else
            {
                AppLogger.Warning(
                    LogSource,
                    "directshow-volume-unsupported",
                    "DirectShow FilterGraph does not expose IBasicAudio; continuing at default volume.");
            }

            if (instance is not DirectShowMediaControl mediaControl)
            {
                AppLogger.Warning(LogSource, "directshow-control-missing", "DirectShow FilterGraph does not expose IMediaControl.");
                ReleaseGraph(ref graphObject);
                return false;
            }

            var runResult = mediaControl.Run();
            if (runResult < 0)
            {
                AppLogger.Warning(
                    LogSource,
                    "directshow-run-failed",
                    $"DirectShow IMediaControl::Run failed (0x{runResult:X8}).");
                TryStopControl(mediaControl);
                ReleaseGraph(ref graphObject);
                return false;
            }

            control = mediaControl;
            return true;
        }
        catch (Exception exception)
        {
            AppLogger.Warning(LogSource, "directshow-playback-failed", "Unable to start DirectShow playback.", exception);
            ReleaseGraph(ref graphObject);
            return false;
        }
    }

    private void StopLocked()
    {
        var control = activeControl;
        var graphObject = activeGraphObject;
        activeControl = null;
        activeGraphObject = null;
        if (control is not null)
        {
            TryStopControl(control);
        }

        ReleaseGraph(ref graphObject);
    }

    private static void TryStopControl(DirectShowMediaControl control)
    {
        try
        {
            var stopResult = control.Stop();
            if (stopResult < 0)
            {
                AppLogger.Warning(
                    LogSource,
                    "directshow-stop-failed",
                    $"DirectShow IMediaControl::Stop failed (0x{stopResult:X8}).");
            }
        }
        catch (Exception exception)
        {
            AppLogger.Warning(LogSource, "directshow-stop-failed", "DirectShow IMediaControl::Stop threw.", exception);
        }
    }

    private static void ReleaseGraph(ref object? graphObject)
    {
        var instance = graphObject;
        graphObject = null;
        if (instance is null)
        {
            return;
        }

        try
        {
            if (Marshal.IsComObject(instance))
            {
                _ = Marshal.FinalReleaseComObject(instance);
            }
        }
        catch (Exception exception)
        {
            AppLogger.Warning(LogSource, "directshow-release-failed", "Releasing the DirectShow FilterGraph failed.", exception);
        }
    }

    private static bool IsUsableSoundFile(string path, long expectedLength)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length == expectedLength && info.Length > 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 清理临时文件失败不影响后续流程，残留的 tmp 不会被当作缓存文件使用。
        }
    }
}

[ComImport]
[Guid("56a868a9-0ad4-11ce-b03a-0020af0ba770")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface DirectShowGraphBuilder
{
    // IFilterGraph
    [PreserveSig]
    int AddFilter([MarshalAs(UnmanagedType.IUnknown)] object filter);

    [PreserveSig]
    int RemoveFilter([MarshalAs(UnmanagedType.IUnknown)] object filter);

    [PreserveSig]
    int EnumFilters(out IntPtr enumerator);

    [PreserveSig]
    int FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string name, out IntPtr filter);

    [PreserveSig]
    int ConnectDirect(IntPtr pinOut, IntPtr pinIn, IntPtr mediaType);

    [PreserveSig]
    int Reconnect(IntPtr pin, IntPtr mediaType);

    [PreserveSig]
    int Disconnect(IntPtr pin);

    [PreserveSig]
    int SetDefaultSyncSource();

    // IGraphBuilder
    [PreserveSig]
    int Connect(IntPtr pinOut, IntPtr pinIn);

    [PreserveSig]
    int Render(IntPtr pinOut);

    [PreserveSig]
    int RenderFile([MarshalAs(UnmanagedType.LPWStr)] string fileName, [MarshalAs(UnmanagedType.LPWStr)] string? playlist);

    [PreserveSig]
    int AddSourceFilter(
        [MarshalAs(UnmanagedType.LPWStr)] string fileName,
        [MarshalAs(UnmanagedType.LPWStr)] string filterName,
        out IntPtr filter);

    [PreserveSig]
    int SetFiltergraph(IntPtr filterGraph);

    [PreserveSig]
    int GetFiltergraph(out IntPtr filterGraph);
}

[ComImport]
[Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface DirectShowMediaControl
{
    [PreserveSig]
    int Run();

    [PreserveSig]
    int Pause();

    [PreserveSig]
    int Stop();

    [PreserveSig]
    int GetState(int timeoutMilliseconds, out int state);

    [PreserveSig]
    int RenderFile([MarshalAs(UnmanagedType.BStr)] string fileName);

    [PreserveSig]
    int AddSourceFilter([MarshalAs(UnmanagedType.BStr)] string fileName, [MarshalAs(UnmanagedType.IDispatch)] out object? unknown);

    [PreserveSig]
    int get_FilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object? unknown);

    [PreserveSig]
    int get_RegFilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object? unknown);

    [PreserveSig]
    int StopWhenReady();
}

[ComImport]
[Guid("56a868b3-0ad4-11ce-b03a-0020af0ba770")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface DirectShowBasicAudio
{
    [PreserveSig]
    int put_Volume(int volumeHundredthsDb);

    [PreserveSig]
    int get_Volume(out int volumeHundredthsDb);

    [PreserveSig]
    int put_Balance(int balance);

    [PreserveSig]
    int get_Balance(out int balance);
}
