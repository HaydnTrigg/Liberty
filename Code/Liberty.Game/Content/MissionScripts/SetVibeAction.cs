using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetVibeAction : TriggerAction
{
    public string FirstObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string SecondObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Min;

    public float Max;

    public SetVibeAction(MissionBase mission) : base(mission)
    {
        FirstObject = "";
        SecondObject = "";
        Min = 0.0f;
        Max = 0.0f;
    }

    public override void Read(IniReader ini)
    {
        FirstObject = ini.GetString(0);
        SecondObject = ini.GetString(1);

        Min = TriggerAction.ReadReputationValue(ini, 2, Mission);
        Max = Min;
        if (!ini.IsEmpty(3))
        {
            Max = TriggerAction.ReadReputationValue(ini, 3, Mission);
        }
    }

    public override void Execute()
    {
        ObjectId firstObjectId = Mission.FindObjectId(FirstObject);
        ObjectId secondObjectId = Mission.FindObjectId(SecondObject);

        if (firstObjectId.IsValid && secondObjectId.IsValid)
        {
            Mission.SetVibe(firstObjectId, secondObjectId, Min, Max);
        }
    }
}
