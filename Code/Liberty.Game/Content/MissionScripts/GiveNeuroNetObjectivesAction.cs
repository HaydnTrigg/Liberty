namespace Liberty.Game.Content.MissionScripts;

public class GiveNeuroNetObjectivesAction : TriggerAction
{
    public override void Read(IniFileReader ini)
    {
    }

    public GiveNeuroNetObjectivesAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Execute()
    {
        Mission.UpdateObjectives();
    }
}
