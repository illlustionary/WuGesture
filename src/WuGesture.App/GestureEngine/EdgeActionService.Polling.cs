using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WuGesture.App.GestureEngine;

internal sealed partial class EdgeActionService : IDisposable
{
    private void StartMousePolling()
    {
        mousePollStop.Reset();
        var thread = new Thread(MousePollLoop)
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
            Name = "WuGesture Edge Poll"
        };
        mousePollThread = thread;
        thread.Start();
    }

    private void StopMousePolling()
    {
        mousePollStop.Set();
        var thread = mousePollThread;
        mousePollThread = null;
        if (thread is not null && thread != Thread.CurrentThread)
        {
            thread.Join(TimeSpan.FromSeconds(1));
        }
    }

    /// <summary>
    /// Edge detection used to run on a WinForms timer on the UI thread, so any slow window
    /// or process query inside <see cref="HandleMouseLocation"/> froze the whole interface.
    /// It now runs on its own thread; actions still marshal back to the UI through <see cref="Post"/>.
    /// </summary>
    private void MousePollLoop()
    {
        while (true)
        {
            bool stopRequested;
            try
            {
                stopRequested = mousePollStop.Wait(EdgeActionRuntimeDefaults.MousePollIntervalMs);
            }
            catch (ObjectDisposedException)
            {
                // Dispose() only reaches this after the stop event was set and the join timed out.
                return;
            }

            if (stopRequested)
            {
                return;
            }

            try
            {
                lock (stateLock)
                {
                    if (disposed)
                    {
                        return;
                    }

                    if (!TryGetCursorPosition(out var cursor))
                    {
                        // GetCursorPos fails while another desktop is active (lock screen, UAC prompt,
                        // display wake-up). Cursor.Position would silently fall back to (0, 0), which is
                        // the top-left corner and would fire that edge action by itself.
                        ResetActiveState();
                        continue;
                    }

                    HandleMouseLocation(cursor);
                }
            }
            catch (Exception exception)
            {
                LogPollFailure(exception);
            }
        }
    }

    private void LogPollFailure(Exception exception)
    {
        if (!pollFailureLogGate.TryAcquire(Stopwatch.GetTimestamp(), PollFailureLogInterval))
        {
            return;
        }

        AppLogger.Error(
            "EdgeActionService",
            "mouse-poll-failed",
            "Polling the cursor position for edge actions failed.",
            exception);
    }

    /// <summary>
    /// Ignores cursor samples for a short while. Right after a power resume or display change the cursor
    /// position and the input desktop are still settling: the sample can report (0, 0), which is the
    /// top-left corner, and injected input is rejected while the desktop is still switching.
    /// </summary>
    public void SuppressFor(TimeSpan duration)
    {
        var until = Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency);
        Interlocked.Exchange(ref suppressUntilTimestamp, until);
    }

    private bool IsSuppressed()
    {
        var until = Volatile.Read(ref suppressUntilTimestamp);
        return until != 0 && Stopwatch.GetTimestamp() < until;
    }

    private bool IsAnyMouseButtonPressed()
    {
        if (dependencies.AnyMouseButtonPressed is { } anyMouseButtonPressed)
        {
            return anyMouseButtonPressed();
        }

        return IsKeyPressed(Keys.LButton) || IsKeyPressed(Keys.RButton) || IsKeyPressed(Keys.MButton);
    }

    private static bool IsKeyPressed(Keys key)
    {
        return (GetAsyncKeyState((int)key) & 0x8000) != 0;
    }

    private bool TryGetCursorPosition(out Point position)
    {
        if (dependencies.CursorPosition is { } cursorPosition)
        {
            if (cursorPosition() is { } point)
            {
                position = point;
                return true;
            }

            position = default;
            return false;
        }

        if (NativeMethods.GetCursorPos(out var nativePoint))
        {
            position = new Point(nativePoint.X, nativePoint.Y);
            return true;
        }

        position = default;
        return false;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
