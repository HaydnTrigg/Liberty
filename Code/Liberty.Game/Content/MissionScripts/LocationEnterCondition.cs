namespace Liberty.Game.Content.MissionScripts;

public class LocationEnterCondition : TriggerCondition
{
    public LocationEnterCondition(MissionBase mission) : base(mission)
    {
        Location = RoomId.None;
        Base = BaseId.None;
    }

    public RoomId Location;

    public BaseId Base;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadRoom(ini, ref Base, ref Location);
    }

    public override bool Test(ControllerMessage? message)
    {
        return TriggerCondition.IsInRoom(Mission, message, Base, Location);
    }
}
