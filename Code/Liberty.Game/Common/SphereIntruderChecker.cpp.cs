
namespace Liberty.Game.Common;
using static Liberty.Game.Common.SphereIntruderChecker_cpp;

public partial class SphereIntruderChecker
{
    public void check_sphere(uint system, in Vector center, float radius, StdList<CObject?> objects)
    {
        intruders.clear();

        PhySys.PhantomParms parms = new PhySys.PhantomParms();
        parms.system = system;
        parms.position = center;
        parms.callback = this;
        object? phantom = null;
        PhySys.CreatePhantom(parms, radius, ref phantom);
        PhySys.SetCollisionStatePhantom(phantom, true);
        PhySys.DestroyPhantom(phantom);

        intruders.unique();
        objects.CopyFrom(intruders);
    }
}

internal static partial class SphereIntruderChecker_cpp
{
}
