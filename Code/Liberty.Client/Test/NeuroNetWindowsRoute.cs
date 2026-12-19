using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Test;

public static class NeuroNetWindowsRoute
{
    public static readonly TestRoute Route = new() { Name = "nnwindows", Start = Start, Update = Update };

    public static readonly TestRoute Multiplayer = new() { Name = "mp-nnwindows", Start = StartMultiplayer, Update = UpdateMultiplayer };

    internal const ulong SettleTime = 300;

    internal const ulong WindowTime = 8000;

    internal const ulong ResendTime = 2000;

    public class Window
    {
        public UserCommand KeyMapEvent;

        public string? Name;
    }

    internal static readonly Window[] s_singlePlayerWindows = new Window[]
    {
        new Window { KeyMapEvent = UserCommand.NavMap, Name = "NeuroNetNavMap" },
        new Window { KeyMapEvent = UserCommand.Inventory, Name = "NN_Inventory" },
        new Window { KeyMapEvent = UserCommand.StoryStar, Name = "NeuroNetStoryStar" },
        new Window { KeyMapEvent = UserCommand.PlayerStatistics, Name = "NN_PlayerInfo" },
        new Window { KeyMapEvent = UserCommand.Help, Name = "NN_Help" },
        new Window { KeyMapEvent = UserCommand.None, Name = "NN_Preferences" },
    };
    internal static readonly Window[] s_multiplayerWindows = new Window[]
    {
        new Window { KeyMapEvent = UserCommand.ChatWindow, Name = "ChatControl" },
        new Window { KeyMapEvent = UserCommand.GroupWindow, Name = "NN_GroupControl" },
    };

    public enum Step
    {
        StepLoad,

        StepToBase,

        StepSettle,

        StepOpening,

        StepClosing,

        StepFly,

        StepDone,
    }

    internal static Window[] s_windows = s_singlePlayerWindows;

    internal static int s_windowCount = s_singlePlayerWindows.Length;

    internal static Step s_step;

    internal static ulong s_stepStart;

    internal static ulong s_lastSent;

    internal static int s_windowIndex;

    internal static bool s_inSpace;

    internal static bool s_joined;

    internal static void Next(Step next)
    {
        s_step = next;
        s_stepStart = Autopilot.GameNow;
    }

    internal static void Fail(string? what)
    {
        string why = $"{s_windows[s_windowIndex].Name} did not {what} {(s_inSpace ? "in space" : "in the base")}";
        TestDriver.Finish(false, why);
    }

    internal static bool ButtonsMoving() =>
        NeuroNetMainButton.Opened != null &&
            (((IButtonMover)NeuroNetMainButton.Opened).IsActive() || ((IButtonScaler)NeuroNetMainButton.Opened).IsActive());

    internal static NeuroNetPause? PauseWindow() => (NeuroNetPause?)WindowManager.FindByType("NN_Pause");

    internal static bool Idle() =>
        !NeuroNet.IsUnavailable() && !NeuroNet.IsWindowOpen() && !ButtonsMoving() && PauseWindow() == null &&
            WindowManager.Find("NN_Preferences") == null;

    internal static void Open(Window asked) => KeyMap.SendEvent(asked.KeyMapEvent != UserCommand.None ? asked.KeyMapEvent : UserCommand.Pause, false);

    internal static bool IsShown(Window asked)
    {
        Window3D? shown = WindowManager.Find(asked.Name);
        return shown != null && shown.Visible;
    }

    internal static bool IsOpen(Window asked)
    {
        if (asked.KeyMapEvent != UserCommand.None)
        {
            return NeuroNet.IsWindowOpen() && !ButtonsMoving() && IsShown(asked);
        }
        if (PauseWindow() is NeuroNetPause pause)
        {
            pause.PerformAction(PauseAction.Options);
        }
        return WindowManager.Find(asked.Name) != null && PauseWindow() == null;
    }

    internal static void Close(Window asked)
    {
        if (asked.KeyMapEvent != UserCommand.None)
        {
            KeyMap.SendEvent(asked.KeyMapEvent, false);
        }
        else
        {
            TestDriver.PostKey(VirtualKey.Escape);
        }
    }

    internal static bool IsClosed(Window asked)
    {
        if (asked.KeyMapEvent != UserCommand.None)
        {
            return !NeuroNet.IsWindowOpen() && !IsShown(asked);
        }
        return WindowManager.Find(asked.Name) == null && !FrameTiming.IsSuspended();
    }

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
            Next(Step.StepToBase);
        }
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepLoad:
            case Step.StepDone:
                break;
            case Step.StepToBase:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Report("in the base");
                    Next(Step.StepSettle);
                }
                break;
            case Step.StepSettle:
                if (!Idle())
                {
                    if (Autopilot.GameNow - s_stepStart > WindowTime)
                    {
                        TestDriver.Finish(false, s_inSpace ? "the neural net is not available in space" :
                            "the neural net is not available in the base");
                    }
                }
                else if (Autopilot.GameNow - s_stepStart > SettleTime)
                {
                    Open(s_windows[s_windowIndex]);
                    Next(Step.StepOpening);
                    s_lastSent = s_stepStart;
                }
                break;
            case Step.StepOpening:
                if (IsOpen(s_windows[s_windowIndex]))
                {
                    TestDriver.Report($"{s_windows[s_windowIndex].Name} open {(s_inSpace ? "in space" : "in the base")}");
                    Close(s_windows[s_windowIndex]);
                    Next(Step.StepClosing);
                }
                else if (Autopilot.GameNow - s_stepStart > WindowTime)
                {
                    Fail("open");
                }
                else if (Autopilot.GameNow - s_lastSent > ResendTime && Idle())
                {
                    Open(s_windows[s_windowIndex]);
                    s_lastSent = Autopilot.GameNow;
                }
                break;
            case Step.StepClosing:
                if (IsClosed(s_windows[s_windowIndex]))
                {
                    if (++s_windowIndex < s_windowCount)
                    {
                        Next(Step.StepSettle);
                    }
                    else if (!s_inSpace)
                    {
                        s_inSpace = true;
                        s_windowIndex = 0;
                        Next(Step.StepFly);
                    }
                    else
                    {
                        Next(Step.StepDone);
                        TestDriver.Finish(true, null);
                    }
                }
                else if (Autopilot.GameNow - s_stepStart > WindowTime)
                {
                    Fail("close");
                }
                break;
            case Step.StepFly:
                if (TestDriver.LaunchAndFly())
                {
                    Next(Step.StepSettle);
                }
                break;
        }
    }

    internal static void StartMultiplayer()
    {
        s_windows = s_multiplayerWindows;
        s_windowCount = s_multiplayerWindows.Length;
    }

    internal static void UpdateMultiplayer()
    {
        if (!s_joined)
        {
            if (TestDriver.FindServer())
            {
                s_joined = true;
                if (TestDriver.JoinServer())
                {
                    TestDriver.Report("character started");
                    Next(Step.StepToBase);
                }
            }
        }
        else
        {
            Update();
        }
    }
}
