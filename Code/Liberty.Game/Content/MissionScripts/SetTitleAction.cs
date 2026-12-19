using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetTitleAction : TriggerAction
{
    public StringId Text;

    public SetTitleAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Text = (StringId)ini.GetInt(0);
    }

    public override void Execute()
    {
        Mission.MissionTitle.Clear();
        Mission.MissionTitle.BeginMadLib(Text);
        Mission.UpdateObjectives();
    }
}
