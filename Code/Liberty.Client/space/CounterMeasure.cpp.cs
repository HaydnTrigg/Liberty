
namespace Liberty.Client;
using static Liberty.Client.CounterMeasure_cpp;

public partial class CounterMeasure
{
    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CCOUNTERMEASURE_OBJECT, arch);
        CCounterMeasure.cast(((CBase)this).cobject())!.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        ((CBase)this).cobject(CObject.Find(id, CObject.Class.CCOUNTERMEASURE_OBJECT));
        ((CBase)this).advise(true);
        return ((CBase)this).cobject() != null;
    }

    public override void update(float dt)
    {
        base.update(dt);
        update_cobject(dt);
    }

    public override void update_zone(float dt)
    {
        find_zone_once();
    }
}

internal static partial class CounterMeasure_cpp
{
}
