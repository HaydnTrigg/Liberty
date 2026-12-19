using System;
using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MetaBehaviors;

public class GotoGuideDefinition : MetaBehaviorDefinition
{
    public ShipAi.DirectivePriority Priority;
    public List<GuideWaypoint> Waypoints = new();
    public Vector Offset;
    public Vector Destination;
    public float Radius;
    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";
    public bool Lead;

    public GotoGuideDefinition() : base(MetaBehaviorType.GotoGuide, null)
    {
        Priority = ShipAi.DirectivePriority.HoldFire;
        Lead = true;
    }

    public override void Read(IniReader ini)
    {
        Target = ini.GetString(0);
        float offsetZ = ini.GetFloat(3);
        float offsetY = ini.GetFloat(2);
        float offsetX = ini.GetFloat(1);
        Offset = new Vector(offsetX, offsetY, offsetZ);
        float destinationZ = ini.GetFloat(6);
        float destinationY = ini.GetFloat(5);
        float destinationX = ini.GetFloat(4);
        Destination = new Vector(destinationX, destinationY, destinationZ);
        Radius = (float)ini.GetInt(7);
        if (!ini.IsEmpty(8))
        {
            Lead = ini.GetBool(8);
        }
        if (!ini.IsEmpty(9))
        {
            if (string.Equals(ini.GetString(9), "NORMAL", StringComparison.OrdinalIgnoreCase))
            {
                Priority = ShipAi.DirectivePriority.MayFight;
            }
            else if (string.Equals(ini.GetString(9), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
            {
                Priority = ShipAi.DirectivePriority.HoldFire;
            }
        }
    }
}
