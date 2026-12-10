
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CLoot_cpp;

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
        unknown100 = 0;
        type = 0x10000000;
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
        parms.collisionGroup = CRuntime._itoa((int)(owner != 0 ? owner : id), 24);
        parms.animTechnique = 2;
        PhySys.BuildIVP_Real(this, parms);
        if (physical != null)
        {
            PhySys.AddToVelocity(this, velocity);
            PhySys.AddToAngularVelocityOS(this, get_orientation().Transpose() * angular_velocity);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: CLoot::init_physics() failed for %s (containing %s). Verify 'DA_archeytpe' data! NOT ignorable.",
                "Common/CLoot.cpp", 62, get_archetype().archID.get_string(), contentsArch.archID.get_string());
        }
    }

    public override int update(float delta, uint flags)
    {
        update_zones(delta, flags);
        if (ownerSafeTime > 0.0f)
        {
            ownerSafeTime -= delta;
            if (ownerSafeTime <= 0.0f)
            {
                string group = Text.Fit(CRuntime._itoa((int)id, 24), 8 - 1);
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

internal static partial class CLoot_cpp
{
}
