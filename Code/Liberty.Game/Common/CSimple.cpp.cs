
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CSimple_cpp;

public partial class CSimple
{
    public CSimple(CObject.Class object_class = CObject.Class.CSIMPLE_MASK) : base(object_class)
    {
        Watchable.Construct(this);
        targetable = true;
        currentDamageZone = null;
        zoneDamageScale = 0.0f;
        objectDB = null;
        id = 0;
        ownerPlayer = 0;
        hitPoints = 0.0f;
        physicalCenter = new Vector(0.0f, 0.0f, 0.0f);
        physicalRadius = -1.0f;
        type = 0;
    }

    protected override void Destruct()
    {
        PhySys.SetCollisionState(this, false);
        Watchable.Destruct(this);
        base.Destruct();
    }

    public virtual void init(CSimple.CreateParms parms)
    {
        id = parms.id;
        connect(parms.objectDB);
        ownerPlayer = parms.ownerPlayer;
        if (parms.hitPts == -1.0f)
        {
            hitPoints = get_max_hit_pts();
        }
        else if (parms.hitPts < 0.0f)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: ARCH(%s) ID(0x%X) CSimple::init(): Negative init_hit_pts (%f)",
                "Common/CSimple.cpp", 47, get_archetype()!.archID.get_string(), id, parms.hitPts);
            hitPoints = 0.5f;
        }
        else if (parms.hitPts > get_max_hit_pts())
        {
            float max_hit_pts = archetype!.hitPoints;
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: ARCH(%s) ID(0x%X) CSimple::init(): init_hit_pts (%f) greater than max (%f)",
                "Common/CSimple.cpp", 54, get_archetype()!.archID.get_string(), id, parms.hitPts, max_hit_pts);
            hitPoints = max_hit_pts;
        }
        else
        {
            hitPoints = parms.hitPts;
        }
        set_position(parms.position);
        set_orientation(parms.orientation);
        DALib.Engine.UpdateInstance(index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        init_physics(parms.velocity, parms.angularVelocity);
    }

    public override void open(Archetype.Root? root)
    {
        base.open(root);
        if (type == 0)
        {
            type = archetype!.type;
        }
    }

    protected void update_zones(float arg0, uint arg1)
    {
        if (objectDB == null)
        {
            zoneDamageScale = 0.0f;
            currentDamageZone = null;
            return;
        }

        Vector position = get_position();
        if (IsMPServer() && ownerPlayer != 0)
        {
            CRemotePhysicsController? remote = controller as CRemotePhysicsController;
            if (remote != null)
            {
                if (((CRemotePhysicsSimulation)remote).GetSampleCount() == 0)
                {
                    currentDamageZone = null;
                    return;
                }
                position = ((CRemotePhysicsSimulation)remote).GetLatestUpdate();
            }
        }

        currentDamageZone = objectDB.get_system()!.find_flight_zone(position);
        if (currentDamageZone != null)
        {
            zoneDamageScale = currentDamageZone.get_immersion(position);
        }
        else
        {
            zoneDamageScale = 0.0f;
        }
    }

    public float get_scanner_interference()
    {
        float interference = 0.0f;
        if (currentDamageZone != null)
        {
            float zone_interference = currentDamageZone.get_interference();
            if (zone_interference > 0.0f)
            {
                interference = zone_interference * zoneDamageScale;
            }
        }
        return interference < 1.0f ? interference : 1.0f;
    }

    public override float get_physical_radius_r(ref Vector center)
    {
        if (physicalRadius == -1.0f)
        {
            cache_physical_props();
        }
        center = physicalCenter;
        return physicalRadius;
    }

    public override void beam_object(in Vector position, in Matrix3 orientation, bool wake)
    {
        base.beam_object(position, orientation, wake);
        cache_physical_props();
    }

    public virtual void cache_physical_props()
    {
        if (physical != null)
        {
            physicalRadius = PhySys.GetRadiusR(this, false, ref physicalCenter);
        }
        else
        {
            DALib.Engine.GetInstanceBoundingSphere(index, global::Liberty.Engine.Scene.EngineFlags.None, out physicalRadius, out physicalCenter);
            physicalCenter = transform.RotateTranslate(physicalCenter);
        }
    }

    public override void unmake_physical()
    {
        base.unmake_physical();
    }

    public virtual uint get_name()
    {
        return archetype!.idsName;
    }

    public virtual void connect(IObjDB? database)
    {
        objectDB = database;
    }

    public virtual void disconnect(IObjDB? database)
    {
        if (objectDB == database)
        {
            objectDB = null;
        }
    }

    public float get_max_hit_pts()
    {
        return archetype!.hitPoints;
    }

    public float get_hit_pts()
    {
        return hitPoints;
    }

    public virtual void set_hit_pts(float hit_pts)
    {
        hitPoints = hit_pts;
    }

    public float get_relative_health()
    {
        return get_hit_pts() / get_max_hit_pts();
    }

    public void SetOwnerPlayer(uint player)
    {
        ownerPlayer = player;
    }
}

internal static partial class CSimple_cpp
{
}
