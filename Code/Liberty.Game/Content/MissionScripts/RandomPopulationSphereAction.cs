using System;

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

    public override void Read(IniFileReader ini)
    {
        Center.X = ini.GetValueFloat(0);
        Center.Y = ini.GetValueFloat(1);
        Center.Z = ini.GetValueFloat(2);
        Radius = ini.GetValueFloat(3);

        string value = ini.GetValueString(4);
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
