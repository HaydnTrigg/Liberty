using System;

namespace Liberty.Game.Content.MissionScripts;

public class TradelaneExitedCondition : TriggerCondition
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ring { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherRing { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint ShipId;

    public uint OtherRingId;

    public uint RingId;

    public TradelaneExitedCondition(MissionBase? mission) : base(mission)
    {
        Ship = "";
        Ring = "";
        ShipId = 0;
        OtherRingId = 0;
        RingId = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        Ring = ini.GetValueString(1);
        if (!string.Equals(Ring, "ANY", StringComparison.OrdinalIgnoreCase))
        {
            RingId = GameApi.GetNicknameId(Ring);
        }

        if (!ini.IsValueEmpty(2))
        {
            OtherRing = ini.GetValueString(2);
            OtherRingId = GameApi.GetNicknameId(OtherRing);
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

        TradelaneMessage lane = (TradelaneMessage)data;

        ShipId = Mission.FindShipId(Ship);
        return !NicknameId.IsNull(ShipId) && lane.Ship == ShipId && TriggerCondition.Matches(lane.SecondRing, RingId) &&
            TriggerCondition.Matches(lane.FirstRing, OtherRingId);
    }
}
