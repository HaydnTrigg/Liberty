using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerManeuverCondition : TriggerCondition
{
    public PlayerManeuverCondition(MissionBase? mission) : base(mission)
    {
        Target = "";
        Inverse = false;
        TargetId = 0;
    }

    public int Maneuver;

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Inverse;

    public uint TargetId;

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

    public override bool Test(int @event, object? data)
    {
        bool result = false;

        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            uint ship = Mission.OwnerPlayer.GetShipId();
            int behavior = ShipAi.GetBehaviorId(ship);
            uint targeted = 0;

            SpaceObjects.GetTarget(ship, ref targeted);
            if (behavior == Maneuver)
            {
                if (behavior == BehaviorTypes.Formation)
                {
                    PlayerShip? player = Mission.OwnerPlayer.Ship;
                    NpcShip? targetShip = Mission.FindShip(targeted);

                    if (targetShip != null && player != null && targetShip.Leader == player.Leader)
                    {
                        result = true;
                    }
                }
                else if (TargetId == 0 || targeted == TargetId)
                {
                    result = true;
                }
            }
        }

        return Inverse ? !result : result;
    }
}
