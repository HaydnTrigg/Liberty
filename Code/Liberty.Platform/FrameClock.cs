using System;
using System.Diagnostics;
using System.Threading;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class FrameClock
{
    private static readonly nint s_timer = Kernel32.CreateWaitableTimerExW(0, 0, Kernel32.CreateWaitableTimerHighResolution,
        Kernel32.TimerAllAccess);
    private static long s_frameStart = Stopwatch.GetTimestamp();

    public static double WaitFrame(double minimumSeconds)
    {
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
        long relativeDueTimeIn100Nanoseconds = -Math.Max(1, (long)(seconds * 10_000_000));
        if (!Kernel32.SetWaitableTimer(s_timer, relativeDueTimeIn100Nanoseconds, 0, 0, 0, false))
        {
            Thread.Sleep(1);
            return;
        }
        Kernel32.WaitForSingleObject(s_timer, Kernel32.Infinite);
    }
}
