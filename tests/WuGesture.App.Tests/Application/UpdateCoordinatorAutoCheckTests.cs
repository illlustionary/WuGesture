using System.Collections.Concurrent;
using WuGesture.App;
using WuGesture.App.Updater;

namespace WuGesture.App.Tests;

public sealed class UpdateCoordinatorAutoCheckTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task StartAutoCheck_ChecksAfterStartupDelayAndRepeatsEveryInterval()
    {
        var checks = 0;
        var settingsReads = 0;
        using var coordinator = CreateCoordinator(
            () =>
            {
                Interlocked.Increment(ref settingsReads);
                return new UpdateUiSettings { CheckForUpdates = true };
            },
            (_, _) =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(UpToDate());
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(10),
            autoCheckInterval: TimeSpan.FromMilliseconds(30));

        coordinator.StartAutoCheck();

        Assert.True(await WaitUntilAsync(() => Volatile.Read(ref checks) >= 3), "scheduled checks did not repeat");
        Assert.True(
            Volatile.Read(ref settingsReads) >= 4,
            "the setting should be read at startup and again before every trigger");
    }

    [Fact]
    public async Task DailyCheck_SkipsWhileDisabledAndPicksUpChangesOnTheNextCycle()
    {
        var enabled = 0;
        var checks = 0;
        var settingsReads = 0;
        var messages = new ConcurrentQueue<string>();
        using var coordinator = CreateCoordinator(
            () =>
            {
                Interlocked.Increment(ref settingsReads);
                return new UpdateUiSettings { CheckForUpdates = Volatile.Read(ref enabled) == 1 };
            },
            (_, _) =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(UpToDate());
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(10),
            autoCheckInterval: TimeSpan.FromMilliseconds(30),
            postMessage: messages.Enqueue);

        coordinator.StartAutoCheck();

        // The loop keeps ticking while disabled, but neither checks nor posts prompts.
        Assert.True(
            await WaitUntilAsync(() => Volatile.Read(ref settingsReads) >= 4),
            "the disabled loop stopped ticking");
        Assert.Equal(0, Volatile.Read(ref checks));
        Assert.Empty(messages);

        Volatile.Write(ref enabled, 1);
        Assert.True(
            await WaitUntilAsync(() => Volatile.Read(ref checks) >= 1),
            "enabling the setting did not take effect without a restart");

        Volatile.Write(ref enabled, 0);
        var checksAfterDisable = Volatile.Read(ref checks);
        var readsAfterDisable = Volatile.Read(ref settingsReads);
        Assert.True(
            await WaitUntilAsync(() => Volatile.Read(ref settingsReads) >= readsAfterDisable + 3),
            "the loop stopped ticking after being disabled again");
        Assert.Equal(checksAfterDisable, Volatile.Read(ref checks));
    }

    [Fact]
    public async Task Dispose_StopsTheDailyCheckLoop()
    {
        var checks = 0;
        var coordinator = CreateCoordinator(
            () => new UpdateUiSettings { CheckForUpdates = true },
            (_, _) =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(UpToDate());
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(5),
            autoCheckInterval: TimeSpan.FromMilliseconds(25));

        coordinator.StartAutoCheck();
        Assert.True(await WaitUntilAsync(() => Volatile.Read(ref checks) >= 1));

        coordinator.Dispose();
        var checksAtDispose = Volatile.Read(ref checks);

        await Task.Delay(150);
        Assert.Equal(checksAtDispose, Volatile.Read(ref checks));
    }

    [Fact]
    public async Task StartAutoCheck_AfterDispose_DoesNotStartTheLoop()
    {
        var checks = 0;
        var coordinator = CreateCoordinator(
            () => new UpdateUiSettings { CheckForUpdates = true },
            (_, _) =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(UpToDate());
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(5),
            autoCheckInterval: TimeSpan.FromMilliseconds(20));

        coordinator.Dispose();
        coordinator.StartAutoCheck();

        await Task.Delay(80);
        Assert.Equal(0, Volatile.Read(ref checks));
    }

    [Fact]
    public async Task ScheduledCheck_IsSkippedWhileAManualCheckIsRunningWithoutQueueingAnother()
    {
        var checks = 0;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var coordinator = CreateCoordinator(
            () => new UpdateUiSettings { CheckForUpdates = true },
            async (_, cancellationToken) =>
            {
                if (Interlocked.Increment(ref checks) == 1)
                {
                    await release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                }

                return UpToDate();
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(10),
            autoCheckInterval: TimeSpan.FromMilliseconds(150));

        coordinator.CheckForUpdate(manual: true);
        Assert.True(await WaitUntilAsync(() => Volatile.Read(ref checks) == 1));

        coordinator.StartAutoCheck();

        // Give the startup trigger and at least one daily tick time to fire while the manual check is blocked.
        await Task.Delay(200);
        Assert.Equal(1, Volatile.Read(ref checks));

        release.SetResult();
        Assert.True(
            await WaitUntilAsync(() => Volatile.Read(ref checks) >= 2),
            "the daily loop did not resume after the manual check finished");
    }

    [Fact]
    public async Task FailedScheduledCheck_IsNotRetriedUntilTheNextInterval()
    {
        var checks = 0;
        using var coordinator = CreateCoordinator(
            () => new UpdateUiSettings { CheckForUpdates = true },
            (_, _) =>
            {
                if (Interlocked.Increment(ref checks) == 1)
                {
                    throw new InvalidOperationException("network down");
                }

                return Task.FromResult(UpToDate());
            },
            autoCheckDelay: TimeSpan.FromMilliseconds(5),
            autoCheckInterval: TimeSpan.FromMilliseconds(200));

        coordinator.StartAutoCheck();
        Assert.True(await WaitUntilAsync(() => Volatile.Read(ref checks) >= 1));

        await Task.Delay(80);
        Assert.Equal(1, Volatile.Read(ref checks));

        Assert.True(
            await WaitUntilAsync(() => Volatile.Read(ref checks) >= 2),
            "the loop did not continue after a failed check");
    }

    private static UpdateCoordinator CreateCoordinator(
        Func<UpdateUiSettings?> getSettings,
        Func<string?, CancellationToken, Task<UpdateCheckResult>> check,
        TimeSpan? autoCheckDelay = null,
        TimeSpan? autoCheckInterval = null,
        Action<string>? postMessage = null)
    {
        return new UpdateCoordinator(
            getSettings,
            postMessage ?? (_ => { }),
            action => action(),
            () => true,
            () => true,
            () => { },
            autoCheckDelay ?? TimeSpan.FromMilliseconds(10),
            autoCheckInterval ?? TimeSpan.FromMilliseconds(40),
            () => { },
            check);
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + WaitTimeout;
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(10);
        }

        return true;
    }

    private static UpdateCheckResult UpToDate()
    {
        return new UpdateCheckResult(false, "0.0.0", null, null);
    }
}
