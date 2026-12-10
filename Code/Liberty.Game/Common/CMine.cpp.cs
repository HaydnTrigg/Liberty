
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CMine_cpp;

public partial class CMine
{
    public CMine(CObject.Class object_class = CObject.Class.CMINE_OBJECT) : base(object_class)
    {
    }

    public override int update(float delta, uint flags)
    {
        return base.update(delta, flags);
    }

    public override void expire_safe_time()
    {
        PhySys.SetCollisionGroup(this, "");
    }

    public override void init_physics(in Vector velocity, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = CRuntime._itoa((int)owner, 24);
        parms.unmoveable = false;
        parms.mass = minearch().mass;
        parms.linearDamping = minearch().linearDrag / minearch().mass;
        parms.system = get_object_database().get_system().get_id();
        PhySys.BuildIVP_Real(this, parms);
        PhySys.AddToVelocity(this, velocity);
        PhySys.AddToAngularVelocityOS(this, get_orientation().Transpose() * angular_velocity);
    }
}

internal static partial class CMine_cpp
{
}
