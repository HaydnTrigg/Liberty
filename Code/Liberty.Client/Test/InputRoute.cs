using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Platform.Interop;

namespace Liberty.Client.Test;

public static class InputRoute
{
    public static readonly TestRoute Route = new() { Name = "input", Start = Start, Update = Update };

    internal const ulong StepTime = 5000;

    internal const ulong PageSettleTime = 300;

    internal const int MaxMovePerFrame = 8;

    internal const int TabCount = 4;

    public enum Step
    {
        StepToOptions,

        StepRelease,

        StepOptionsOpen,

        StepToTab,

        StepTabRelease,

        StepPageShown,

        StepPageSettle,

        StepBackToMenu,
    }

    internal static Step s_step;

    internal static ulong s_stepStart;

    internal static int s_tabIndex;

    internal static void Enter(Step next)
    {
        s_step = next;
        s_stepStart = Autopilot.GameNow;
    }

    internal static int ClampToMovePerFrame(int value) =>
        value < -MaxMovePerFrame ? -MaxMovePerFrame : value > MaxMovePerFrame ? MaxMovePerFrame : value;

    internal static bool MoveTo(Point target)
    {
        int deltaX = target.X - Mouse.Position.X;
        int deltaY = target.Y - Mouse.Position.Y;
        if (Math.Abs(deltaX) <= 1 && Math.Abs(deltaY) <= 1)
        {
            return true;
        }
        Platform.Input.Mouse.Inject(ClampToMovePerFrame(deltaX), ClampToMovePerFrame(deltaY), 0);
        return false;
    }

    internal static void Start() => Enter(Step.StepToOptions);

    internal static void Update()
    {
        ulong elapsed = Autopilot.GameNow - s_stepStart;
        Point target = default;
        NeuroNetPreferences? options = Intro.GetOptions();
        switch (s_step)
        {
            case Step.StepToOptions:
                if (!Intro.GetMenuButtonCenter(IntroState.Options, ref target))
                {
                    TestDriver.Finish(false, "the Options button is not on the screen");
                }
                else if (MoveTo(target))
                {
                    TestDriver.Report("the mouse on Options");
                    Platform.Input.Mouse.InjectButton(0, pressed: true);
                    Enter(Step.StepRelease);
                }
                break;

            case Step.StepRelease:
                Platform.Input.Mouse.InjectButton(0, pressed: false);
                Enter(Step.StepOptionsOpen);
                break;

            case Step.StepOptionsOpen:
                if (options != null)
                {
                    TestDriver.Report("options open");
                    s_tabIndex = -1;
                    Enter(Step.StepPageSettle);
                }
                else if (elapsed > StepTime)
                {
                    TestDriver.Finish(false, "the options did not open");
                }
                break;

            case Step.StepToTab:
                if (options == null || !options.TabCenter(s_tabIndex, ref target))
                {
                    TestDriver.Finish(false, "the options' tab is not on the screen");
                }
                else if (MoveTo(target))
                {
                    Platform.Input.Mouse.InjectButton(0, pressed: true);
                    Enter(Step.StepTabRelease);
                }
                break;

            case Step.StepTabRelease:
                Platform.Input.Mouse.InjectButton(0, pressed: false);
                Enter(Step.StepPageShown);
                break;

            case Step.StepPageShown:
                if (options != null && options.ShownPage == (PreferencesButton)s_tabIndex)
                {
                    TestDriver.Report($"options page {s_tabIndex}");
                    Enter(Step.StepPageSettle);
                }
                else if (elapsed > StepTime)
                {
                    string why = $"the options page {s_tabIndex} did not show";
                    TestDriver.Finish(false, why);
                }
                break;

            case Step.StepPageSettle:
                if (elapsed > PageSettleTime)
                {
                    if (++s_tabIndex < TabCount)
                    {
                        Enter(Step.StepToTab);
                    }
                    else
                    {
                        TestDriver.PostKey(VirtualKey.Escape);
                        Enter(Step.StepBackToMenu);
                    }
                }
                break;

            case Step.StepBackToMenu:
                if (Intro.IsMenuIdle())
                {
                    TestDriver.Finish(true, null);
                }
                else if (elapsed > 2 * StepTime)
                {
                    TestDriver.Finish(false, "Escape did not bring the main menu back");
                }
                break;
        }
    }
}
