using System;

namespace Liberty.Game.Common.Ai;

public static class BehaviorTypes
{
    public static BehaviorType GetBehaviorId(string? name)
    {
        for (int behaviorId = 0; behaviorId < s_factories.Length; behaviorId++)
        {
            if (string.Equals(s_factories[behaviorId].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return (BehaviorType)behaviorId;
            }
        }
        return BehaviorType.None;
    }

    public const int Count = 21;

    internal static readonly (string Name, Func<SpaceObject, BehaviorManager, PilotState, Behavior> Make)[] s_factories =
    [
        ("NULL", (owner, manager, pilot) => new NullBehavior(owner, manager, pilot)),
        ("Buzz", (owner, manager, pilot) => new BuzzBehavior(owner, manager, pilot)),
        ("Goto", (owner, manager, pilot) => new GotoBehavior(owner, manager, pilot)),
        ("Trail", (owner, manager, pilot) => new TrailBehavior(owner, manager, pilot)),
        ("Flee", (owner, manager, pilot) => new FleeBehavior(owner, manager, pilot)),
        ("Evade", (owner, manager, pilot) => new EvadeBehavior(owner, manager, pilot)),
        ("Idle", (owner, manager, pilot) => new IdleBehavior(owner, manager, pilot)),
        ("Dock", (owner, manager, pilot) => new DockBehavior(owner, manager, pilot)),
        ("Launch", (owner, manager, pilot) => new LaunchBehavior(owner, manager, pilot)),
        ("InstantTradeLane", (owner, manager, pilot) => new InstantTradeLaneBehavior(owner, manager, pilot)),
        ("Formation", (owner, manager, pilot) => new FormationBehavior(owner, manager, pilot)),
        ("Large Ship (move)", (owner, manager, pilot) => new LargeShipBehavior(owner, manager, pilot)),
        ("Cruise", (owner, manager, pilot) => new CruiseBehavior(owner, manager, pilot)),
        ("Strafe", (owner, manager, pilot) => new StrafeBehavior(owner, manager, pilot)),
        ("Guide", (owner, manager, pilot) => new GuideBehavior(owner, manager, pilot)),
        ("Face", (owner, manager, pilot) => new FaceBehavior(owner, manager, pilot)),
        ("Loot", (owner, manager, pilot) => new LootBehavior(owner, manager, pilot)),
        ("Follow", (owner, manager, pilot) => new FollowBehavior(owner, manager, pilot)),
        ("DrasticEvade", (owner, manager, pilot) => new DrasticEvadeBehavior(owner, manager, pilot)),
        ("FreeFlight", (owner, manager, pilot) => new FreeFlightBehavior(owner, manager, pilot)),
        ("Delay", (owner, manager, pilot) => new DelayBehavior(owner, manager, pilot)),
    ];

    public static Behavior CreateBehavior(BehaviorType behaviorId, SpaceObject owner, BehaviorManager manager, PilotState pilot)
    {
        return BehaviorTypes.s_factories[(int)behaviorId].Make(owner, manager, pilot);
    }
}
