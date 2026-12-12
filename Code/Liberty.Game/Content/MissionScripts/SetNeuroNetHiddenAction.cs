namespace Liberty.Game.Content.MissionScripts;

public class SetNeuroNetHiddenAction : TriggerAction
{
    public bool Show;

    public IdString Objective = new();

    public SetNeuroNetHiddenAction(MissionBase? mission) : base(mission)
    {
        Show = false;
        Objective = new("");
    }

    public override void Read(IniFileReader ini)
    {
        Objective.Id = NicknameId.Create(ini.GetValueString(0));
        Show = !ini.GetValueBool(1);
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
