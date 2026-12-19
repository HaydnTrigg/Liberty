using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class SinglePlayerMissionRoute
{
    public static readonly TestRoute Route = new() { Name = "sp-mission", Start = Start, Update = Update };

    internal const ulong TargetTime = 5000;

    internal const float CloseIn = 300.0f;

    public enum Step
    {
        StepLoad,

        StepAccept,

        StepLaunch,

        StepGoto,

        StepFly,

        StepDone,
    }

    internal static Step s_step;

    internal static ulong s_stepStart;

    internal static Vector s_objective;

    internal static float s_startDistance;

    internal static void Next(Step next)
    {
        s_step = next;
        s_stepStart = Autopilot.GameNow;
    }

    internal static bool ObjectiveText(ref string text, int size)
    {
        text = "";
        for (int objectiveIndex = 0; objectiveIndex < Player.GetObjectiveCount(); objectiveIndex++)
        {
            MissionObjective objective = Require(Player.GetObjective(objectiveIndex));
            ObjectiveKind kind = objective.State.Kind;
            if (kind == ObjectiveKind.Hidden || kind == ObjectiveKind.Done)
            {
                continue;
            }
            objective.Text.Format(ref text, size - 1);
            for (int characterIndex = 0; characterIndex < text.Length; characterIndex++)
            {
                if (!char.IsWhiteSpace(text[characterIndex]))
                {
                    return true;
                }
            }
            return false;
        }
        return false;
    }

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
            Next(Step.StepAccept);
        }
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepLoad:
            case Step.StepDone:
                break;

            case Step.StepAccept:
                if (MissionTest.AcceptFirstJob())
                {
                    Next(Step.StepLaunch);
                }
                break;

            case Step.StepLaunch:
                if (TestDriver.LaunchAndFly())
                {
                    Next(Step.StepGoto);
                }
                break;

            case Step.StepGoto:
            {
                SystemId system = SystemId.None;
                MissionObjective? first = Player.GetObjective(0);
                if (first == null || !first.GetLocation(ref s_objective, ref system))
                {
                    TestDriver.Finish(false, "the mission's objective has no place");
                    return;
                }
                HudContactList.ShowObjective(0);
                ClientGameObject? target = first.GetObject();
                if (target == null && HudWaypoint.Current != null)
                {
                    target = HudWaypoint.Current.GetObject();
                }
                ClientGameObject? player = Space.GetPlayer();
                Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
                if (target != null && ship != null)
                {
                    Hud.TargetObject(target.GetId(), 0);
                    KeyMap.SendEvent(UserCommand.ManeuverGoto, false);
                }
                if (target == null || ship == null || Require(ship.GetBehaviorInterface()).CurrentBehavior != BehaviorType.Goto)
                {
                    if (Autopilot.GameNow - s_stepStart > TargetTime)
                    {
                        TestDriver.Finish(false, target == null ? "the objective was not targeted"
                            : "the ship did not take the goto");
                    }
                    return;
                }
                s_startDistance = (s_objective - Require(player).GetPosition()).Magnitude();
                TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"going to the objective, {(double)s_startDistance:F0} m away"));
                Next(Step.StepFly);
                break;
            }

            case Step.StepFly:
            {
                ClientGameObject? player = Space.GetPlayer();
                if (player == null || Player.GetObjectiveCount() == 0)
                {
                    TestDriver.Finish(false, "the ship or the objectives are gone");
                    return;
                }
                float distance = (s_objective - player.GetPosition()).Magnitude();
                string text = "";
                if ((s_startDistance - distance < CloseIn && distance > CloseIn) || !ObjectiveText(ref text, 256))
                {
                    return;
                }
                TestDriver.Report(string.Create(CultureInfo.InvariantCulture, $"{(double)distance:F0} m from the objective; \"{text}\""));
                Next(Step.StepDone);
                TestDriver.Finish(true, null);
                break;
            }
        }
    }
}
