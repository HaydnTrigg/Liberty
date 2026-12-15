using Liberty.Game.Server;

using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class DirectiveInfo
{
    public DirectiveInfo()
    {
        Kind = DirectiveInfoKind.None;
        FireWeapons = ShipAi.DirectivePriority.HoldFire;
        Behavior = BehaviorType.None;
    }

    public DirectiveInfoKind Kind;
    public ShipAi.DirectivePriority FireWeapons;
    public BehaviorType Behavior;

    public void CopyFrom(DirectiveInfo other)
    {
        Kind = other.Kind;
        FireWeapons = other.FireWeapons;
        Behavior = other.Behavior;
    }
}
