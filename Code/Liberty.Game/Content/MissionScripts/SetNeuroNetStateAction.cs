using System;

namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetStateAction : TriggerAction
{
    public IdString Objective = new();

    public int State;

    public SetNeuroNetStateAction(MissionBase? mission) : base(mission)
    {
        Objective = new("");
        State = 4;
    }

    public override void Read(IniFileReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetValueString(0));

        string? value = ini.GetValueString(1);
        if (string.Equals("ACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = 1;
        }
        else if (string.Equals("INACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = 4;
        }
        else if (string.Equals("COMPLETE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = 3;
        }
        else if (string.Equals("FAILED", value, StringComparison.OrdinalIgnoreCase))
        {
            State = 2;
        }
    }

    public override void Execute()
    {
        Mission.SetObjectiveState(Objective, State);
    }
}
