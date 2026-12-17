namespace WuGesture.App.Tests;

public sealed class DirectShowUnmatchedHintAudioPlayerTests
{
    [Fact]
    public void AudioMap_MapsConfirmedPhrasesToExpectedClipsResourcesAndCacheFiles()
    {
        Assert.Equal(
            "你是故意找碴是不是？",
            UnmatchedGestureHint.EasterEggPhrases[0]);
        Assert.Equal(
            "你干嘛~哈哈~哎哟~",
            UnmatchedGestureHint.EasterEggPhrases[1]);

        Assert.Equal(UnmatchedHintAudioClip.IntentionalTrouble, UnmatchedHintAudioMap.ResolveClip(0));
        Assert.Equal(UnmatchedHintAudioClip.WhatAreYouDoing, UnmatchedHintAudioMap.ResolveClip(1));
        Assert.Null(UnmatchedHintAudioMap.ResolveClip(2));
        Assert.Null(UnmatchedHintAudioMap.ResolveClip(-1));

        Assert.Equal("nsgyzcsbs.mp3", UnmatchedHintAudioMap.GetCacheFileName(UnmatchedHintAudioClip.IntentionalTrouble));
        Assert.Equal("ngmhhy.mp3", UnmatchedHintAudioMap.GetCacheFileName(UnmatchedHintAudioClip.WhatAreYouDoing));
        Assert.Equal(
            "WuGesture.App.Resources.Sounds.nsgyzcsbs.mp3",
            UnmatchedHintAudioMap.GetResourceName(UnmatchedHintAudioClip.IntentionalTrouble));
        Assert.Equal(
            "WuGesture.App.Resources.Sounds.ngmhhy.mp3",
            UnmatchedHintAudioMap.GetResourceName(UnmatchedHintAudioClip.WhatAreYouDoing));
    }

    [Fact]
    public void EmbeddedSoundResources_ArePresentAndNonEmpty()
    {
        var assembly = typeof(DirectShowUnmatchedHintAudioPlayer).Assembly;
        var resourceNames = assembly.GetManifestResourceNames();

        foreach (var clip in new[]
                 {
                     UnmatchedHintAudioClip.IntentionalTrouble,
                     UnmatchedHintAudioClip.WhatAreYouDoing
                 })
        {
            var resourceName = UnmatchedHintAudioMap.GetResourceName(clip);
            Assert.Contains(resourceName, resourceNames);
            using var stream = assembly.GetManifestResourceStream(resourceName);
            Assert.NotNull(stream);
            Assert.True(stream.Length > 10_000, $"resource={resourceName} length={stream.Length}");
        }
    }

    [Fact]
    public void PlaybackVolume_IsFiftyPercentRelativeAsHundredthsOfDecibel()
    {
        Assert.Equal(50, DirectShowUnmatchedHintAudioPlayer.PlaybackVolumePercent);
        Assert.Equal(-602, DirectShowUnmatchedHintAudioPlayer.PlaybackVolumeHundredthsDb);
        Assert.Equal(-602, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(50));
        Assert.Equal(0, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(100));
        Assert.Equal(-10000, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(0));
        Assert.Equal(-1204, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(25));
        Assert.Equal(-10000, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(-10));
        Assert.Equal(0, DirectShowUnmatchedHintAudioPlayer.ResolveVolumeHundredthsDb(150));
    }

    [Fact]
    public void TryPrepareSoundFile_ExtractsToCacheDirectory_AndIsIdempotent()
    {
        using var directory = new TemporaryDirectory("WuGestureSounds");
        var soundsDirectory = Path.Combine(directory.Path, "含 空格 的 目录", "sounds");

        Assert.True(DirectShowUnmatchedHintAudioPlayer.TryPrepareSoundFile(
            UnmatchedHintAudioClip.IntentionalTrouble,
            soundsDirectory,
            out var firstPath));
        Assert.True(DirectShowUnmatchedHintAudioPlayer.TryPrepareSoundFile(
            UnmatchedHintAudioClip.WhatAreYouDoing,
            soundsDirectory,
            out var secondPath));

        Assert.Equal(Path.Combine(soundsDirectory, "nsgyzcsbs.mp3"), firstPath);
        Assert.Equal(Path.Combine(soundsDirectory, "ngmhhy.mp3"), secondPath);
        Assert.True(File.Exists(firstPath));
        Assert.True(File.Exists(secondPath));

        var firstWriteTime = File.GetLastWriteTimeUtc(firstPath);
        var firstLength = new FileInfo(firstPath).Length;
        Assert.True(DirectShowUnmatchedHintAudioPlayer.TryPrepareSoundFile(
            UnmatchedHintAudioClip.IntentionalTrouble,
            soundsDirectory,
            out var repeatedPath));
        Assert.Equal(firstPath, repeatedPath);
        Assert.Equal(firstLength, new FileInfo(repeatedPath).Length);
        Assert.Equal(firstWriteTime, File.GetLastWriteTimeUtc(repeatedPath));

        var assembly = typeof(DirectShowUnmatchedHintAudioPlayer).Assembly;
        using var resource = assembly.GetManifestResourceStream(
            UnmatchedHintAudioMap.GetResourceName(UnmatchedHintAudioClip.IntentionalTrouble));
        Assert.NotNull(resource);
        Assert.Equal(resource.Length, firstLength);
        Assert.Empty(Directory.GetFiles(soundsDirectory, "*.tmp"));
    }

    [Fact]
    public void TryPrepareSoundFile_WhenTargetIsLockedByReader_StillReusesExistingFile()
    {
        using var directory = new TemporaryDirectory("WuGestureSounds");
        Assert.True(DirectShowUnmatchedHintAudioPlayer.TryPrepareSoundFile(
            UnmatchedHintAudioClip.IntentionalTrouble,
            directory.Path,
            out var path));

        using (var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.True(DirectShowUnmatchedHintAudioPlayer.TryPrepareSoundFile(
                UnmatchedHintAudioClip.IntentionalTrouble,
                directory.Path,
                out var reusedPath));
            Assert.Equal(path, reusedPath);
        }
    }
}
