namespace WuGesture.App;

/// <summary>未匹配彩蛋短语对应的内置语音片段。</summary>
internal enum UnmatchedHintAudioClip
{
    /// <summary>短语「你是故意找碴是不是？」。</summary>
    IntentionalTrouble,

    /// <summary>短语「你干嘛~哈哈~哎哟~」。</summary>
    WhatAreYouDoing
}

/// <summary>
/// 彩蛋短语与内置语音资源的映射：短语索引 → 语音片段 → 嵌入资源名 / 缓存文件名。
/// 两个 mp3 以 EmbeddedResource 编译进程序集，运行时释放到
/// <c>%LocalAppData%\WuGesture\sounds\</c> 后再交给 DirectShow 播放。
/// </summary>
internal static class UnmatchedHintAudioMap
{
    public const string ResourcePrefix = "WuGesture.App.Resources.Sounds.";
    public const string SoundsDirectoryName = "sounds";

    public static UnmatchedHintAudioClip? ResolveClip(int phraseIndex)
    {
        return phraseIndex switch
        {
            0 => UnmatchedHintAudioClip.IntentionalTrouble,
            1 => UnmatchedHintAudioClip.WhatAreYouDoing,
            _ => null
        };
    }

    public static string GetCacheFileName(UnmatchedHintAudioClip clip)
    {
        return clip switch
        {
            UnmatchedHintAudioClip.IntentionalTrouble => "nsgyzcsbs.mp3",
            UnmatchedHintAudioClip.WhatAreYouDoing => "ngmhhy.mp3",
            _ => throw new ArgumentOutOfRangeException(nameof(clip), clip, null)
        };
    }

    public static string GetResourceName(UnmatchedHintAudioClip clip)
    {
        return ResourcePrefix + GetCacheFileName(clip);
    }
}

/// <summary>未匹配彩蛋语音播放抽象：播放是异步一次性，<see cref="Stop"/> 立即停止并幂等。</summary>
internal interface IUnmatchedHintAudioPlayer : IDisposable
{
    void Play(UnmatchedHintAudioClip clip);

    void Stop();
}
