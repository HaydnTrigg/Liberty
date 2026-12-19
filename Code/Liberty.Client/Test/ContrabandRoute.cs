using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.MetaBehaviors;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class ContrabandRoute
{
    public static readonly TestRoute Route = new() { Name = "contraband-run", SkipsMenu = true, Start = Start, Update = Update };

    private static bool s_cruised;

    private const ulong HailWait = 120000;

    private static ulong s_hailEnd;

    private const ulong StatusInterval = 10000, DeathViewTime = 3000;

    private static bool s_launched, s_asked;
    private static ulong s_lastStatus, s_diedAt;

    private const double DropInterval = 0.5;

    private static int s_pieces, s_total, s_given;
    private static double s_lastDrop;
    private static bool? s_satisfied;

    private static void Start()
    {
        Patrol.Start();
        int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_GIVE"), out s_pieces);
        TestHooks.ScanResolved += (ship, satisfied) =>
        {
            if (Space.GetPlayer() is ClientGameObject player && player.GetId() == ship)
            {
                s_satisfied = satisfied;
                TestDriver.Report(satisfied ? "the scanner took the cargo" : "the scanner turned hostile");
            }
        };
        TestHooks.ShipHailed += ship =>
        {
            if (Space.GetPlayer() is ClientGameObject player && player.GetId() == ship)
            {
                s_hailEnd = GameNow + HailWait;
                TestDriver.Report("hailed for a scan");
            }
        };
    }

    private static void Give()
    {
        if (s_satisfied is bool satisfied)
        {
            TestDriver.Finish(satisfied, satisfied ? null : "the scanner turned hostile although all the cargo was given");
            return;
        }
        if (s_given >= s_total || FrameTiming.TotalTime - s_lastDrop < DropInterval)
        {
            return;
        }
        if (Player.FindCargo(GoodList.GetArchetypeId(NeuroNetMissionMessage.s_scanGood)) is not { } item)
        {
            return;
        }
        s_lastDrop = FrameTiming.TotalTime;
        int piece = Math.Min((s_total + s_pieces - 1) / s_pieces, s_total - s_given);
        PlayerObject().JettisonCargo(item.GetId(), (uint)piece, Player.ClientId);
        s_given += piece;
        TestDriver.Report($"dropped {piece} units ({s_given} of {s_total})");
    }

    private static void Update()
    {
        if (TestDriver.Died)
        {
            if (s_diedAt == 0)
            {
                s_diedAt = GameNow;
            }
            else if (GameNow - s_diedAt > DeathViewTime)
            {
                TestDriver.Finish(s_asked && s_pieces == 0, s_asked ? s_pieces == 0 ? null : "the ship died after the cargo was given" :
                    "the ship died before anyone asked for the cargo");
            }
            return;
        }
        if (!s_launched)
        {
            TestDriver.LaunchAndFly();
            s_launched = TestDriver.InControlInSpace();
            return;
        }
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        if (!s_cruised && PlayerShip().IsCruiseActive())
        {
            s_cruised = true;
            TestDriver.Report("cruising, though it should not");
        }
        if (!s_asked && WindowManager.Find("NeuroNetMissionMessage") is NeuroNetMissionMessage { DropCargoButton: not null } window)
        {
            s_asked = true;
            if (s_pieces == 0)
            {
                TestDriver.Report("asked to drop the cargo; refusing");
            }
            else
            {
                s_total = Player.FindCargo(GoodList.GetArchetypeId(NeuroNetMissionMessage.s_scanGood))?.GetCount() ?? 0;
                TestDriver.Report($"asked to drop the cargo; giving {s_total} units in {s_pieces} drops");
                WindowManager.Destroy(window);
            }
        }
        if (s_asked && s_pieces != 0)
        {
            Give();
        }
        if (s_asked || GameNow < s_hailEnd)
        {
            if (Require(PlayerShip().GetBehaviorInterface()).CurrentBehavior != BehaviorType.FreeFlight)
            {
                KeyMap.SendEvent(UserCommand.ManeuverFreeFlight, false);
            }
            CruiseOff(PlayerShip());
            PlayerControls.SetThrottle(0.0f);
        }
        else
        {
            Patrol.Fly();
        }
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"{(s_asked ? s_pieces == 0 ? "waiting to be killed" : "waiting for the scanner" : "waiting to be asked")}; hull {PlayerShip().GetHitPoints():F0}"));
        }
    }
}
