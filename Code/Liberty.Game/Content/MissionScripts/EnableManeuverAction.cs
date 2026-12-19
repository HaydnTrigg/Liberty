using Liberty.Game.Common.Ai;
using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Maneuver = BehaviorTypes.GetBehaviorId(ini.GetString(0));
        Enable = ini.GetBool(1);
    }

    public override void Execute()
    {
        ShipAi.EnableManeuver(Mission.RequiredOwnerPlayer.GetShipId(), Maneuver, Enable);
    }
}
