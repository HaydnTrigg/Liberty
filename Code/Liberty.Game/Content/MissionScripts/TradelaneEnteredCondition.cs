using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class TradelaneEnteredCondition : TriggerCondition
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Ring { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherRing { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ShipId;

    public ObjectId RingId;

    public ObjectId OtherRingId;

    public TradelaneEnteredCondition(MissionBase mission) : base(mission)
    {
        Ship = "";
        Ring = "";
        OtherRing = "";
        ShipId = ObjectId.None;
        RingId = ObjectId.None;
        OtherRingId = ObjectId.None;
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        Ring = ini.GetString(1);
        OtherRing = ini.GetString(2);
        RingId = ObjectId.FromNickname(Ring);
        OtherRingId = ObjectId.FromNickname(OtherRing);
    }

    public override void Activate()
    {
        ShipId = Mission.FindShipId(Ship);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not TradelaneEnterMessage lane)
        {
            return false;
        }

        ShipId = Mission.FindShipId(Ship);
        return ShipId.IsValid && lane.Ship == ShipId && lane.FirstRing == RingId && lane.SecondRing == OtherRingId;
    }
}
