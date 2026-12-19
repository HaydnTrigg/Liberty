using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

internal static class Patrol
{
    private const double PlaceWait = 60.0;

    private const float Reached = 1000.0f;

    private static readonly List<(ObjectId Object, Vector Position, string Name)> s_loop = [];
    private static int s_next;
    private static double s_pauseEnd;

    public static void Start()
    {
        NoCruise = true;
        foreach (string place in (Environment.GetEnvironmentVariable("LIBERTY_TEST_LOOP") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = place.Split('@');
            string[] at = parts[1].Split(',');
            s_loop.Add((ObjectId.FromNickname(parts[0]), new Vector(float.Parse(at[0], CultureInfo.InvariantCulture),
                float.Parse(at[1], CultureInfo.InvariantCulture), float.Parse(at[2], CultureInfo.InvariantCulture)), parts[0]));
        }
    }

    public static void Fly()
    {
        if (s_loop.Count == 0 || Timing.GetGlobalTime() < s_pauseEnd)
        {
            PlayerControls.SetThrottle(0.0f);
            return;
        }
        (ObjectId @object, Vector position, string name) = s_loop[s_next];
        ClientGameObject? place = ObjectDatabase.FindById(@object, ObjectKind.Solar);
        if (place != null && !InGate &&
            (place.GetPosition() - PlayerObject().GetPosition()).Magnitude() - Require(place.Link.CommonObject).GetRadius() < Reached)
        {
            TestDriver.Report($"reached {name}, sitting still for {PlaceWait:F0} seconds");
            s_pauseEnd = Timing.GetGlobalTime() + PlaceWait;
            KeyMap.SendEvent(UserCommand.ManeuverFreeFlight, false);
            s_next = (s_next + 1) % s_loop.Count;
            Routed = false;
        }
        else if (FlyTo(@object, position, Player.System) && place != null)
        {
            Order(@object, UserCommand.ManeuverGoto, BehaviorType.Goto);
        }
    }
}
