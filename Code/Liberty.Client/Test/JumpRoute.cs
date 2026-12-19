using Liberty.Client.Flight;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class JumpRoute
{
    public static readonly TestRoute Route = new() { Name = "jump", Start = Start, Update = Update };

    internal static SystemId s_startSystem;

    internal static ObjectId NearestGate()
    {
        Universe.StarSystem? system = Universe.GetSystem(Player.System);
        Vector position = PlayerObject().GetPosition();
        ObjectId nearest = ObjectId.None;
        float nearestDistance = 0.0f;
        Universe.StarSystem.SystemObject systemObject = new Universe.StarSystem.SystemObject();
        for (uint objectIndex = 0; system != null && objectIndex < system.GetObjectCount(); objectIndex++)
        {
            if (!system.GetObject((int)objectIndex, systemObject) || systemObject.GotoSystem == SystemId.None)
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

    internal static void Start()
    {
        if (TestDriver.LoadSave())
        {
            TestDriver.Report("save loaded");
        }
    }

    internal static void Update()
    {
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        if (s_startSystem == SystemId.None)
        {
            s_startSystem = Player.System;
            ObjectId gate = NearestGate();
            if (gate == ObjectId.None)
            {
                TestDriver.Finish(false, "the system has no jump gate or hole");
            }
            else if (TestDriver.DockWith(gate))
            {
                TestDriver.Report("in space, docking with the gate");
            }
        }
        else if (Player.System != s_startSystem)
        {
            TestDriver.Finish(true, null);
        }
    }
}
