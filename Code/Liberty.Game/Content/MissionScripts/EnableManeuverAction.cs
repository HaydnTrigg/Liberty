using Liberty.Game.Common.Ai;

namespace Liberty.Game.Content.MissionScripts;

public class EnableManeuverAction : TriggerAction
{
    public int Maneuver;

    public bool Enable;

    public EnableManeuverAction(MissionBase? mission) : base(mission)
    {
        Maneuver = -1;
        Enable = true;
    }

    public override void Read(IniFileReader ini)
    {
        Maneuver = BehaviorTypes.GetBehaviorId(ini.GetValueString(0));
        Enable = ini.GetValueBool(1);
    }

    public override void Execute()
    {
        ShipAi.EnableManeuver(Mission.OwnerPlayer.GetShipId(), Maneuver, Enable);
    }
}
