using System;
using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetString(0));

        string value = ini.GetString(1);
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
