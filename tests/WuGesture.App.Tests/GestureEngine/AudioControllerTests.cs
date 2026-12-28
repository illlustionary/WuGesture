using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class AudioControllerTests
{
    [Fact]
    public void IsAvailable_WithEndpoint_ReturnsTrueAndReleasesEndpoint()
    {
        var endpoint = new FakeAudioEndpoint();
        var controller = CreateController(
            createEndpoint: () => endpoint,
            tickCount64: () => 0);

        Assert.True(controller.IsAvailable);
        Assert.Equal(1, endpoint.DisposeCount);
    }

    [Fact]
    public void IsAvailable_WithoutEndpoint_ReturnsFalse()
    {
        var controller = CreateController(
            createEndpoint: () => null,
            tickCount64: () => 0);

        Assert.False(controller.IsAvailable);
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.42f, 0.42f)]
    [InlineData(1f, 1f)]
    [InlineData(1.5f, 1f)]
    public void GetMasterVolume_ClampsEndpointValueAndReleasesEndpoint(float endpointVolume, float expected)
    {
        var endpoint = new FakeAudioEndpoint { MasterVolume = endpointVolume };
        var controller = CreateController(
            createEndpoint: () => endpoint,
            tickCount64: () => 0);

        Assert.Equal(expected, controller.GetMasterVolume());
        Assert.Equal(1, endpoint.DisposeCount);
    }

    [Fact]
    public void GetMasterVolume_WithoutEndpoint_ReturnsDefaultHalf()
    {
        var controller = CreateController(
            createEndpoint: () => null,
            tickCount64: () => 0);

        Assert.Equal(0.5f, controller.GetMasterVolume());
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.42f, 0.42f)]
    [InlineData(1f, 1f)]
    [InlineData(1.5f, 1f)]
    public void SetMasterVolume_ClampsValueAndReleasesEndpoint(float requested, float expected)
    {
        var endpoint = new FakeAudioEndpoint();
        var controller = CreateController(
            createEndpoint: () => endpoint,
            tickCount64: () => 0);

        controller.SetMasterVolume(requested);

        Assert.Equal([expected], endpoint.VolumeWrites);
        Assert.Equal(1, endpoint.DisposeCount);
    }

    [Fact]
    public void SetMasterVolume_WithoutEndpoint_DoesNothing()
    {
        var controller = CreateController(
            createEndpoint: () => null,
            tickCount64: () => 0);

        controller.SetMasterVolume(0.75f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsMuted_ReadsEndpointAndReleasesEndpoint(bool endpointMuted)
    {
        var endpoint = new FakeAudioEndpoint { Muted = endpointMuted };
        var controller = CreateController(
            createEndpoint: () => endpoint,
            tickCount64: () => 0);

        Assert.Equal(endpointMuted, controller.IsMuted);
        Assert.Equal(1, endpoint.DisposeCount);
    }

    [Fact]
    public void IsMuted_WithoutEndpoint_ReturnsFalse()
    {
        var controller = CreateController(
            createEndpoint: () => null,
            tickCount64: () => 0);

        Assert.False(controller.IsMuted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetMute_ForwardsValueAndReleasesEndpoint(bool mute)
    {
        var endpoint = new FakeAudioEndpoint();
        var controller = CreateController(
            createEndpoint: () => endpoint,
            tickCount64: () => 0);

        controller.SetMute(mute);

        Assert.Equal([mute], endpoint.MuteWrites);
        Assert.Equal(1, endpoint.DisposeCount);
    }

    [Fact]
    public void SetMute_WithoutEndpoint_DoesNothing()
    {
        var controller = CreateController(
            createEndpoint: () => null,
            tickCount64: () => 0);

        controller.SetMute(true);
    }

    [Fact]
    public void UnavailableEndpoint_IsNotRetriedUntilRetryDelayElapses()
    {
        long now = 1000;
        var attempts = 0;
        var endpoints = new List<FakeAudioEndpoint>();
        var controller = CreateController(
            createEndpoint: () =>
            {
                attempts++;
                if (attempts == 1)
                {
                    return null;
                }

                var endpoint = new FakeAudioEndpoint();
                endpoints.Add(endpoint);
                return endpoint;
            },
            tickCount64: () => now);

        Assert.False(controller.IsAvailable);
        Assert.False(controller.IsAvailable);
        now = 2999;
        Assert.False(controller.IsAvailable);
        Assert.Equal(1, attempts);

        now = 3000;
        Assert.True(controller.IsAvailable);
        Assert.Equal(2, attempts);
        Assert.Equal(1, Assert.Single(endpoints).DisposeCount);

        now = 3001;
        Assert.True(controller.IsAvailable);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public void EndpointException_StartsRetryWindow()
    {
        long now = 500;
        var attempts = 0;
        var controller = CreateController(
            createEndpoint: () =>
            {
                attempts++;
                throw new InvalidOperationException("audio service restart");
            },
            tickCount64: () => now);

        Assert.False(controller.IsAvailable);
        now = 2499;
        Assert.False(controller.IsAvailable);
        Assert.Equal(1, attempts);

        now = 2500;
        Assert.False(controller.IsAvailable);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void RetryDelay_IsConfigurable()
    {
        long now = 100;
        var attempts = 0;
        var controller = new AudioController(new AudioControllerDependencies
        {
            RetryDelayMilliseconds = 50,
            TickCount64 = () => now,
            CreateEndpoint = () =>
            {
                attempts++;
                return null;
            }
        });

        Assert.False(controller.IsAvailable);
        now = 149;
        Assert.False(controller.IsAvailable);
        Assert.Equal(1, attempts);

        now = 150;
        Assert.False(controller.IsAvailable);
        Assert.Equal(2, attempts);
    }

    private static AudioController CreateController(
        Func<IAudioEndpoint?> createEndpoint,
        Func<long> tickCount64)
    {
        return new AudioController(new AudioControllerDependencies
        {
            CreateEndpoint = createEndpoint,
            TickCount64 = tickCount64
        });
    }

    private sealed class FakeAudioEndpoint : IAudioEndpoint
    {
        public float MasterVolume { get; set; }

        public bool Muted { get; set; }

        public List<float> VolumeWrites { get; } = [];

        public List<bool> MuteWrites { get; } = [];

        public int DisposeCount { get; private set; }

        public float GetMasterVolumeLevelScalar()
        {
            return MasterVolume;
        }

        public void SetMasterVolumeLevelScalar(float level)
        {
            VolumeWrites.Add(level);
            MasterVolume = level;
        }

        public bool GetMute()
        {
            return Muted;
        }

        public void SetMute(bool mute)
        {
            MuteWrites.Add(mute);
            Muted = mute;
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }
}
