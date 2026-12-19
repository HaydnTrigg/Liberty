using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LocationExitCondition : TriggerCondition
{
    public LocationExitCondition(MissionBase mission) : base(mission)
    {
    }

    public RoomId Location;

    public BaseId Base;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadRoom(ini, ref Base, ref Location);
    }

    public override bool Test(ControllerMessage? message)
    {
        return TriggerCondition.IsInRoom(Mission, message, Base, Location);
    }
}
