
namespace Liberty.Game.Common;

public partial class CLoot
{
    public CLoot(CObject.Class object_class = CObject.Class.CLOOT_OBJECT) : base(object_class)
    {
        owner = 0;
        idsName = 0;
        contentsArch = null;
        units = 0;
        contentsHitPts = 0.0f;
        ownerSafeTime = 0.0f;
        canAiTractor = true;
        temporary = false;
        type = OBJ_LOOT;
    }

    public virtual void init(CLoot.CreateParms parms)
    {
        owner = parms.owner;
        if (owner != 0)
        {
            ownerSafeTime = LOOT_OWNER_SAFE_TIME;
        }
        idsName = parms.idsName;
        contentsArch = parms.contents;
        units = parms.units;
        contentsHitPts = parms.contentsHitPts;
        canAiTractor = parms.canAITractor;
        temporary = parms.temporary;
        base.init(parms);
    }

    public override void init_physics(in Vector velocity, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new();
        parms.unmoveable = false;
        parms.mass = archetype.mass;
        parms.system = get_object_database().get_system().get_id();
        parms.collisionGroup = PhySys.CollisionGroupOf(owner != 0 ? owner : id);
        parms.animTechnique = 2;
        PhySys.BuildIVP_Real(this, parms);
        if (physical != null)
        {
            PhySys.AddToVelocity(this, velocity);
            PhySys.AddToAngularVelocityOS(this, get_orientation().Transpose() * angular_velocity);
        }
        else
        {
            GameLog.Error($"Common/CLoot.cpp(62) : *** ERROR: CLoot::init_physics() failed for {get_archetype().archID.get_string()} (containing {contentsArch.archID.get_string()}). Verify 'DA_archeytpe' data! NOT ignorable.");
        }
    }

    public override int update(float delta, UpdateFlags flags)
    {
        update_zones();
        if (ownerSafeTime > 0.0f)
        {
            ownerSafeTime -= delta;
            if (ownerSafeTime <= 0.0f)
            {
                string group = PhySys.CollisionGroupOf(id);
                PhySys.SetCollisionGroup(this, group);
            }
        }
        return base.update(delta, flags);
    }

    public override void set_hit_pts(float hit_pts)
    {
        if (contentsArch.archID.id == get_archetype().archID.id)
        {
            contentsHitPts = hit_pts;
        }
        base.set_hit_pts(hit_pts);
    }

    public override uint get_name()
    {
        if (idsName != 0)
        {
            return idsName;
        }
        return contentsArch.idsName;
    }
}

