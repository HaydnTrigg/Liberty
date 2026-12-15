namespace Liberty.Game.Content.MissionScripts;

public class ChangeStateAction : TriggerAction
{
    public MissionState State;

    public StringId Text;

    public ChangeStateAction(MissionBase mission) : base(mission)
    {
        State = MissionState.Unknown;
        Text = MissionBase.DefaultResultText;
    }

    public override void Read(IniFileReader ini)
    {
        State = Mission.ParseState(ini.GetValueString(0));
        if (!ini.IsValueEmpty(1))
        {
            Text = (StringId)ini.GetValueInt(1);
        }
    }

    public override void Execute()
    {
        Mission.SetResult(State, Text);
    }
}
