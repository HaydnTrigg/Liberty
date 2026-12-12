namespace Liberty.Game.Content.MissionScripts;

public class SetVibeAction : TriggerAction
{
    public string FirstObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string SecondObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Min;

    public float Max;

    public SetVibeAction(MissionBase? mission) : base(mission)
    {
        FirstObject = "";
        SecondObject = "";
        Min = 0.0f;
        Max = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        FirstObject = ini.GetValueString(0);
        SecondObject = ini.GetValueString(1);

        Min = TriggerAction.ReadReputationValue(ini, 2, Mission);
        Max = Min;
        if (!ini.IsValueEmpty(3))
        {
            Max = TriggerAction.ReadReputationValue(ini, 3, Mission);
        }
    }

    public override void Execute()
    {
        uint firstObjectId = Mission!.FindObjectId(FirstObject);
        uint secondObjectId = Mission.FindObjectId(SecondObject);

        if (!NicknameId.IsNull(firstObjectId) && !NicknameId.IsNull(secondObjectId))
        {
            Mission.SetVibe(firstObjectId, secondObjectId, Min, Max);
        }
    }
}
