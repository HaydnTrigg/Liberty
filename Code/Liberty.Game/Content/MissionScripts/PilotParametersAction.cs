using System;
using System.Collections.Immutable;

namespace Liberty.Game.Content.MissionScripts;

public class PilotParametersAction : TriggerAction
{
    public int Mode;

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public PilotParametersAction(MissionBase? mission) : base(mission)
    {
        Mode = 1;
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);

        string? value = ini.GetValueString(1);
        foreach (PilotParameterName entry in s_pilotParameterNames)
        {
            if (string.Equals(value, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                Mode = entry.Mode;
                break;
            }
        }
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc != null)
        {
            Mission.SetPilotParameters(npc, Mode);
        }
    }

    internal static readonly ImmutableArray<PilotParameterName> s_pilotParameterNames =
    [
        new() { Name = "no_flee", Mode = 0 },
        new() { Name = "normal_flee", Mode = 1 },
    ];
}
