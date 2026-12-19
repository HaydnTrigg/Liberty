using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        State = Mission.ParseState(ini.GetString(0));
        if (!ini.IsEmpty(1))
        {
            Text = (StringId)ini.GetInt(1);
        }
    }

    public override void Execute()
    {
        Mission.SetResult(State, Text);
    }
}
