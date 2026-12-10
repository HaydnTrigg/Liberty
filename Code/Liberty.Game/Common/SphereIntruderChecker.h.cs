
namespace Liberty.Game.Common;

public partial class SphereIntruderChecker : PhySys.CObjectCB
{
    public virtual void enter(CObject? @object)
    {
        intruders.push_back(@object);
    }

    public virtual void leave(CObject? @object)
    {
    }

    public SphereIntruderChecker()
    {
    }

    public StdList<CObject?> intruders = new();
}
