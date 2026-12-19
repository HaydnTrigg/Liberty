using System;
using Liberty.Client.Interface;

namespace Liberty.Client.Test;

public static class FramesRoute
{
    public static readonly TestRoute Route = new() { Name = "frames", Start = Start, Update = Update, Prepare = Prepare };

    internal const ulong MenuTime = 1000;

    internal const ulong BaseTime = 1000;

    public enum Step
    {
        Menu,

        Base,

        Fly,

        Done,
    }

    internal static Step s_step;

    internal static Step s_nextStep;

    internal static ulong s_stepStart;

    internal static string? s_capturedScene;

    internal static void Capture(string? scene)
    {
        string? folder = Environment.GetEnvironmentVariable("LIBERTY_USER_DATA");
        if (string.IsNullOrEmpty(folder) || !RenderHost.Started)
        {
            TestDriver.Finish(false, "the frame could not be captured");
            return;
        }
        string path = $"{folder}\\{scene}.bmp";
        if (!RenderHost.Pipeline.CaptureNextFrame(path))
        {
            TestDriver.Finish(false, "print_screen failed");
            return;
        }
        s_capturedScene = scene;
    }

    internal static void Prepare() => Intro.ChooseScene(0);

    internal static void Start()
    {
        s_step = Step.Menu;
        s_stepStart = Autopilot.GameNow;
    }

    internal static void Update()
    {
        if (s_capturedScene != null)
        {
            TestDriver.Report($"{s_capturedScene} captured");
            s_capturedScene = null;
            s_step = s_nextStep;
            s_stepStart = Autopilot.GameNow;
            if (s_step == Step.Base && TestDriver.LoadSave())
            {
                TestDriver.Report("save loaded");
            }
            else if (s_step == Step.Done)
            {
                TestDriver.Finish(true, null);
            }
            return;
        }

        ulong now = Autopilot.GameNow;
        switch (s_step)
        {
            case Step.Menu:
                if (now - s_stepStart > MenuTime)
                {
                    s_nextStep = Step.Base;
                    Capture("menu");
                }
                break;

            case Step.Base:
                if (!TestDriver.IdleInBase())
                {
                    s_stepStart = now;
                }
                else if (now - s_stepStart > BaseTime)
                {
                    s_nextStep = Step.Fly;
                    Capture("base");
                }
                break;

            case Step.Fly:
                if (TestDriver.LaunchAndFly())
                {
                    s_nextStep = Step.Done;
                    Capture("space");
                }
                break;

            case Step.Done:
                break;
        }
    }
}
