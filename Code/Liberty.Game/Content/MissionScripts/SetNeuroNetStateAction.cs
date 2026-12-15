using System;

namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetStateAction : TriggerAction
{
    public IdString Objective = new();

    public ObjectiveState State;

    public SetNeuroNetStateAction(MissionBase mission) : base(mission)
    {
        Objective = new("");
        State = new() { Kind = ObjectiveKind.Inactive };
    }

    public override void Read(IniFileReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetValueString(0));

        string value = ini.GetValueString(1);
        if (string.Equals("ACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = new() { Kind = ObjectiveKind.Active };
        }
        else if (string.Equals("INACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = new() { Kind = ObjectiveKind.Inactive };
        }
        else if (string.Equals("COMPLETE", value, StringComparison.OrdinalIgnoreCase))
        {
            State = new() { Kind = ObjectiveKind.Done };
        }
        else if (string.Equals("FAILED", value, StringComparison.OrdinalIgnoreCase))
        {
            State = new() { Kind = ObjectiveKind.Failed };
        }
    }

    public override void Execute()
    {
        Mission.SetObjectiveState(Objective, State);
    }
}
