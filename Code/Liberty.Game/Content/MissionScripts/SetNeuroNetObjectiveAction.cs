using System;

namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetObjectiveAction : TriggerAction
{
    public IdString Objective = new();

    public int State;

    public SetNeuroNetObjectiveAction(MissionBase? mission) : base(mission)
    {
        Objective = new("");
        State = 0x3A;
    }

    public override void Read(IniFileReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetValueString(0));
        if (!ini.IsValueEmpty(1))
        {
            string? kind = ini.GetValueString(1);
            if (string.Equals(kind, "HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                State = 0x12A;
            }
            else if (string.Equals(kind, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
            {
                State = 0x11A;
            }
            else if (string.Equals(kind, "OBJECTIVE_HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                State = 0x13A;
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
