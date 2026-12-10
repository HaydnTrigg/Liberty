
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CMunition_cpp;

public partial class CGuided
{
    public CGuided(CObject.Class object_class = CObject.Class.CGUIDED_OBJECT) : base(object_class)
    {
        subTarget = SUBOBJ_ID_NONE;
        motor = null;
    }

    protected override void Destruct()
    {
        target.Delete();
        base.Destruct();
    }

    public void init(CGuided.CreateParms parms)
    {
        base.init(parms);
        target.CopyFrom(parms.target);
        subTarget = parms.subTarget;
        age = 0.0f;
        motor = !munitionarch().motorID.IsEmpty() ? Archetype.GetMotor(munitionarch().motorID.get_id()) : null;
    }

    public override int update(float delta, uint flags)
    {
        age += delta;
        return base.update(delta, flags);
    }

    public override void expire_safe_time()
    {
        PhySys.SetCollisionGroup(this, "");
    }

    public static bool seeker_can_see(in Vector from, in Vector to, in Vector heading, Archetype.Munition? munition)
    {
        Vector direction = to - from;
        if (Vector.Dot(direction, direction) < munition.seekerRange * munition.seekerRange)
        {
            direction.Normalize();
            return Vector.Dot(direction, heading) >= munition.seekerFovDeg;
        }
        return false;
    }

    public bool seeker_can_see(in Vector position)
    {
        return seeker_can_see(get_position(), position, -get_orientation().GetK(), munitionarch());
    }

    public override void init_physics(in Vector velocity, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new();
        parms.collisionGroup = CRuntime._itoa((int)owner, 24);
        parms.unmoveable = false;
        parms.mass = archetype.mass;
        parms.linearDamping = 0.0f;
        parms.angularDamping = default;
        parms.system = get_object_database().get_system().get_id();
        PhySys.BuildIVP_Real(this, parms);
        PhySys.AddToVelocity(this, velocity);
        PhySys.AddToAngularVelocityOS(this, get_orientation().Transpose() * angular_velocity);
    }
}

public partial class CBeam
{
    public CBeam(CObject.Class object_class = CObject.Class.CBEAM_OBJECT) : base(object_class)
    {
        moved = false;
    }

    public void move(float delta)
    {
        if (is_alive())
        {
            if (!moved)
            {
                moved = true;
                startPosition = get_position();
            }
            lastPosition = get_position();
            transform.Translation += velocity * delta;
        }
    }

    public override Vector get_velocity()
    {
        return velocity;
    }

    public override float get_mass()
    {
        return 0.0f;
    }

    public override void init_physics(in Vector velocity, in Vector arg1)
    {
        DALib.Engine.SetUserObject(index, this);
        collisionGroup = CRuntime._itoa((int)owner, 24);
        this.velocity = velocity;
    }

    public override void expire_safe_time()
    {
        collisionGroup = "";
    }
}

internal static partial class CMunition_cpp
{
}
