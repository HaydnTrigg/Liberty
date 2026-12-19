using System;
using System.Diagnostics;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class TradeLaneRoute
{
    public static readonly TestRoute Route = new() { Name = "tradelane", SkipsMenu = true, Start = Start, Update = Update };

    internal const string DefaultRingPrefix = "Ku01_Trade_Lane_Ring_";

    internal const int DefaultFirstRing = 47;

    internal const int DefaultLastRing = 53;

    private static string[][] s_lanes = [];

    private static int s_lane;

    internal static string[] s_rings = [];

    internal static bool s_strict;

    internal const float ArrivedDistance = 5000.0f;

    internal static bool s_dockingStarted;

    internal static Vector s_lastRing;

    private static double? s_laneLeft;

    private static double? s_spaceEntered;

    private static readonly Stopwatch s_realTime = new();

    private static void Pass()
    {
        TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
            $"flight {Timing.GetGlobalTime() - s_spaceEntered:F1} game seconds in {s_realTime.Elapsed.TotalSeconds:F1} real seconds"));
        TestDriver.Finish(true, null);
    }

    internal static bool FindObject(string nickname, out Vector position)
    {
        Universe.StarSystem? system = Universe.GetSystem(Player.System);
        Universe.StarSystem.SystemObject systemObject = new Universe.StarSystem.SystemObject();
        for (uint objectIndex = 0; system != null && objectIndex < system.GetObjectCount(); objectIndex++)
        {
            if (system.GetObject((int)objectIndex, systemObject) && string.Equals(systemObject.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
            {
                position = systemObject.Position;
                return true;
            }
        }
        position = default;
        return false;
    }

    internal static string RingAhead()
    {
        Vector position = PlayerObject().GetPosition();
        float distanceLeft = (position - s_lastRing).Magnitude();
        string ahead = s_rings[^1];
        float aheadDistance = float.MaxValue;
        for (int ringIndex = 0; ringIndex < s_rings.Length - 1; ringIndex++)
        {
            if (FindObject(s_rings[ringIndex], out Vector ringPosition) && (ringPosition - s_lastRing).Magnitude() < distanceLeft)
            {
                float distance = (ringPosition - position).Magnitude();
                if (distance < aheadDistance)
                {
                    ahead = s_rings[ringIndex];
                    aheadDistance = distance;
                }
            }
        }
        return ahead;
    }

    private static string[][] ReadLanes()
    {
        string? lanes = Environment.GetEnvironmentVariable("LIBERTY_TEST_LANE");
        s_strict = !string.IsNullOrEmpty(lanes);
        if (!string.IsNullOrEmpty(lanes))
        {
            return Array.ConvertAll(lanes.Split(';', StringSplitOptions.RemoveEmptyEntries),
                lane => lane.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        string[] rings = new string[DefaultLastRing - DefaultFirstRing + 1];
        for (int ringIndex = 0; ringIndex < rings.Length; ringIndex++)
        {
            rings[ringIndex] = DefaultRingPrefix + (DefaultFirstRing + ringIndex);
        }
        return [rings];
    }

    private static bool FindLane()
    {
        s_rings = s_lanes[s_lane];
        if (s_rings.Length < 2 || !FindObject(s_rings[^1], out s_lastRing) || !FindObject(s_rings[0], out _))
        {
            TestDriver.Finish(false, "the system does not have the lane's rings");
            return false;
        }
        return true;
    }

    private static void Dock()
    {
        s_dockingStarted = true;
        s_laneLeft = null;
        if (TestDriver.DockWith(ObjectId.FromNickname(s_rings[0])))
        {
            TestDriver.Report($"in space, docking with {s_rings[0]}");
        }
    }

    internal static void Start()
    {
        s_lanes = ReadLanes();
    }

    internal static void Update()
    {
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        double now = Timing.GetGlobalTime();
        if (s_spaceEntered == null)
        {
            if (!FindLane())
            {
                return;
            }
            if (s_strict)
            {
                SpacePop.SetTradelaneAttacks(false);
            }
            PlayerControls.SetThrottle(0.0f);
            s_spaceEntered = now;
            s_realTime.Restart();
        }

        if (s_laneLeft != null)
        {
            if (++s_lane == s_lanes.Length)
            {
                Pass();
            }
            else if (FindLane())
            {
                Dock();
            }
        }
        else if (!s_dockingStarted)
        {
            Dock();
        }
        else if ((PlayerObject().GetPosition() - s_lastRing).Magnitude() < ArrivedDistance)
        {
            if (Require(Require(Ship.Cast(PlayerObject().Link.CommonObject)).GetBehaviorInterface()).CurrentBehavior != BehaviorType.Dock)
            {
                s_laneLeft = now;
                PlayerControls.SetThrottle(0.0f);
            }
        }
        else if (Require(Require(Ship.Cast(PlayerObject().Link.CommonObject)).GetBehaviorInterface()).CurrentBehavior != BehaviorType.Dock)
        {
            string ring = RingAhead();
            if (s_strict)
            {
                TestDriver.Finish(false, $"the ship left the lane before {ring}");
                return;
            }
            Hud.TargetObject(ObjectId.FromNickname(ring), 0);
            KeyMap.SendEvent(UserCommand.ManeuverDock, false);
            if (Require(Require(Ship.Cast(PlayerObject().Link.CommonObject)).GetBehaviorInterface()).CurrentBehavior == BehaviorType.Dock)
            {
                TestDriver.Report($"out of the lane, docking with {ring}");
            }
            else
            {
                TestDriver.Report($"out of the lane before {ring}, which refuses to dock (the lane disrupted)");
                Pass();
            }
        }
    }
}
