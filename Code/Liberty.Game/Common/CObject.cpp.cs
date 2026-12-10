
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CObject_cpp;

public partial class CObject
{
    protected CObject(CObject.Class object_class = CObject.Class.COBJECT_MASK)
    {
        objectClass = object_class;
        system = 0;
        physical = null;
        surfaceExtents = null;
        multipart = null;
        controller = null;
        animTechnique = ANIM_OWN_OBJECT;
        collisionStateManager = null;
        archetype = null;
        refCount = 0;
    }

    protected override void Destruct()
    {
        StdList<CObject?>? list = get_list(objectClass);
        if (list != null)
        {
            for (StdList<CObject?>.Iterator it = list.begin(); it != list.end(); ++it)
            {
                if (it.Value == this)
                {
                    list.erase(it);
                    break;
                }
            }
        }

        if (index != -1)
        {
            DALib.Engine.DestroyInstance(index);
        }

        for (StdList<CBase?>.Iterator @base = advised.begin(); @base != advised.end(); ++@base)
        {
            @base.Value!.notify_of_destruction(this);
        }

        while (!phantoms.empty())
        {
            PhySys.DetachPhantom(phantoms.front());
        }

        PhySys.DeactivatePhysics(this);

        if (archetype != null)
        {
            archetype.Release();
            archetype = null;
        }
        base.Destruct();
    }

    public static CObject? Alloc(CObject.Class object_class)
    {
        CObject? @object = null;
        switch (object_class)
        {
            case CObject.Class.COBJECT_MASK:
                @object = new CObject(CObject.Class.COBJECT_MASK);
                break;
            case CObject.Class.CBEAM_OBJECT:
                @object = new CBeam(CObject.Class.CBEAM_OBJECT);
                break;
            case CObject.Class.CGUIDED_OBJECT:
                @object = new CGuided(CObject.Class.CGUIDED_OBJECT);
                break;
            case CObject.Class.CMINE_OBJECT:
                @object = new CMine(CObject.Class.CMINE_OBJECT);
                break;
            case CObject.Class.CCOUNTERMEASURE_OBJECT:
                @object = new CCounterMeasure(CObject.Class.CCOUNTERMEASURE_OBJECT);
                break;
            case CObject.Class.CSHIP_OBJECT:
                @object = new CShip();
                break;
            case CObject.Class.CSOLAR_OBJECT:
                @object = new CSolar(CObject.Class.CSOLAR_OBJECT);
                break;
            case CObject.Class.CLOOT_OBJECT:
                @object = new CLoot(CObject.Class.CLOOT_OBJECT);
                break;
            case CObject.Class.CASTEROID_OBJECT:
                @object = new CAsteroid();
                break;
            case CObject.Class.CDYNAMICASTEROID_OBJECT:
                @object = new CDynamicAsteroid();
                break;
            case CObject.Class.CEQUIPMENT_OBJECT:
                @object = new CEquipmentObj(CObject.Class.CEQUIPMENT_OBJECT);
                break;
            default:
                return null;
        }
        @object.refCount++;
        get_list(object_class)!.push_back(@object);
        return @object;
    }

    public static int Count(CObject.Class object_class)
    {
        StdList<CObject?>? list = get_list(object_class);
        if (list == null)
        {
            return -1;
        }
        return list.size();
    }

    public static CObject? Find(int instance, CObject.Class object_class)
    {
        if (instance == -1)
        {
            return null;
        }
        StdList<CObject?>? list = get_list(object_class);
        if (list == null)
        {
            return null;
        }
        foreach (CObject? @object in list)
        {
            if (@object!.get_index() == instance)
            {
                @object.AddRef();
                return @object;
            }
        }
        return null;
    }

    public static CObject? Find(uint id, CObject.Class object_class)
    {
        StdList<CObject?>? list = get_list(object_class);
        if (list == null || (object_class & CObject.Class.CSIMPLE_MASK) != CObject.Class.CSIMPLE_MASK)
        {
            return null;
        }
        foreach (CObject? @object in list)
        {
            if (((CSimple)@object!).get_id() == id)
            {
                @object.AddRef();
                return @object;
            }
        }
        return null;
    }

    public static CObject? FindFirst(CObject.Class object_class)
    {
        find_list = get_list(object_class);
        if (find_list != null)
        {
            find_iter = find_list.begin();
            if (find_iter != find_list.end())
            {
                CObject? found = find_iter.Value;
                find_iter++;
                return found;
            }
        }
        return null;
    }

    public static CObject? FindNext()
    {
        if (find_list != null && find_iter != find_list.end())
        {
            CObject? found = find_iter.Value;
            find_iter++;
            return found;
        }
        return null;
    }

    public static void ReleaseAll()
    {
    }

    public uint AddRef()
    {
        return ++refCount;
    }

    public uint Release()
    {
        uint count = --refCount;
        if (count == 0)
        {
            Delete();
        }
        return count;
    }

    protected override void destroy_instance(int arg0)
    {
        index = -1;
        if (refCount == 1)
        {
            refCount = 0;
            Delete();
            return;
        }
    }

    public void advise(CBase? @base, bool on)
    {
        if (on)
        {
            advised.push_back(@base);
        }
        else
        {
            advised.remove(@base);
        }
    }

    public virtual void open(Archetype.Root? root)
    {
        root!.load();
        archetype = root;
    }

    public virtual int update(float delta, uint arg1)
    {
        if (physical != null && collisionStateManager != null)
        {
            collisionStateManager.update(delta);
        }
        return 0;
    }

    public Archetype.Root? get_archetype()
    {
        return archetype;
    }

    public virtual void disable_controllers()
    {
    }

    public virtual void enable_controllers()
    {
    }

    public virtual bool get_surface_extents(ref Vector min, ref Vector max)
    {
        if (surfaceExtents != null)
        {
            min = surfaceExtents.extentsMin;
            max = surfaceExtents.extentsMax;
            return true;
        }
        return false;
    }

    public bool flag_part_as_shield(uint part)
    {
        foreach (CObject.PartInstance it in parts)
        {
            if (it.part == part)
            {
                it.shield = true;
                return true;
            }
        }
        return false;
    }

    public virtual void remake_physical(PhySys.CreateParms parms, float mass)
    {
        PhySys.ReMakePhysicalR(this, parms, mass);
        enable_controllers();
    }

    public virtual void unmake_physical()
    {
        disable_controllers();
        PhySys.UnMakePhysicalR(this);
    }

    public void enable_collisions_r(bool enable)
    {
        CheapSet<CObject?, object> set = new();
        set.insert(this);
        collect_attached(this, get_index(), set);

        foreach (CObject? @object in set.elems)
        {
            if (@object!.physical != null)
            {
                PhySys.SetCollisionState(@object, enable);
            }
        }
    }

    public void get_intruder_set_r(CheapSet<CObject?, object> intruders)
    {
        CheapSet<CObject?, object> set = new();
        set.insert(this);
        collect_attached(this, get_index(), set);

        foreach (CObject? @object in set.elems)
        {
            if (PhySys.GetCollisionState(@object))
            {
                @object!.collisionStateManager!.get_intruding_cobjs(true, intruders);
            }
        }
    }

    public virtual float get_physical_radius_r(ref Vector center)
    {
        if (physical != null)
        {
            return PhySys.GetRadiusR(this, false, ref center);
        }
        float radius = 0.0f;
        DALib.Engine.GetInstanceBoundingSphere(index, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = transform * center;
        return radius;
    }

    public virtual Vector get_center_of_mass()
    {
        if (physical != null)
        {
            return PhySys.GetCenterOfMass(this);
        }
        return get_position();
    }

    public virtual float get_mass()
    {
        if (physical != null)
        {
            return PhySys.GetMass(this);
        }
        return archetype!.mass;
    }

    public virtual void beam_object(in Vector position, in Matrix3 orientation, bool wake)
    {
        PhySys.BeamR(this, position, orientation, wake);
    }
}

internal static partial class CObject_cpp
{

    internal static StdList<CObject?> object_list = new();
    internal static StdList<CObject?> ship_list = new();
    internal static StdList<CObject?> beam_list = new();
    internal static StdList<CObject?> guided_list = new();
    internal static StdList<CObject?> loot_list = new();
    internal static StdList<CObject?> mine_list = new();
    internal static StdList<CObject?> countermeasure_list = new();
    internal static StdList<CObject?> solar_list = new();
    internal static StdList<CObject?> asteroid_list = new();
    internal static StdList<CObject?> dynamic_asteroid_list = new();
    internal static StdList<CObject?> equipment_list = new();
    internal static StdList<CObject?>? find_list = null;
    internal static StdList<CObject?>.Iterator find_iter = new();

    internal static StdList<CObject?>? get_list(CObject.Class object_class)
    {
        switch (object_class)
        {
            case CObject.Class.COBJECT_MASK:
                return object_list;
            case CObject.Class.CBEAM_OBJECT:
                return beam_list;
            case CObject.Class.CGUIDED_OBJECT:
                return guided_list;
            case CObject.Class.CMINE_OBJECT:
                return mine_list;
            case CObject.Class.CCOUNTERMEASURE_OBJECT:
                return countermeasure_list;
            case CObject.Class.CSHIP_OBJECT:
                return ship_list;
            case CObject.Class.CSOLAR_OBJECT:
                return solar_list;
            case CObject.Class.CLOOT_OBJECT:
                return loot_list;
            case CObject.Class.CASTEROID_OBJECT:
                return asteroid_list;
            case CObject.Class.CDYNAMICASTEROID_OBJECT:
                return dynamic_asteroid_list;
            case CObject.Class.CEQUIPMENT_OBJECT:
                return equipment_list;
            default:
                return null;
        }
    }

    internal static void collect_attached(CObject? @object, int index, CheapSet<CObject?, object> set)
    {
        int child = -1;
        while ((child = DALib.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child)) != -1)
        {
            CObject? child_object = (CObject?)DALib.Engine.GetUserObject(child);
            if (child_object != @object)
            {
                set.insert(child_object);
                collect_attached(child_object, child_object!.index, set);
            }
            else
            {
                collect_attached(@object, child, set);
            }
        }
    }
}
