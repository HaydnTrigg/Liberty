using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class TradelaneExitedCondition : TriggerCondition
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ring { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherRing { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ShipId;

    public ObjectId OtherRingId;

    public ObjectId RingId;

    public TradelaneExitedCondition(MissionBase mission) : base(mission)
    {
        Ship = "";
        Ring = "";
        ShipId = ObjectId.None;
        OtherRingId = ObjectId.None;
        RingId = ObjectId.None;
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        Ring = ini.GetString(1);
        if (!string.Equals(Ring, "ANY", StringComparison.OrdinalIgnoreCase))
        {
            RingId = ObjectId.FromNickname(Ring);
        }

        if (!ini.IsEmpty(2))
        {
            OtherRing = ini.GetString(2);
            OtherRingId = ObjectId.FromNickname(OtherRing);
        }
    }

    public override void Activate()
    {
        ShipId = Mission.FindShipId(Ship);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not TradelaneLeaveMessage lane)
        {
            return false;
        }

        ShipId = Mission.FindShipId(Ship);
        return ShipId.IsValid && lane.Ship == ShipId && TriggerCondition.Matches(lane.SecondRing, RingId) &&
            TriggerCondition.Matches(lane.FirstRing, OtherRingId);
    }
}
