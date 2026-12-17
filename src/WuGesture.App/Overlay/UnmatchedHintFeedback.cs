using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 未匹配提示的会话编排：把单会话固定短语（<see cref="UnmatchedGestureHintSession"/>）与
/// 彩蛋语音播停规则组合成可测试的纯状态机。
/// 规则：同一笔手势首次抽中彩蛋短语时播放一次，后续方向变化复用同一句不重播；
/// 新会话、命中规则、提示清除/结束（松手、取消、其它提示覆盖）时停止播放并重置短语。
/// 彩蛋总开关关闭时不显示短语也不播放；音效开关关闭时仍按单会话固定逻辑显示彩蛋短语，
/// 但停止当前活动音频、不播放，也不改变短语选择。
/// </summary>
internal sealed class UnmatchedHintFeedback : IDisposable
{
    private readonly UnmatchedGestureHintSession hintSession;
    private readonly IUnmatchedHintAudioPlayer audioPlayer;
    private long lastSessionId;
    private bool audioActive;
    private bool disposed;

    public UnmatchedHintFeedback(
        IUnmatchedHintAudioPlayer audioPlayer,
        Func<int, int>? nextPhraseIndex = null)
    {
        this.audioPlayer = audioPlayer;
        hintSession = new UnmatchedGestureHintSession(nextPhraseIndex);
    }

    public bool IsAudioActive => audioActive;

    /// <param name="easterEggEnabled">彩蛋总开关；关闭时返回方向箭头且不播放。</param>
    /// <param name="soundEnabled">
    /// 彩蛋音效开关；默认 <c>true</c> 仅供无配置上下文的直接调用保持旧语义，
    /// 协调器必须传入 <c>uiSettings.gestureHint.easterEggSoundEnabled</c>（默认 <c>false</c>）。
    /// 关闭时彩蛋短语照常按单会话固定逻辑显示，但停止活动音频且不播放。
    /// </param>
    public UnmatchedGestureHintContent ResolveUnmatched(
        long sessionId,
        IReadOnlyList<GestureDirection>? pattern,
        bool easterEggEnabled = true,
        bool soundEnabled = true)
    {
        if (disposed)
        {
            return UnmatchedGestureHintContent.Empty;
        }

        if (sessionId != lastSessionId)
        {
            lastSessionId = sessionId;
            StopAudio();
        }

        var content = hintSession.Resolve(sessionId, pattern, easterEggEnabled);
        if (!easterEggEnabled)
        {
            // 关闭彩蛋：不保留固定短语、不播放语音，>20 也按普通方向箭头显示。
            StopAudio();
            return content;
        }

        if (!content.IsEasterEggPhrase)
        {
            StopAudio();
            return content;
        }

        if (!soundEnabled)
        {
            // 关闭音效：短语照常显示、短语选择保持不变，只停止当前活动音频并且不播放。
            StopAudio();
            return content;
        }

        if (content.IsNewEasterEggPhrase)
        {
            var clip = UnmatchedHintAudioMap.ResolveClip(content.EasterEggPhraseIndex);
            if (clip is null)
            {
                StopAudio();
                return content;
            }

            // Play 内部会先停掉上一次播放，同一笔手势的后续方向变化不会走到这里。
            audioActive = true;
            audioPlayer.Play(clip.Value);
        }

        return content;
    }

    /// <summary>停止当前语音（若正在播放）。</summary>
    public void StopAudio()
    {
        if (!audioActive)
        {
            return;
        }

        audioActive = false;
        audioPlayer.Stop();
    }

    /// <summary>提示结束/切换或会话清理：立即停止语音并丢弃已选短语，下次彩蛋重新抽取并可再次播放。</summary>
    public void Reset()
    {
        hintSession.Reset();
        lastSessionId = 0;
        StopAudio();
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        Reset();
        audioPlayer.Dispose();
    }
}
