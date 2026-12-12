namespace Liberty.Client.Common;

public static class FrameTiming
{
    public static float FrameRateCap = 200.0f;

    public static double GetTotalTime()
    {
        return s_totalTime;
    }

    public static double GetDelta()
    {
        if (s_pauseCount != 0)
        {
            return 0.0;
        }

        return s_clampedDelta;
    }

    public static void Pause()
    {
        s_pauseCount++;
    }

    public static void Unpause()
    {
        s_pauseCount--;
    }

    public static int GetFrameCount()
    {
        return s_frameCount;
    }

    public static void Suspend(bool suspend)
    {
        if (suspend)
        {
            if (s_suspendCount == 0 && GameMode.IsSinglePlayer())
            {
                Sound.PauseAll();
            }

            s_suspendCount++;
        }
        else
        {
            if (--s_suspendCount == 0 && GameMode.IsSinglePlayer())
            {
                Sound.ResumeAll();
            }
        }
    }

    public static bool IsSuspended()
    {
        return s_suspendCount > 0;
    }

    public static bool IsGameSuspended()
    {
        if (GameMode.IsSinglePlayer())
        {
            return s_suspendCount > 0;
        }

        return false;
    }

    public static void Update()
    {
        double seconds = global::Liberty.Platform.FrameClock.WaitFrame(1.0 / FrameRateCap);

        if (seconds >= 1.0 / SlowestFrameRate)
        {
            seconds = 1.0 / SlowestFrameRate;
        }

        s_clampedDelta = seconds;

        s_totalTime += seconds;
        s_frameCount++;
    }

    internal const double SlowestFrameRate = 1.0;
    internal static double s_totalTime;
    internal static double s_clampedDelta;
    internal static int s_frameCount;
    internal static int s_pauseCount = 0;
    internal static int s_suspendCount;
}
