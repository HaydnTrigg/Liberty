namespace Liberty.Game.Content.MissionScripts;

public class TradelaneEnteredCondition : TriggerCondition
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ring { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherRing { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint ShipId;

    public uint RingId;

    public uint OtherRingId;

    public TradelaneEnteredCondition(MissionBase? mission) : base(mission)
    {
        Ship = "";
        Ring = "";
        OtherRing = "";
        ShipId = 0;
        RingId = 0;
        OtherRingId = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        Ring = ini.GetValueString(1);
        OtherRing = ini.GetValueString(2);
        RingId = GameApi.GetNicknameId(Ring);
        OtherRingId = GameApi.GetNicknameId(OtherRing);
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

        TradelaneMessage lane = (TradelaneMessage)data;

        ShipId = Mission.FindShipId(Ship);
        return !NicknameId.IsNull(ShipId) && lane.Ship == ShipId && lane.FirstRing == RingId && lane.SecondRing == OtherRingId;
    }
}
