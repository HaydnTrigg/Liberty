
namespace Liberty.Client;
using static Liberty.Client.Timing_cpp;

public static partial class Globals
{
    public static double Timing_GetTotalTime()
    {
        return totalTime;
    }

    public static double Timing_GetDelta()
    {
        if (pauseCount != 0)
        {
            return 0.0;
        }

        return clampedDelta;
    }

    public static void Timing_Pause()
    {
        pauseCount++;
    }

    public static void Timing_Unpause()
    {
        pauseCount--;
    }

    public static int Timing_GetFrameCount()
    {
        return frameCount;
    }

    public static void Timing_Suspend(bool suspend)
    {
        if (suspend)
        {
            if (suspendCount == 0 && SinglePlayer())
            {
                Sound_PauseAll();
            }

            suspendCount++;
        }
        else
        {
            if (--suspendCount == 0 && SinglePlayer())
            {
                Sound_ResumeAll();
            }
        }
    }

    public static bool Timing_IsSuspended()
    {
        return suspendCount > 0;
    }

    public static bool Timing_IsGameSuspended()
    {
        if (SinglePlayer())
        {
            return suspendCount > 0;
        }

        return false;
    }

    public static void Timing_Update()
    {
        double dt = global::Liberty.Platform.FrameClock.WaitFrame(1.0 / minFrameRateCap);

        if (dt >= 1.0 / MAX_FRAME_RATE)
        {
            dt = 1.0 / MAX_FRAME_RATE;
        }

        clampedDelta = dt;

        totalTime += dt;
        frameCount++;
    }
}

internal static partial class Timing_cpp
{
    internal const double MAX_FRAME_RATE = 1.0;
    internal static double totalTime;
    internal static double clampedDelta;
    internal static int frameCount;
    internal static int pauseCount = 0;
    internal static int suspendCount;
}
