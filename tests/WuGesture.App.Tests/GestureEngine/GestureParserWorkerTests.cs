using System.Collections.Concurrent;
using System.Diagnostics;
using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class GestureParserWorkerTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

    [Fact]
    public void EnqueueAfterLatestMove_PreservesTheLastMoveBeforeTheEndEvent()
    {
        var executionOrder = new ConcurrentQueue<string>();
        using var worker = new GestureParserWorker();

        void Record(string name)
        {
            executionOrder.Enqueue(name);
        }

        worker.Enqueue(() => Record("start"));
        worker.EnqueueLatestMove(() => Record("move"));
        worker.EnqueueAfterLatestMove(() => Record("end"));
        worker.Start();

        WaitUntil(() => executionOrder.Count == 3, "all queued parser actions");
        Assert.Equal(["start", "move", "end"], executionOrder);
    }

    [Fact]
    public void EnqueueAfterLatestMove_KeepsWheelAndModifiersAfterThePendingMove()
    {
        var executionOrder = new ConcurrentQueue<string>();
        using var worker = new GestureParserWorker();

        void Record(string name)
        {
            executionOrder.Enqueue(name);
        }

        // Mirrors a held gesture: each wheel/modifier/end event flushes the move pending at
        // that moment so it is parsed before the event that depends on the trajectory.
        worker.Enqueue(() => Record("start"));
        worker.EnqueueLatestMove(() => Record("move1"));
        worker.EnqueueAfterLatestMove(() => Record("wheel"));
        worker.EnqueueLatestMove(() => Record("move2"));
        worker.EnqueueAfterLatestMove(() => Record("modifiers"));
        worker.EnqueueAfterLatestMove(() => Record("end"));
        worker.Start();

        WaitUntil(() => executionOrder.Count == 6, "all queued parser actions");
        Assert.Equal(["start", "move1", "wheel", "move2", "modifiers", "end"], executionOrder);
    }

    [Fact]
    public void AFailedActionDoesNotStopLaterActions()
    {
        var completed = 0;
        using var worker = new GestureParserWorker();

        worker.Start();
        worker.Enqueue(() => throw new InvalidOperationException("boom"));
        worker.Enqueue(() => Volatile.Write(ref completed, 1));

        WaitUntil(() => Volatile.Read(ref completed) == 1, "the action queued after a failed one");
    }

    private static void WaitUntil(Func<bool> condition, string description)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed >= WaitTimeout)
            {
                throw new TimeoutException($"Timed out after {WaitTimeout.TotalSeconds:0}s waiting for {description}.");
            }

            Thread.Sleep(5);
        }
    }
}
