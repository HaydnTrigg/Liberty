namespace Liberty.Game.Content.MissionScripts;

public class LaunchCompleteCondition : TriggerCondition
{
    public LaunchCompleteCondition(MissionBase? mission) : base(mission)
    {
        BaseId = 0;
        ShipId = 0;
    }

    public string Base { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint BaseId;

    public uint ShipId;

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        if (!ini.IsValueEmpty(1))
        {
            Base = ini.GetValueString(1);
            BaseId = GameApi.GetNicknameId(Base);
        }
    }

    public override void Activate()
    {
        ShipId = Mission.FindShipId(Ship);
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        ShipEventMessage launch = (ShipEventMessage)data;

        if (NicknameId.IsNull(ShipId))
        {
            ShipId = Mission.FindShipId(Ship);
        }

        return !NicknameId.IsNull(ShipId) && launch.Ship == ShipId && TriggerCondition.Matches(launch.Parameter, BaseId);
    }
}
