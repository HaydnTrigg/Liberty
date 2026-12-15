using Liberty.Game.Common.Ai;

namespace Liberty.Game.Content.MissionScripts;

public class EnableManeuverAction : TriggerAction
{
    public BehaviorType Maneuver;

    public bool Enable;

    public EnableManeuverAction(MissionBase mission) : base(mission)
    {
        Maneuver = BehaviorType.None;
        Enable = true;
    }

    public override void Read(IniFileReader ini)
    {
        Maneuver = BehaviorTypes.GetBehaviorId(ini.GetValueString(0));
        Enable = ini.GetValueBool(1);
    }

    public override void Execute()
    {
        ShipAi.EnableManeuver(Mission.RequiredOwnerPlayer.GetShipId(), Maneuver, Enable);
    }
}
