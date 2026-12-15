namespace Liberty.Game.Content.MissionScripts;

public class LockManeuversAction : TriggerAction
{
    public bool Lock;

    public LockManeuversAction(MissionBase mission) : base(mission)
    {
        Lock = false;
    }

    public override void Read(IniFileReader ini)
    {
        Lock = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        ShipAi.LockManeuvers(Mission.RequiredOwnerPlayer.GetShipId(), Lock);
    }
}
