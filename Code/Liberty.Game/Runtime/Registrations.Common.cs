
namespace Liberty.Game.Runtime;

public static partial class Registrations
{
    public static void RunCommon()
    {
        Common_Ai_BehaviorFactory_112();
        Common_Ai_BehaviorFactory_113();
        Common_Ai_BehaviorFactory_114();
        Common_Ai_BehaviorFactory_115();
        Common_Ai_BehaviorFactory_116();
        Common_Ai_BehaviorFactory_117();
        Common_Ai_BehaviorFactory_118();
        Common_Ai_BehaviorFactory_119();
        Common_Ai_BehaviorFactory_120();
        Common_Ai_BehaviorFactory_121();
        Common_Ai_BehaviorFactory_122();
        Common_Ai_BehaviorFactory_123();
        Common_Ai_BehaviorFactory_124();
        Common_Ai_BehaviorFactory_125();
        Common_Ai_BehaviorFactory_126();
        Common_Ai_BehaviorFactory_127();
        Common_Ai_BehaviorFactory_128();
        Common_Ai_BehaviorFactory_129();
        Common_Ai_BehaviorFactory_130();
        Common_Ai_BehaviorFactory_131();
        Common_Ai_BehaviorFactory_132();
        Common_StateMachine_33();
        Common_StateMachine_34();
    }

    private static void Common_Ai_BehaviorFactory_112()
    {
        BehaviorFactory_cpp.null_factory = new IBehaviorFactory<NullBehavior>(BEHAVIOR_NULL, "NULL", type => new NullBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_113()
    {
        BehaviorFactory_cpp.buzz_factory = new IBehaviorFactory<BuzzBehavior>(BEHAVIOR_BUZZ, "Buzz", type => new BuzzBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_114()
    {
        BehaviorFactory_cpp.goto_factory = new IBehaviorFactory<GotoBehavior>(BEHAVIOR_GOTO, "Goto", type => new GotoBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_115()
    {
        BehaviorFactory_cpp.trail_factory = new IBehaviorFactory<TrailBehavior>(BEHAVIOR_TRAIL, "Trail", type => new TrailBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_116()
    {
        BehaviorFactory_cpp.flee_factory = new IBehaviorFactory<FleeBehavior>(BEHAVIOR_FLEE, "Flee", type => new FleeBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_117()
    {
        BehaviorFactory_cpp.evade_factory = new IBehaviorFactory<EvadeBehavior>(BEHAVIOR_EVADE, "Evade", type => new EvadeBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_118()
    {
        BehaviorFactory_cpp.idle_factory = new IBehaviorFactory<IdleBehavior>(BEHAVIOR_IDLE, "Idle", type => new IdleBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_119()
    {
        BehaviorFactory_cpp.dock_factory = new IBehaviorFactory<DockBehavior>(BEHAVIOR_DOCK, "Dock", type => new DockBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_120()
    {
        BehaviorFactory_cpp.launch_factory = new IBehaviorFactory<LaunchBehavior>(BEHAVIOR_LAUNCH, "Launch", type => new LaunchBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_121()
    {
        BehaviorFactory_cpp.instant_trade_lane_factory = new IBehaviorFactory<InstantTradeLaneBehavior>(BEHAVIOR_INSTANT_TRADE_LANE, "InstantTradeLane", type => new InstantTradeLaneBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_122()
    {
        BehaviorFactory_cpp.formation_factory = new IBehaviorFactory<FormationBehavior>(BEHAVIOR_FORMATION, "Formation", type => new FormationBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_123()
    {
        BehaviorFactory_cpp.large_ship_factory = new IBehaviorFactory<LargeShipBehavior>(BEHAVIOR_LARGE_SHIP, "Large Ship (move)", type => new LargeShipBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_124()
    {
        BehaviorFactory_cpp.cruise_factory = new IBehaviorFactory<CruiseBehavior>(BEHAVIOR_CRUISE, "Cruise", type => new CruiseBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_125()
    {
        BehaviorFactory_cpp.strafe_factory = new IBehaviorFactory<StrafeBehavior>(BEHAVIOR_STRAFE, "Strafe", type => new StrafeBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_126()
    {
        BehaviorFactory_cpp.guide_factory = new IBehaviorFactory<Liberty.Game.Common.GuideBehavior>(BEHAVIOR_GUIDE, "Guide", type => new Liberty.Game.Common.GuideBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_127()
    {
        BehaviorFactory_cpp.face_factory = new IBehaviorFactory<FaceBehavior>(BEHAVIOR_FACE, "Face", type => new FaceBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_128()
    {
        BehaviorFactory_cpp.loot_factory = new IBehaviorFactory<LootBehavior>(BEHAVIOR_LOOT, "Loot", type => new LootBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_129()
    {
        BehaviorFactory_cpp.follow_factory = new IBehaviorFactory<FollowBehavior>(BEHAVIOR_FOLLOW, "Follow", type => new FollowBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_130()
    {
        BehaviorFactory_cpp.drastic_evade_factory = new IBehaviorFactory<DrasticEvadeBehavior>(BEHAVIOR_DRASTIC_EVADE, "DrasticEvade", type => new DrasticEvadeBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_131()
    {
        BehaviorFactory_cpp.free_flight_factory = new IBehaviorFactory<FreeFlightBehavior>(BEHAVIOR_FREE_FLIGHT, "FreeFlight", type => new FreeFlightBehavior(type));
    }

    private static void Common_Ai_BehaviorFactory_132()
    {
        BehaviorFactory_cpp.delay_factory = new IBehaviorFactory<DelayBehavior>(BEHAVIOR_DELAY, "Delay", type => new DelayBehavior(type));
    }

    private static void Common_StateMachine_33()
    {
        Liberty.Game.Common.Globals.SMM_CHANGE_STATE = StateMachineMessage.GenerateUniqueMessageType();
    }

    private static void Common_StateMachine_34()
    {
        Liberty.Game.Common.Globals.SMM_TIMEOUT = StateMachineMessage.GenerateUniqueMessageType();
    }
}
