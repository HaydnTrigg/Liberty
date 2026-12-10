using System;
using System.Diagnostics;
using System.Threading;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class FrameClock
{
    private static readonly long Start = Stopwatch.GetTimestamp();
    private static readonly nint Timer = Kernel32.CreateWaitableTimerExW(0, 0, Kernel32.CreateWaitableTimerHighResolution,
        Kernel32.TimerAllAccess);
    private static long frameStart = Start;

    public static double Seconds => Stopwatch.GetElapsedTime(Start).TotalSeconds;

    public static long Milliseconds => (long)Stopwatch.GetElapsedTime(Start).TotalMilliseconds;

    public static double WaitFrame(double minimumSeconds)
    {
        for (;;)
        {
            double remaining = minimumSeconds - Stopwatch.GetElapsedTime(frameStart).TotalSeconds;
            if (remaining <= 0)
            {
                break;
            }
            Wait(remaining);
        }
        long now = Stopwatch.GetTimestamp();
        double length = Stopwatch.GetElapsedTime(frameStart, now).TotalSeconds;
        frameStart = now;
        return length;
    }

    private static unsafe void Wait(double seconds)
    {
        if (Timer == 0)
        {
            Thread.Sleep(1);
            return;
        }
        long dueTime = -Math.Max(1, (long)(seconds * 10_000_000));
        if (Kernel32.SetWaitableTimer(Timer, &dueTime, 0, 0, 0, 0) == 0)
        {
            Thread.Sleep(1);
            return;
        }
        Kernel32.WaitForSingleObject(Timer, Kernel32.Infinite);
    }
}
