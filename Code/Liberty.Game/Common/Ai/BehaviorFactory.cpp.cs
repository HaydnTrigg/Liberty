
namespace Liberty.Game.Common;
using static Liberty.Game.Common.BehaviorFactory_cpp;

public abstract partial class IBF_Virtual
{
    public abstract int get_id();

    public abstract Behavior? create();

    public abstract string? get_name();
}

public partial class BehaviorFactoryTable
{
    public int find(string? name)
    {
        for (int i = 0; i < count; i++)
        {
            if (CRuntime.StrICmp(factory[i].get_name(), name) == 0)
            {
                return i;
            }
        }
        return -1;
    }

    public int count;
    public IBF_Virtual?[] factory = new IBF_Virtual?[21];
}

public partial class IBehaviorFactory<T> : IBF_Virtual where T : Behavior
{
    public IBehaviorFactory(int id, string? name, global::System.Func<int, T> make)
    {
        this.id = id;
        this.name = name;
        this.make = make;
        factories.factory[id] = this;
        factories.count++;
    }

    public override int get_id()
    {
        return id;
    }

    public override Behavior? create()
    {
        return make(id);
    }

    public override string? get_name()
    {
        return name;
    }

    private int id;
    private string? name;
    private global::System.Func<int, T> make;
}

public partial class NullBehavior : Behavior
{
    public NullBehavior(int type) : base(type)
    {
    }

    public override bool init(IObjRW? arg0, IBehaviorManager? arg1, PilotState? arg2)
    {
        return true;
    }

    public override void activate()
    {
    }

    public override void deactivate()
    {
    }

    public override int evaluate(float arg0)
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
    public static string? get_behavior_name(int id)
    {
        if (id == -1)
        {
            return "BEHAVIOR_ID_NONE";
        }
        if (factories.factory[id] is IBF_Virtual factory)
        {
            return factory.get_name();
        }
        return null;
    }

    public static int get_behavior_id(string? name)
    {
        return factories.find(name);
    }
}

public static partial class Globals
{
    public static Behavior? CREATE_BEHAVIOR(int id)
    {
        if (factories.factory[id] is IBF_Virtual factory)
        {
            return factory.create();
        }
        return null;
    }
}

internal static partial class BehaviorFactory_cpp
{
    internal static BehaviorFactoryTable factories = new();
    internal static IBehaviorFactory<NullBehavior> null_factory;
    internal static IBehaviorFactory<BuzzBehavior> buzz_factory;
    internal static IBehaviorFactory<GotoBehavior> goto_factory;
    internal static IBehaviorFactory<TrailBehavior> trail_factory;
    internal static IBehaviorFactory<FleeBehavior> flee_factory;
    internal static IBehaviorFactory<EvadeBehavior> evade_factory;
    internal static IBehaviorFactory<IdleBehavior> idle_factory;
    internal static IBehaviorFactory<DockBehavior> dock_factory;
    internal static IBehaviorFactory<LaunchBehavior> launch_factory;
    internal static IBehaviorFactory<InstantTradeLaneBehavior> instant_trade_lane_factory;
    internal static IBehaviorFactory<FormationBehavior> formation_factory;
    internal static IBehaviorFactory<LargeShipBehavior> large_ship_factory;
    internal static IBehaviorFactory<CruiseBehavior> cruise_factory;
    internal static IBehaviorFactory<StrafeBehavior> strafe_factory;
    internal static IBehaviorFactory<GuideBehavior> guide_factory;
    internal static IBehaviorFactory<FaceBehavior> face_factory;
    internal static IBehaviorFactory<LootBehavior> loot_factory;
    internal static IBehaviorFactory<FollowBehavior> follow_factory;
    internal static IBehaviorFactory<DrasticEvadeBehavior> drastic_evade_factory;
    internal static IBehaviorFactory<FreeFlightBehavior> free_flight_factory;
    internal static IBehaviorFactory<DelayBehavior> delay_factory;
}
