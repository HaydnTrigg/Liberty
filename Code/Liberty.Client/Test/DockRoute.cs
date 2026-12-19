using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;
using static Liberty.Client.Test.RouteSteps;

namespace Liberty.Client.Test;

public static class DockRoute
{
    public static readonly TestRoute Route = Route("dock", Run);
    public static readonly TestRoute Multiplayer = Route("mp-dock", RunMultiplayer);

    internal static ObjectId NearestDock(BaseId @base)
    {
        Universe.StarSystem? system = Universe.GetSystem(Player.System);
        Vector position = PlayerObject().GetPosition();
        ObjectId nearest = ObjectId.None;
        float nearestDistance = 0.0f;
        Universe.StarSystem.SystemObject systemObject = new Universe.StarSystem.SystemObject();
        for (uint objectIndex = 0; system != null && objectIndex < system.GetObjectCount(); objectIndex++)
        {
            if (!system.GetObject((int)objectIndex, systemObject) || systemObject.DockWith != @base)
            {
                continue;
            }
            float distance = (systemObject.Position - position).Magnitude();
            if (nearest == ObjectId.None || distance < nearestDistance)
            {
                nearest = ObjectId.FromNickname(systemObject.Nickname);
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private static IEnumerable<Func<bool>> Run()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
        return FlyOutAndDock();
    }

    private static IEnumerable<Func<bool>> RunMultiplayer()
    {
        ScriptSequence.SetTransitionScripts(0.0f);
        foreach (Func<bool> step in JoinServer())
        {
            yield return step;
        }
        foreach (Func<bool> step in FlyOutAndDock())
        {
            yield return step;
        }
    }

    private static IEnumerable<Func<bool>> FlyOutAndDock()
    {
        BaseId launchBase = BaseId.None;
        yield return () =>
        {
            if (Player.IsDocked())
            {
                launchBase = Player.GetBase();
            }
            return TestDriver.LaunchAndFly();
        };
        ObjectId dock = NearestDock(launchBase);
        if (dock == ObjectId.None)
        {
            yield return Fail("the base launched from has no dock in the system");
        }
        if (!TestDriver.DockWith(dock))
        {
            yield break;
        }
        TestDriver.Report("docking");
        yield return () => ClientMain.CurrentEnvironment == Gameflow.Get() && Player.IsDocked();
        TestDriver.Finish(Player.GetBase() == launchBase, "docked in another base");
    }
}
