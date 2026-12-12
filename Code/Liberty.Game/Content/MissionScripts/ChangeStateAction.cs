namespace Liberty.Game.Content.MissionScripts;

public class ChangeStateAction : TriggerAction
{
    public int State;

    public int Text;

    public ChangeStateAction(MissionBase? mission) : base(mission)
    {
        State = -1;
        Text = 1;
    }

    public override void Read(IniFileReader ini)
    {
        State = Mission.ParseState(ini.GetValueString(0));
        if (!ini.IsValueEmpty(1))
        {
            Text = ini.GetValueInt(1);
        }
    }

    public override void Execute()
    {
        Mission.SetResult(State, Text);
    }
}
