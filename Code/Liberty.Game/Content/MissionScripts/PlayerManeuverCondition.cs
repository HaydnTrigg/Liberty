using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerManeuverCondition : TriggerCondition
{
    public PlayerManeuverCondition(MissionBase mission) : base(mission)
    {
        Target = "";
        Inverse = false;
        TargetId = ObjectId.None;
    }

    public BehaviorType Maneuver;

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Inverse;

    public ObjectId TargetId;

    public override void Read(IniFileReader ini)
    {
        Maneuver = BehaviorTypes.GetBehaviorId(ini.GetValueString(0));

        if (!ini.IsValueEmpty(1))
        {
            Target = ini.GetValueString(1);
            if (Target.IndexOf("inverse", global::System.StringComparison.Ordinal) >= 0)
            {
                Inverse = true;
            }
        }
    }

    public override void Activate()
    {
        if (Target.Length != 0)
        {
            TargetId = Mission.FindShipId(Target);
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        bool result = false;

        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            ObjectId ship = Mission.RequiredOwnerPlayer.GetShipId();
            BehaviorType behavior = ShipAi.GetBehaviorId(ship);
            ObjectId targeted = ObjectId.None;

            SpaceObjects.GetTarget(ship, ref targeted);
            if (behavior == Maneuver)
            {
                if (behavior == BehaviorType.Formation)
                {
                    PlayerShip? player = Mission.RequiredOwnerPlayer.Ship;
                    NpcShip? targetShip = Mission.FindShip(targeted);

                    if (targetShip != null && player != null && targetShip.Leader == player.Leader)
                    {
                        result = true;
                    }
                }
                else if (TargetId == ObjectId.None || targeted == TargetId)
                {
                    result = true;
                }
            }
        }

        return Inverse ? !result : result;
    }
}
