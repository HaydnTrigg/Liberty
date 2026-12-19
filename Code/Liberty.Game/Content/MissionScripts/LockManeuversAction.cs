using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LockManeuversAction : TriggerAction
{
    public bool Lock;

    public LockManeuversAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Lock = ini.GetBool(0);
    }

    public override void Execute()
    {
        ShipAi.LockManeuvers(Mission.RequiredOwnerPlayer.GetShipId(), Lock);
    }
}
