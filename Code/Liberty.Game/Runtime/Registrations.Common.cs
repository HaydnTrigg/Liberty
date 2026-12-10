
namespace Liberty.Game.Runtime;

public static partial class Registrations
{
    public static void RunCommon()
    {
        RegisterNullFactory();
        RegisterBuzzFactory();
        RegisterGotoFactory();
        RegisterTrailFactory();
        RegisterFleeFactory();
        RegisterEvadeFactory();
        RegisterIdleFactory();
        RegisterDockFactory();
        RegisterLaunchFactory();
        RegisterInstantTradeLaneFactory();
        RegisterFormationFactory();
        RegisterLargeShipFactory();
        RegisterCruiseFactory();
        RegisterStrafeFactory();
        RegisterGuideFactory();
        RegisterFaceFactory();
        RegisterLootFactory();
        RegisterFollowFactory();
        RegisterDrasticEvadeFactory();
        RegisterFreeFlightFactory();
        RegisterDelayFactory();
        MakeSmmChangeState();
        MakeSmmTimeout();
    }

    private static void RegisterNullFactory()
    {
        new IBehaviorFactory<NullBehavior>(BEHAVIOR_NULL, "NULL", type => new NullBehavior());
    }

    private static void RegisterBuzzFactory()
    {
        new IBehaviorFactory<BuzzBehavior>(BEHAVIOR_BUZZ, "Buzz", type => new BuzzBehavior());
    }

    private static void RegisterGotoFactory()
    {
        new IBehaviorFactory<GotoBehavior>(BEHAVIOR_GOTO, "Goto", type => new GotoBehavior());
    }

    private static void RegisterTrailFactory()
    {
        new IBehaviorFactory<TrailBehavior>(BEHAVIOR_TRAIL, "Trail", type => new TrailBehavior());
    }

    private static void RegisterFleeFactory()
    {
        new IBehaviorFactory<FleeBehavior>(BEHAVIOR_FLEE, "Flee", type => new FleeBehavior());
    }

    private static void RegisterEvadeFactory()
    {
        new IBehaviorFactory<EvadeBehavior>(BEHAVIOR_EVADE, "Evade", type => new EvadeBehavior());
    }

    private static void RegisterIdleFactory()
    {
        new IBehaviorFactory<IdleBehavior>(BEHAVIOR_IDLE, "Idle", type => new IdleBehavior());
    }

    private static void RegisterDockFactory()
    {
        new IBehaviorFactory<DockBehavior>(BEHAVIOR_DOCK, "Dock", type => new DockBehavior());
    }

    private static void RegisterLaunchFactory()
    {
        new IBehaviorFactory<LaunchBehavior>(BEHAVIOR_LAUNCH, "Launch", type => new LaunchBehavior());
    }

    private static void RegisterInstantTradeLaneFactory()
    {
        new IBehaviorFactory<InstantTradeLaneBehavior>(BEHAVIOR_INSTANT_TRADE_LANE, "InstantTradeLane", type => new InstantTradeLaneBehavior());
    }

    private static void RegisterFormationFactory()
    {
        new IBehaviorFactory<FormationBehavior>(BEHAVIOR_FORMATION, "Formation", type => new FormationBehavior());
    }

    private static void RegisterLargeShipFactory()
    {
        new IBehaviorFactory<LargeShipBehavior>(BEHAVIOR_LARGE_SHIP, "Large Ship (move)", type => new LargeShipBehavior());
    }

    private static void RegisterCruiseFactory()
    {
        new IBehaviorFactory<CruiseBehavior>(BEHAVIOR_CRUISE, "Cruise", type => new CruiseBehavior());
    }

    private static void RegisterStrafeFactory()
    {
        new IBehaviorFactory<StrafeBehavior>(BEHAVIOR_STRAFE, "Strafe", type => new StrafeBehavior());
    }

    private static void RegisterGuideFactory()
    {
        new IBehaviorFactory<Liberty.Game.Common.GuideBehavior>(BEHAVIOR_GUIDE, "Guide", type => new Liberty.Game.Common.GuideBehavior());
    }

    private static void RegisterFaceFactory()
    {
        new IBehaviorFactory<FaceBehavior>(BEHAVIOR_FACE, "Face", type => new FaceBehavior());
    }

    private static void RegisterLootFactory()
    {
        new IBehaviorFactory<LootBehavior>(BEHAVIOR_LOOT, "Loot", type => new LootBehavior());
    }

    private static void RegisterFollowFactory()
    {
        new IBehaviorFactory<FollowBehavior>(BEHAVIOR_FOLLOW, "Follow", type => new FollowBehavior());
    }

    private static void RegisterDrasticEvadeFactory()
    {
        new IBehaviorFactory<DrasticEvadeBehavior>(BEHAVIOR_DRASTIC_EVADE, "DrasticEvade", type => new DrasticEvadeBehavior());
    }

    private static void RegisterFreeFlightFactory()
    {
        new IBehaviorFactory<FreeFlightBehavior>(BEHAVIOR_FREE_FLIGHT, "FreeFlight", type => new FreeFlightBehavior());
    }

    private static void RegisterDelayFactory()
    {
        new IBehaviorFactory<DelayBehavior>(BEHAVIOR_DELAY, "Delay", type => new DelayBehavior());
    }

    private static void MakeSmmChangeState()
    {
        StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void MakeSmmTimeout()
    {
        Liberty.Game.Common.Globals.SMM_TIMEOUT = StateMachineMessage.GenerateUniqueMessageType();
    }
}
