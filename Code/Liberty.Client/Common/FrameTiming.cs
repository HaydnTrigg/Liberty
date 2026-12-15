using Liberty.Files.Profile;
using Liberty.Platform;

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

        return s_rendering ? s_renderDelta : s_clampedDelta;
    }

    public static bool BeginRender()
    {
        if (s_frameCount % s_renderEvery != 0)
        {
            return false;
        }

        if (!s_rendering)
        {
            s_renderDelta = s_skippedTime + s_clampedDelta;
            s_rendering = true;
        }

        return true;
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
        s_skippedTime = s_frameCount % s_renderEvery != 0 ? s_skippedTime + GetDelta() : 0.0;
        s_rendering = false;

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

    private static readonly int s_renderEvery = global::System.Math.Max(1,
        (int)ProfileSection.ParseUnsigned(Settings.GetValue("Graphics", "DrawEvery") ?? "1"));
    private static bool s_rendering;
    private static double s_skippedTime, s_renderDelta;
}
