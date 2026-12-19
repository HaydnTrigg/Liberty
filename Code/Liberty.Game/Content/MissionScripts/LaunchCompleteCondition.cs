using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LaunchCompleteCondition : TriggerCondition
{
    public LaunchCompleteCondition(MissionBase mission) : base(mission)
    {
    }

    public string From { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId FromId;

    public ObjectId ShipId;

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        if (!ini.IsEmpty(1))
        {
            From = ini.GetString(1);
            FromId = ObjectId.FromNickname(From);
        }
    }

    public override void Activate()
    {
        ShipId = Mission.FindShipId(Ship);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not LaunchCompleteMessage launch)
        {
            return false;
        }

        if (!ShipId.IsValid)
        {
            ShipId = Mission.FindShipId(Ship);
        }

        return ShipId.IsValid && launch.Ship == ShipId && TriggerCondition.Matches(launch.From, FromId);
    }
}
