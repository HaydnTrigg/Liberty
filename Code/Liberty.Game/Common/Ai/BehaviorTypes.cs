using System;

namespace Liberty.Game.Common.Ai;

public static class BehaviorTypes
{
    public static int GetBehaviorId(string? name)
    {
        for (int behaviorId = 0; behaviorId < s_factories.Length; behaviorId++)
        {
            if (string.Equals(s_factories[behaviorId].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return behaviorId;
            }
        }
        return -1;
    }

    public const int None = -1;

    public const int Null = 0;

    public const int Buzz = 1;

    public const int Goto = 2;

    public const int Trail = 3;

    public const int Flee = 4;

    public const int Evade = 5;

    public const int Idle = 6;

    public const int Dock = 7;

    public const int Launch = 8;

    public const int InstantTradeLane = 9;

    public const int Formation = 10;

    public const int LargeShip = 11;

    public const int Cruise = 12;

    public const int Strafe = 13;

    public const int Guide = 14;

    public const int Face = 15;

    public const int Loot = 16;

    public const int Follow = 17;

    public const int DrasticEvade = 18;

    public const int FreeFlight = 19;

    public const int Delay = 20;

    public const int Count = 21;

    internal static readonly (string Name, Func<Behavior> Make)[] s_factories =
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

    public static Behavior CreateBehavior(int behaviorId)
    {
        return BehaviorTypes.s_factories[behaviorId].Make();
    }
}
