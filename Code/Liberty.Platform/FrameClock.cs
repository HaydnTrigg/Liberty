using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class FrameClock
{
    private static readonly nint s_timer = Kernel32.CreateWaitableTimerExW(0, 0, Kernel32.CreateWaitableTimerHighResolution,
        Kernel32.TimerAllAccess);
    private static long s_frameStart = Stopwatch.GetTimestamp();

    public static double FixedFrameSeconds { get; } =
        double.TryParse(Settings.GetValue("Game", "FixedFrameRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out double rate) && rate > 0
            ? 1.0 / rate
            : 0.0;

    public static double WaitFrame(double minimumSeconds)
    {
        if (FixedFrameSeconds > 0)
        {
            return FixedFrameSeconds;
        }
        for (;;)
        {
            double remaining = minimumSeconds - Stopwatch.GetElapsedTime(s_frameStart).TotalSeconds;
            if (remaining <= 0)
            {
                break;
            }
            Wait(remaining);
        }
        long now = Stopwatch.GetTimestamp();
        double length = Stopwatch.GetElapsedTime(s_frameStart, now).TotalSeconds;
        s_frameStart = now;
        return length;
    }

    private static void Wait(double seconds)
    {
        if (s_timer == 0)
        {
            Thread.Sleep(1);
            return;
        }
        long relativeDueTimeIn100Nanoseconds = -Math.Max(1, (long)(seconds * TimeSpan.TicksPerSecond));
        if (!Kernel32.SetWaitableTimer(s_timer, relativeDueTimeIn100Nanoseconds, 0, 0, 0, false))
        {
            Thread.Sleep(1);
            return;
        }
        Kernel32.WaitForSingleObject(s_timer, Kernel32.Infinite);
    }
}
