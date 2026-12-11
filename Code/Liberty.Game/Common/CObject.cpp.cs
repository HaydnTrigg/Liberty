using System.Collections.Generic;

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
        get_list(objectClass)?.Remove(this);

        if (index != -1)
        {
            EngineHost.Engine.DestroyInstance(index);
        }

        while (phantoms.Count != 0)
        {
            PhySys.DetachPhantom(phantoms[0]);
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
        get_list(object_class)!.AddLast(@object);
        return @object;
    }

    public static CObject? Find(uint id, CObject.Class object_class)
    {
        LinkedList<CObject?>? list = get_list(object_class);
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
        find_node = get_list(object_class)?.First;
        return FindNext();
    }

    public static CObject? FindNext()
    {
        if (find_node == null)
        {
            return null;
        }
        CObject? found = find_node.Value;
        find_node = find_node.Next;
        return found;
    }

    public static void ReleaseAll()
    {
    }

    public void AddRef()
    {
        ++refCount;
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

    protected override void destroy_instance()
    {
        index = -1;
        if (refCount == 1)
        {
            refCount = 0;
            Delete();
            return;
        }
    }

    public virtual void open(Archetype.Root? root)
    {
        root!.load();
        archetype = root;
    }

    public virtual int update(float delta, UpdateFlags flags)
    {
        if (physical != null && collisionStateManager != null)
        {
            collisionStateManager.update();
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

    public void flag_part_as_shield(uint part)
    {
        foreach (CObject.PartInstance it in parts)
        {
            if (it.part == part)
            {
                it.shield = true;
                return;
            }
        }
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
        List<CObject?> set = [this];
        collect_attached(this, get_index(), set);

        foreach (CObject? @object in set)
        {
            if (@object!.physical != null)
            {
                PhySys.SetCollisionState(@object, enable);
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
        EngineHost.Engine.GetInstanceBoundingSphere(index, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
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

    internal static LinkedList<CObject?> object_list = [];
    internal static LinkedList<CObject?> ship_list = [];
    internal static LinkedList<CObject?> beam_list = [];
    internal static LinkedList<CObject?> guided_list = [];
    internal static LinkedList<CObject?> loot_list = [];
    internal static LinkedList<CObject?> mine_list = [];
    internal static LinkedList<CObject?> countermeasure_list = [];
    internal static LinkedList<CObject?> solar_list = [];
    internal static LinkedList<CObject?> asteroid_list = [];
    internal static LinkedList<CObject?> dynamic_asteroid_list = [];
    internal static LinkedList<CObject?> equipment_list = [];
    internal static LinkedListNode<CObject?>? find_node;

    internal static LinkedList<CObject?>? get_list(CObject.Class object_class)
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

    internal static void collect_attached(CObject? @object, int index, List<CObject?> set)
    {
        int child = -1;
        while ((child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child)) != -1)
        {
            CObject? child_object = (CObject?)EngineHost.Engine.GetUserObject(child);
            if (child_object != @object)
            {
                if (!set.Contains(child_object))
                {
                    set.Add(child_object);
                }
                collect_attached(child_object, child_object!.index, set);
            }
            else
            {
                collect_attached(@object, child, set);
            }
        }
    }
}
