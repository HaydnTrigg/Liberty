using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetObjectiveAction : TriggerAction
{
    public IdString Objective = new();

    public ObjectiveState State;

    public SetNeuroNetObjectiveAction(MissionBase mission) : base(mission)
    {
        Objective = new("");
        State = new() { Kind = ObjectiveKind.Step, Queued = true, Logged = true };
    }

    public override void Read(IniReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetString(0));
        if (!ini.IsEmpty(1))
        {
            string kind = ini.GetString(1);
            if (string.Equals(kind, "HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                State = new() { Kind = ObjectiveKind.Step, Logged = true, RepeatChanges = true };
            }
            else if (string.Equals(kind, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
            {
                State = new() { Kind = ObjectiveKind.Step, Queued = true, RepeatChanges = true };
            }
            else if (string.Equals(kind, "OBJECTIVE_HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                State = new() { Kind = ObjectiveKind.Step, Queued = true, Logged = true, RepeatChanges = true };
            }
        }
    }

    public override void Execute()
    {
        Mission.NavPath.Reset();
        Mission.HideObjectives();
        Mission.SetObjectiveState(Objective, State);
        Mission.ShowObjective(Objective, true);
        Mission.UpdateObjectives();
    }
}
