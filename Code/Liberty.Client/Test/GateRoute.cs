using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class GateRoute
{
    public static readonly TestRoute Route = new() { Name = "gate", SkipsMenu = true, Start = Start, Update = Update };

    private const double SampleInterval = 0.5;
    private const double ArrivalWait = 1.0;

    private const float ExitRange = 3000.0f;

    private static Destination s_gate;
    private static Destination s_exit;
    private static double s_dockTime;
    private static double s_sampleTime;
    private static double s_arrivalTime;

    private static string[] s_lane = [];
    private static bool s_inLane;

    private static void Start()
    {
        string? system = Environment.GetEnvironmentVariable("LIBERTY_TEST_GATE_SYSTEM");
        if (!Destination.TryRead(out s_gate) || string.IsNullOrEmpty(system) ||
            !ReadPosition("LIBERTY_TEST_GATE_EXIT", out Vector exit))
        {
            TestDriver.Finish(false, "the gate is not set");
            return;
        }
        s_exit = s_gate with { System = Universe.GetSystemId(system), Position = exit };
        string? lane = Environment.GetEnvironmentVariable("LIBERTY_TEST_LANE");
        s_lane = lane?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        ProtectFromLaunch();
    }

    private static bool RideLane()
    {
        if (!TestDriver.InControlInSpace())
        {
            return false;
        }
        Protect();
        if (!s_inLane)
        {
            SpacePop.SetTradelaneAttacks(false);
            s_inLane = TestDriver.DockWith(ObjectId.FromNickname(s_lane[0]));
            return false;
        }
        if (Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving in the lane");
        }
        if (PlayerShip().GetBehaviorInterface()!.CurrentBehavior == BehaviorType.Dock)
        {
            return false;
        }
        if (!TradeLaneRoute.FindObject(s_lane[^1], out Vector end) ||
            (Space.GetPlayer()!.GetPosition() - end).Magnitude() > TradeLaneRoute.ArrivedDistance)
        {
            TestDriver.Finish(false, "the ship left the lane before its end");
            return false;
        }
        PlayerControls.SetThrottle(0.0f);
        TestDriver.Report("out of the lane");
        return true;
    }

    private static void Update()
    {
        if (TestDriver.Died)
        {
            TestDriver.Finish(false, "the ship was destroyed");
            return;
        }
        bool inControl = TestDriver.InControlInSpace();
        double time = Timing.GetGlobalTime();
        if (s_dockTime == 0)
        {
            if (s_lane.Length > 0)
            {
                if (RideLane())
                {
                    s_lane = [];
                    Moved();
                }
            }
            else if (inControl && TestDriver.DockWith(s_gate.Dock))
            {
                Protect();
                s_dockTime = time;
            }
            return;
        }
        if (Space.GetPlayer() == null)
        {
            return;
        }
        bool arrived = Player.System == s_exit.System &&
            (Space.GetPlayer()!.GetPosition() - s_exit.Position).Magnitude() < ExitRange;
        if (time - s_sampleTime >= SampleInterval)
        {
            s_sampleTime = time;
            Sample(time - s_dockTime, arrived, inControl);
            if (Environment.GetEnvironmentVariable("LIBERTY_TEST_GATE_CAPTURE") != null)
            {
                TestDriver.Capture(string.Create(CultureInfo.InvariantCulture, $"t{time - s_dockTime:000.00}"));
            }
        }
        if (inControl && arrived)
        {
            Protect();
            if (s_arrivalTime == 0)
            {
                s_arrivalTime = time;
            }
            else if (time - s_arrivalTime >= ArrivalWait)
            {
                TestDriver.Finish(true, null);
            }
        }
        else if (inControl && Player.System == s_gate.System && s_arrivalTime == 0 &&
            PlayerShip().GetBehaviorInterface()!.CurrentBehavior != BehaviorType.Dock)
        {
            TestDriver.Finish(false, "the ship gave up the dock");
        }
        else if (inControl && Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving");
        }
    }

    private static void Sample(double time, bool arrived, bool inControl)
    {
        var ship = PlayerShip();
        Vector position = Space.GetPlayer()!.GetPosition() - (arrived ? s_exit : s_gate).Position;
        Vector heading = -ship.GetOrientation().GetK();
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
            $"sample {time:F2} {(arrived ? "exit" : "gate")} {(inControl ? 1 : 0)} {(int)ship.GetBehaviorInterface()!.CurrentBehavior} " +
            $"{position.X:F1} {position.Y:F1} {position.Z:F1} {heading.X:F3} {heading.Y:F3} {heading.Z:F3} {ship.GetVelocity().Magnitude():F1}"));
    }
}
