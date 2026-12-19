using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class GiveNeuroNetObjectivesAction : TriggerAction
{
    public override void Read(IniReader ini)
    {
    }

    public GiveNeuroNetObjectivesAction(MissionBase mission) : base(mission)
    {
    }

    public override void Execute()
    {
        Mission.UpdateObjectives();
    }
}
