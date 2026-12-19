using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PilotParametersAction : TriggerAction
{
    public bool Flees;

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public PilotParametersAction(MissionBase mission) : base(mission)
    {
        Flees = true;
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);

        Flees = !string.Equals(ini.GetString(1), "no_flee", StringComparison.OrdinalIgnoreCase);
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc != null)
        {
            Mission.SetPilotParameters(npc, Flees);
        }
    }
}
