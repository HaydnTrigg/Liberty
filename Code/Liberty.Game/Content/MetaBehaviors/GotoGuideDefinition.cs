using System;
using System.Collections.Generic;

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
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        Destination = new Vector(0.0f, 0.0f, 0.0f);
        Radius = 0;
        Lead = true;
    }

    public override void Read(IniFileReader ini)
    {
        Target = ini.GetValueString(0);
        float offsetZ = ini.GetValueFloat(3);
        float offsetY = ini.GetValueFloat(2);
        float offsetX = ini.GetValueFloat(1);
        Offset = new Vector(offsetX, offsetY, offsetZ);
        float destinationZ = ini.GetValueFloat(6);
        float destinationY = ini.GetValueFloat(5);
        float destinationX = ini.GetValueFloat(4);
        Destination = new Vector(destinationX, destinationY, destinationZ);
        Radius = (float)ini.GetValueInt(7);
        if (!ini.IsValueEmpty(8))
        {
            Lead = ini.GetValueBool(8);
        }
        if (!ini.IsValueEmpty(9))
        {
            if (string.Equals(ini.GetValueString(9), "NORMAL", StringComparison.OrdinalIgnoreCase))
            {
                Priority = ShipAi.DirectivePriority.MayFight;
            }
            else if (string.Equals(ini.GetValueString(9), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
            {
                Priority = ShipAi.DirectivePriority.HoldFire;
            }
        }
    }
}
