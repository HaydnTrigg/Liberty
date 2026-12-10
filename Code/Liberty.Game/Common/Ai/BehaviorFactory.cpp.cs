
namespace Liberty.Game.Common;
using static Liberty.Game.Common.BehaviorFactory_cpp;

public abstract partial class IBF_Virtual
{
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
}
