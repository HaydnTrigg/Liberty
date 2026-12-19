using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetHiddenAction : TriggerAction
{
    public bool Show;

    public IdString Objective = new();

    public SetNeuroNetHiddenAction(MissionBase mission) : base(mission)
    {
        Objective = new("");
    }

    public override void Read(IniReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetString(0));
        Show = !ini.GetBool(1);
    }

    public override void Execute()
    {
        if (Objective.Id == NicknameId.Create("all"))
        {
            Mission.HideObjectives();
            return;
        }

        Mission.NavPath.Reset();
        Mission.ShowObjective(Objective, Show);
    }
}
