using WuGesture.App.GestureEngine;

namespace WuGesture.App;

/// <summary>
/// 未匹配规则时的提示内容：方向数不超过 <see cref="EasterEggDirectionThreshold"/> 时显示方向箭头，
/// 超过时用内部写死的随机短语替换（不暴露配置项与菜单）。
/// </summary>
internal static class UnmatchedGestureHint
{
    public const int EasterEggDirectionThreshold = 20;

    private static readonly string[] EasterEggPhrasePool =
    [
        "你干嘛~哈哈~哎哟~",
        "ciallo~(∠ ω< )⌒ ★"
    ];

    /// <summary>内部彩蛋短语池（只读，供测试与渲染层使用）。</summary>
    public static IReadOnlyList<string> EasterEggPhrases => EasterEggPhrasePool;

    public static bool IsEasterEggPattern(IReadOnlyList<GestureDirection>? pattern)
    {
        return pattern is not null && pattern.Count > EasterEggDirectionThreshold;
    }

    /// <summary>
    /// 解析未匹配预览提示内容。<paramref name="nextPhraseIndex"/> 可注入随机索引选择以便测试；
    /// 未注入时每次调用从 <see cref="Random.Shared"/> 随机取一项。
    /// 单笔手势内固定短语由 <see cref="UnmatchedGestureHintSession"/> 负责。
    /// </summary>
    public static UnmatchedGestureHintContent Resolve(
        IReadOnlyList<GestureDirection>? pattern,
        Func<int, int>? nextPhraseIndex = null)
    {
        if (pattern is null || pattern.Count == 0)
        {
            return UnmatchedGestureHintContent.Empty;
        }

        if (pattern.Count > EasterEggDirectionThreshold)
        {
            var index = nextPhraseIndex?.Invoke(EasterEggPhrasePool.Length)
                ?? Random.Shared.Next(EasterEggPhrasePool.Length);
            index = Math.Clamp(index, 0, EasterEggPhrasePool.Length - 1);
            return CreateEasterEggPhrase(index, isNewEasterEggPhrase: true);
        }

        return CreateDirectionSymbols(pattern);
    }

    public static UnmatchedGestureHintContent CreateDirectionSymbols(IReadOnlyList<GestureDirection> pattern)
    {
        return new UnmatchedGestureHintContent(OverlayMetrics.ToDirectionSymbols(pattern), IsEasterEggPhrase: false);
    }

    public static UnmatchedGestureHintContent CreateEasterEggPhrase(int phraseIndex, bool isNewEasterEggPhrase)
    {
        var index = Math.Clamp(phraseIndex, 0, EasterEggPhrasePool.Length - 1);
        return new UnmatchedGestureHintContent(
            EasterEggPhrasePool[index],
            IsEasterEggPhrase: true,
            EasterEggPhraseIndex: index,
            IsNewEasterEggPhrase: isNewEasterEggPhrase);
    }
}

internal readonly record struct UnmatchedGestureHintContent(
    string Text,
    bool IsEasterEggPhrase,
    int EasterEggPhraseIndex = -1,
    bool IsNewEasterEggPhrase = false)
{
    public static UnmatchedGestureHintContent Empty { get; } = new("", false);
}
