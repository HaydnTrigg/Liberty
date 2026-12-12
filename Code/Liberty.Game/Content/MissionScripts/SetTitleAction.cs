namespace Liberty.Game.Content.MissionScripts;

public class SetTitleAction : TriggerAction
{
    public uint Text;

    public SetTitleAction(MissionBase? mission) : base(mission)
    {
        Text = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Text = (uint)ini.GetValueInt(0);
    }

    public override void Execute()
    {
        Mission.MissionTitle.Clear();
        Mission.MissionTitle.BeginMadLib(Text);
        Mission.UpdateObjectives();
    }
}
