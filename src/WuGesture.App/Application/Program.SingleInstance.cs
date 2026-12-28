using WuGesture.App.GestureEngine;

namespace WuGesture.App;

static partial class Program
{
    private static void SignalExistingInstance()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var showExistingInstanceEvent = EventWaitHandle.OpenExisting(AppIdentity.ShowExistingInstanceEventName);
                using var showExistingInstanceCompletedEvent = EventWaitHandle.OpenExisting(
                    AppIdentity.ShowExistingInstanceCompletedEventName);
                showExistingInstanceCompletedEvent.Reset();
                AllowSetForegroundWindow(AsfwAny);
                showExistingInstanceEvent.Set();
                showExistingInstanceCompletedEvent.WaitOne(TimeSpan.FromSeconds(3));
                return;
            }
            catch (Exception exception)
            {
                AppLogger.Warning("Program", "existing-instance-signal-retry", $"Unable to signal the existing instance on attempt {attempt + 1}.", exception);
                Thread.Sleep(100);
            }
        }

        AppLogger.Warning("Program", "existing-instance-signal-failed", "Unable to signal an existing instance after all retries.");
    }

    private static void RequestExistingInstanceExit()
    {
        EventWaitHandle? exitRequestedEvent = null;
        EventWaitHandle? exitRequestedCompletedEvent = null;
        try
        {
            for (var attempt = 0; attempt < 10 && exitRequestedEvent is null; attempt++)
            {
                try
                {
                    exitRequestedEvent = EventWaitHandle.OpenExisting(AppIdentity.ExitRequestedEventName);
                    exitRequestedCompletedEvent = EventWaitHandle.OpenExisting(
                        AppIdentity.ExitRequestedCompletedEventName);
                }
                catch (Exception exception)
                {
                    exitRequestedEvent?.Dispose();
                    exitRequestedEvent = null;
                    exitRequestedCompletedEvent?.Dispose();
                    exitRequestedCompletedEvent = null;
                    AppLogger.Warning("Program", "exit-request-retry", $"Unable to open the exit request events on attempt {attempt + 1}.", exception);
                    Thread.Sleep(100);
                }
            }

            if (exitRequestedEvent is null || exitRequestedCompletedEvent is null)
            {
                AppLogger.Warning("Program", "exit-request-failed", "Unable to reach the existing instance after all retries.");
                return;
            }

            exitRequestedCompletedEvent.Reset();
            exitRequestedEvent.Set();
            if (exitRequestedCompletedEvent.WaitOne(TimeSpan.FromSeconds(8)))
            {
                AppLogger.Information("Program", "exit-request-accepted", "The existing instance accepted the exit request.");
            }
            else
            {
                AppLogger.Warning("Program", "exit-request-timeout", "The existing instance did not confirm the exit request in time.");
            }
        }
        finally
        {
            exitRequestedEvent?.Dispose();
            exitRequestedCompletedEvent?.Dispose();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);

    private static void ListenForExistingInstanceRequests(
        EventWaitHandle showExistingInstanceEvent,
        EventWaitHandle showExistingInstanceCompletedEvent,
        EventWaitHandle exitRequestedEvent,
        EventWaitHandle exitRequestedCompletedEvent,
        MainForm form,
        CancellationToken cancellationToken)
    {
        var requestEvents = new WaitHandle[] { showExistingInstanceEvent, exitRequestedEvent };
        while (!cancellationToken.IsCancellationRequested)
        {
            var signaled = WaitHandle.WaitAny(requestEvents, TimeSpan.FromMilliseconds(250));
            if (signaled == WaitHandle.WaitTimeout || !TryWaitForFormHandle(form, cancellationToken))
            {
                continue;
            }

            try
            {
                if (signaled == 0)
                {
                    form.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            form.ShowExistingInstance();
                        }
                        finally
                        {
                            showExistingInstanceCompletedEvent.Set();
                        }
                    }));
                }
                else
                {
                    AppLogger.Information("Program", "exit-request-received", "Closing the app because another instance requested an exit.");
                    form.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            form.RequestClose();
                        }
                        finally
                        {
                            exitRequestedCompletedEvent.Set();
                        }
                    }));
                }
            }
            catch (Exception exception)
            {
                AppLogger.Warning("Program", "existing-instance-ui-dispatch-failed", "Unable to dispatch the existing-instance request to the UI thread.", exception);
            }
        }
    }

    private static bool TryWaitForFormHandle(MainForm form, CancellationToken cancellationToken)
    {
        var waitUntil = DateTime.UtcNow.AddSeconds(3);
        while (!cancellationToken.IsCancellationRequested &&
            !form.IsDisposed &&
            !form.IsHandleCreated &&
            DateTime.UtcNow < waitUntil)
        {
            Thread.Sleep(50);
        }

        return !cancellationToken.IsCancellationRequested && !form.IsDisposed && form.IsHandleCreated;
    }
}
