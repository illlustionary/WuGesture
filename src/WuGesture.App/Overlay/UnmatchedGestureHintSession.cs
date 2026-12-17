using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 单笔手势会话内的未匹配提示解析状态：方向数首次超过阈值时随机抽中一句彩蛋短语，
/// 本次手势后续方向变化固定复用该短语，不重复随机；会话切换或 <see cref="Reset"/> 后重新抽取。
/// 方向数只会增长，不需要处理回落到阈值以下的情况。
/// </summary>
internal sealed class UnmatchedGestureHintSession
{
    private readonly Func<int, int> nextPhraseIndex;
    private long currentSessionId;
    private int? selectedPhraseIndex;

    public UnmatchedGestureHintSession(Func<int, int>? nextPhraseIndex = null)
    {
        this.nextPhraseIndex = nextPhraseIndex ?? (count => Random.Shared.Next(count));
    }

    public long CurrentSessionId => currentSessionId;

    public bool HasSelectedPhrase => selectedPhraseIndex is not null;

    public UnmatchedGestureHintContent Resolve(
        long sessionId,
        IReadOnlyList<GestureDirection>? pattern,
        bool easterEggEnabled = true)
    {
        if (sessionId != currentSessionId)
        {
            currentSessionId = sessionId;
            selectedPhraseIndex = null;
        }

        if (pattern is null || pattern.Count == 0)
        {
            return UnmatchedGestureHintContent.Empty;
        }

        if (!easterEggEnabled)
        {
            // 关闭彩蛋时不保留固定短语状态，>20 仍按普通方向箭头显示。
            selectedPhraseIndex = null;
            return UnmatchedGestureHint.CreateDirectionSymbols(pattern);
        }

        if (!UnmatchedGestureHint.IsEasterEggPattern(pattern))
        {
            return UnmatchedGestureHint.CreateDirectionSymbols(pattern);
        }

        if (selectedPhraseIndex is null)
        {
            var index = nextPhraseIndex(UnmatchedGestureHint.EasterEggPhrases.Count);
            selectedPhraseIndex = Math.Clamp(index, 0, UnmatchedGestureHint.EasterEggPhrases.Count - 1);
            return UnmatchedGestureHint.CreateEasterEggPhrase(selectedPhraseIndex.Value, isNewEasterEggPhrase: true);
        }

        return UnmatchedGestureHint.CreateEasterEggPhrase(selectedPhraseIndex.Value, isNewEasterEggPhrase: false);
    }

    public void Reset()
    {
        currentSessionId = 0;
        selectedPhraseIndex = null;
    }
}
