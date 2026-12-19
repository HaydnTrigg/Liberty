namespace Liberty.Game.Content.MissionScripts;

public class SetTitleAction : TriggerAction
{
    public StringId Text;

    public SetTitleAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Text = (StringId)ini.GetValueInt(0);
    }

    public override void Execute()
    {
        Mission.MissionTitle.Clear();
        Mission.MissionTitle.BeginMadLib(Text);
        Mission.UpdateObjectives();
    }
}
