using System.Collections.Generic;

namespace Liberty.Game.Common;

[global::System.Flags]
public enum UpdateFlags : uint
{
    DEFAULT = 0,
    NO_DYNAMICS = 0x1,
    NO_SCANNER = 0x4,
    NO_BEHAVIOR = 0x8,
    NO_ACTIONS = 0x10,
    NO_COUNTERMEASURE_AI = 0x20,
    DUMB = NO_DYNAMICS | NO_SCANNER | NO_BEHAVIOR | NO_ACTIONS | NO_COUNTERMEASURE_AI,
}

public partial class CObject : EngineObject
{
    private static long made;

    public readonly long creationOrder = global::System.Threading.Interlocked.Increment(ref made);

    public sealed class CreationOrder : IComparer<CObject?>
    {
        public static readonly CreationOrder Instance = new();

        public int Compare(CObject? left, CObject? right)
        {
            if (ReferenceEquals(left, right))
            {
                return 0;
            }
            if (left is null)
            {
                return -1;
            }
            if (right is null)
            {
                return 1;
            }
            return left.creationOrder.CompareTo(right.creationOrder);
        }
    }

    public enum Class
    {
        COBJECT_MASK = 0x0001,
        CSIMPLE_MASK = 0x0003,
        CPROJECTILE_MASK = 0x0007,
        CMUNITION_MASK = 0x0027,
        CEQOBJ_MASK = 0x0103,
        CEQUIPMENT_OBJECT = 0x2001,
        CDYNAMICASTEROID_OBJECT = 0x4001,
        CLOOT_OBJECT = 0x0803,
        CASTEROID_OBJECT = 0x1003,
        CMINE_OBJECT = 0x000F,
        CCOUNTERMEASURE_OBJECT = 0x0017,
        CBEAM_OBJECT = 0x0067,
        CGUIDED_OBJECT = 0x00A7,
        CSOLAR_OBJECT = 0x0303,
        CSHIP_OBJECT = 0x0503,
    }

    public const int ANIM_OWN_OBJECT = 0;
    public const int ANIM_GOLEM = 1;
    public const int ANIM_ATTACHED = 2;

    public partial class PartInstance
    {
        public uint part;
        public int inst;
        public bool shield;

        public PartInstance Clone()
        {
            PartInstance copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(PartInstance other)
        {
            part = other.part;
            inst = other.inst;
            shield = other.shield;
        }
    }

    public virtual Vector get_velocity()
    {
        if (physical != null)
        {
            return PhySys.GetVelocity(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual Vector get_angular_velocity()
    {
        if (physical != null)
        {
            return get_orientation() * PhySys.GetAngularVelocityOS(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static CObject? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.COBJECT_MASK) == CObject.Class.COBJECT_MASK ? @object : null;
    }

    public static CObject? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public void add_impulse(in Vector impulse, in Vector point)
    {
        if (physical != null)
        {
            PhySys.AddImpulseAtPoint(this, impulse, point);
        }
    }

    public void add_impulse(in Vector impulse)
    {
        if (physical != null)
        {
            PhySys.LinearImpulse(this, impulse, 1.0f);
        }
    }

    public Vector get_moment_of_inertia()
    {
        if (physical != null)
        {
            return PhySys.GetMomentOfInertia(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public float hierarchy_radius()
    {
        Vector center = default;
        return hierarchy_radius(ref center);
    }

    public float hierarchy_radius(ref Vector center)
    {
        return get_physical_radius_r(ref center);
    }

    public uint inst_to_part(int inst)
    {
        foreach (CObject.PartInstance it in parts)
        {
            if (it.inst == inst)
            {
                return it.part;
            }
        }
        return 0;
    }

    public bool is_shield_part(uint part)
    {
        foreach (CObject.PartInstance it in parts)
        {
            if (it.part == part)
            {
                return it.shield;
            }
        }
        return false;
    }

    public int part_to_inst(uint part)
    {
        if (multipart == null)
        {
            return index;
        }
        foreach (CObject.PartInstance it in parts)
        {
            if (it.part == part)
            {
                return it.inst;
            }
        }
        return -1;
    }

    public CObject.Class objectClass;
    public uint system;
    public global::Liberty.Physics.PhysicsBody? physical;
    public PhyArch.Part? surfaceExtents;
    public Liberty.Physics.PhysicsShape? multipart;
    public PhySys.ObjectController? controller;
    public List<CObject.PartInstance> parts = [];
    public uint animTechnique;
    public List<object?> phantoms = [];
    public PhySys.PhyCollisionStateManager? collisionStateManager;
    public Archetype.Root? archetype;
    public uint refCount;
}
