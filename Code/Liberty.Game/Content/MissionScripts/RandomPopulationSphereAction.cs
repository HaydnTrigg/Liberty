using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RandomPopulationSphereAction : TriggerAction
{
    public Vector Center;

    public float Radius;

    public bool Enabled;

    public RandomPopulationSphereAction(MissionBase mission) : base(mission)
    {
        Enabled = true;
    }

    public override void Read(IniReader ini)
    {
        Center.X = ini.GetFloat(0);
        Center.Y = ini.GetFloat(1);
        Center.Z = ini.GetFloat(2);
        Radius = ini.GetFloat(3);

        string value = ini.GetString(4);
        if (string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
        {
            Enabled = true;
        }
        else if (string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
        {
            Enabled = false;
        }
    }

    public override void Execute()
    {
        if (Enabled)
        {
            SpacePop.RemoveEncounterZone(SystemId.None, Center, Radius);
        }
        else
        {
            SpacePop.AddEncounterZone(SystemId.None, Center, Radius);
        }
    }
}
