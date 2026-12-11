using System;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.BehaviorFactory_cpp;

public partial class NullBehavior : Behavior
{
    public NullBehavior() : base()
    {
    }

    public override bool init(IObjRW? ship, IBehaviorManager? manager, PilotState? pilotState)
    {
        return true;
    }

    public override void activate()
    {
    }

    public override void deactivate()
    {
    }

    public override int evaluate()
    {
        return 1;
    }

    public override int update()
    {
        return 2;
    }
}

public static partial class BehaviorTypes
{
    public static int get_behavior_id(string? name)
    {
        for (int i = 0; i < factories.Length; i++)
        {
            if (string.Equals(factories[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }
}

public static partial class Globals
{
    public static Behavior CREATE_BEHAVIOR(int id)
    {
        return factories[id].Make();
    }
}

internal static partial class BehaviorFactory_cpp
{
    internal static readonly (string Name, Func<Behavior> Make)[] factories =
    [
        ("NULL", () => new NullBehavior()),
        ("Buzz", () => new BuzzBehavior()),
        ("Goto", () => new GotoBehavior()),
        ("Trail", () => new TrailBehavior()),
        ("Flee", () => new FleeBehavior()),
        ("Evade", () => new EvadeBehavior()),
        ("Idle", () => new IdleBehavior()),
        ("Dock", () => new DockBehavior()),
        ("Launch", () => new LaunchBehavior()),
        ("InstantTradeLane", () => new InstantTradeLaneBehavior()),
        ("Formation", () => new FormationBehavior()),
        ("Large Ship (move)", () => new LargeShipBehavior()),
        ("Cruise", () => new CruiseBehavior()),
        ("Strafe", () => new StrafeBehavior()),
        ("Guide", () => new GuideBehavior()),
        ("Face", () => new FaceBehavior()),
        ("Loot", () => new LootBehavior()),
        ("Follow", () => new FollowBehavior()),
        ("DrasticEvade", () => new DrasticEvadeBehavior()),
        ("FreeFlight", () => new FreeFlightBehavior()),
        ("Delay", () => new DelayBehavior()),
    ];
}
