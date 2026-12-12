using System.Collections.Generic;

namespace Liberty.Game.Common;

public class GameObject : EngineObject
{
    private static long s_made;

    public readonly long creationOrder = global::System.Threading.Interlocked.Increment(ref s_made);

    public sealed class CreationOrder : IComparer<GameObject?>
    {
        public static readonly CreationOrder Instance = new();

        public int Compare(GameObject? left, GameObject? right)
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
        ObjectMask = 0x0001,
        SimpleMask = 0x0003,
        ProjectileMask = 0x0007,
        MunitionMask = 0x0027,
        EquippedObjectMask = 0x0103,
        EquipmentObject = 0x2001,
        DynamicAsteroid = 0x4001,
        Loot = 0x0803,
        Asteroid = 0x1003,
        Mine = 0x000F,
        Countermeasure = 0x0017,
        Beam = 0x0067,
        Guided = 0x00A7,
        Solar = 0x0303,
        Ship = 0x0503,
    }

    public const int AnimOwnObject = 0;
    public const int AnimGolem = 1;
    public const int AnimAttached = 2;

    public class PartInstance
    {
        public uint Part;
        public int Instance;
        public bool Shield;

        public PartInstance Clone()
        {
            PartInstance copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(PartInstance other)
        {
            Part = other.Part;
            Instance = other.Instance;
            Shield = other.Shield;
        }
    }

    public virtual Vector GetVelocity()
    {
        if (Physical != null)
        {
            return PhysicsSystem.GetVelocity(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual Vector GetAngularVelocity()
    {
        if (Physical != null)
        {
            return GetOrientation() * PhysicsSystem.GetLocalAngularVelocity(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static GameObject? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.ObjectMask) == GameObject.Class.ObjectMask ? @object : null;
    }

    public static GameObject? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public void AddImpulse(in Vector impulse, in Vector point)
    {
        if (Physical != null)
        {
            PhysicsSystem.AddImpulseAtPoint(this, impulse, point);
        }
    }

    public void AddImpulse(in Vector impulse)
    {
        if (Physical != null)
        {
            PhysicsSystem.LinearImpulse(this, impulse, 1.0f);
        }
    }

    public Vector GetMomentOfInertia()
    {
        if (Physical != null)
        {
            return PhysicsSystem.GetMomentOfInertia(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public float HierarchyRadius()
    {
        Vector center = default;
        return HierarchyRadius(ref center);
    }

    public float HierarchyRadius(ref Vector center)
    {
        return GetPhysicalRadius(ref center);
    }

    public uint InstanceToPart(int instance)
    {
        foreach (GameObject.PartInstance partInstance in Parts)
        {
            if (partInstance.Instance == instance)
            {
                return partInstance.Part;
            }
        }
        return 0;
    }

    public bool IsShieldPart(uint part)
    {
        foreach (GameObject.PartInstance partInstance in Parts)
        {
            if (partInstance.Part == part)
            {
                return partInstance.Shield;
            }
        }
        return false;
    }

    public int PartToInstance(uint part)
    {
        if (Multipart == null)
        {
            return Index;
        }
        foreach (GameObject.PartInstance partInstance in Parts)
        {
            if (partInstance.Part == part)
            {
                return partInstance.Instance;
            }
        }
        return -1;
    }

    public GameObject.Class ObjectClass;
    public uint System;
    public global::Liberty.Physics.World.PhysicsBody? Physical;
    public PhysicsArchetype.Part? SurfaceExtents;
    public Liberty.Physics.World.PhysicsShape? Multipart;
    public PhysicsSystem.ObjectController? Controller;
    public List<GameObject.PartInstance> Parts = [];
    public uint AnimTechnique;
    public List<object?> Phantoms = [];
    public PhysicsSystem.CollisionStateManager? CollisionStateManager;
    public Archetype.Root? archetype;
    public uint ReferenceCount;

    protected GameObject(GameObject.Class objectClass = GameObject.Class.ObjectMask)
    {
        ObjectClass = objectClass;
        System = 0;
        Physical = null;
        SurfaceExtents = null;
        Multipart = null;
        Controller = null;
        AnimTechnique = AnimOwnObject;
        CollisionStateManager = null;
        archetype = null;
        ReferenceCount = 0;
    }

    protected override void Destruct()
    {
        ClassList(ObjectClass)?.Remove(this);

        if (Index != -1)
        {
            EngineHost.Engine.DestroyInstance(Index);
        }

        while (Phantoms.Count != 0)
        {
            PhysicsSystem.DetachPhantom(Phantoms[0]);
        }

        PhysicsSystem.DeactivatePhysics(this);

        if (archetype != null)
        {
            archetype.Release();
            archetype = null;
        }
        base.Destruct();
    }

    public static GameObject? Alloc(GameObject.Class objectClass)
    {
        GameObject? @object = null;
        switch (objectClass)
        {
            case GameObject.Class.ObjectMask:
                @object = new GameObject(GameObject.Class.ObjectMask);
                break;
            case GameObject.Class.Beam:
                @object = new Beam(GameObject.Class.Beam);
                break;
            case GameObject.Class.Guided:
                @object = new Guided(GameObject.Class.Guided);
                break;
            case GameObject.Class.Mine:
                @object = new Mine(GameObject.Class.Mine);
                break;
            case GameObject.Class.Countermeasure:
                @object = new CounterMeasure(GameObject.Class.Countermeasure);
                break;
            case GameObject.Class.Ship:
                @object = new Ship();
                break;
            case GameObject.Class.Solar:
                @object = new Solar(GameObject.Class.Solar);
                break;
            case GameObject.Class.Loot:
                @object = new Loot(GameObject.Class.Loot);
                break;
            case GameObject.Class.Asteroid:
                @object = new Asteroid();
                break;
            case GameObject.Class.DynamicAsteroid:
                @object = new DynamicAsteroid();
                break;
            case GameObject.Class.EquipmentObject:
                @object = new EquipmentObject(GameObject.Class.EquipmentObject);
                break;
            default:
                return null;
        }
        @object.ReferenceCount++;
        ClassList(objectClass)!.AddLast(@object);
        return @object;
    }

    public static GameObject? Find(uint id, GameObject.Class objectClass)
    {
        LinkedList<GameObject?>? list = ClassList(objectClass);
        if (list == null || (objectClass & GameObject.Class.SimpleMask) != GameObject.Class.SimpleMask)
        {
            return null;
        }
        foreach (GameObject? @object in list)
        {
            if (((SimpleObject)@object!).GetId() == id)
            {
                @object.AddReference();
                return @object;
            }
        }
        return null;
    }

    public static GameObject? FindFirst(GameObject.Class objectClass)
    {
        s_findNode = ClassList(objectClass)?.First;
        return FindNext();
    }

    public static GameObject? FindNext()
    {
        if (s_findNode == null)
        {
            return null;
        }
        GameObject? found = s_findNode.Value;
        s_findNode = s_findNode.Next;
        return found;
    }

    public static void ReleaseAll()
    {
    }

    public void AddReference()
    {
        ++ReferenceCount;
    }

    public uint Release()
    {
        uint count = --ReferenceCount;
        if (count == 0)
        {
            Delete();
        }
        return count;
    }

    protected override void DestroyInstance()
    {
        Index = -1;
        if (ReferenceCount == 1)
        {
            ReferenceCount = 0;
            Delete();
            return;
        }
    }

    public virtual void Open(Archetype.Root? root)
    {
        root!.Load();
        archetype = root;
    }

    public virtual int Update(float delta, UpdateFlags flags)
    {
        if (Physical != null && CollisionStateManager != null)
        {
            CollisionStateManager.Update();
        }
        return 0;
    }

    public Archetype.Root? GetArchetype()
    {
        return archetype;
    }

    public virtual void DisableControllers()
    {
    }

    public virtual void EnableControllers()
    {
    }

    public virtual bool GetSurfaceExtents(ref Vector minimum, ref Vector maximum)
    {
        if (SurfaceExtents != null)
        {
            minimum = SurfaceExtents.ExtentsMin;
            maximum = SurfaceExtents.ExtentsMax;
            return true;
        }
        return false;
    }

    public void FlagPartAsShield(uint part)
    {
        foreach (GameObject.PartInstance partInstance in Parts)
        {
            if (partInstance.Part == part)
            {
                partInstance.Shield = true;
                return;
            }
        }
    }

    public virtual void RemakePhysical(PhysicsSystem.CreateParameters parameters, float mass)
    {
        PhysicsSystem.RemakePhysical(this, parameters, mass);
        EnableControllers();
    }

    public virtual void UnmakePhysical()
    {
        DisableControllers();
        PhysicsSystem.UnmakePhysical(this);
    }

    public void EnableCollisions(bool enable)
    {
        List<GameObject?> objects = [this];
        CollectAttached(this, GetIndex(), objects);

        foreach (GameObject? @object in objects)
        {
            if (@object!.Physical != null)
            {
                PhysicsSystem.SetCollisionState(@object, enable);
            }
        }
    }

    public virtual float GetPhysicalRadius(ref Vector center)
    {
        if (Physical != null)
        {
            return PhysicsSystem.GetBoundingRadius(this, false, ref center);
        }
        float radius = 0.0f;
        EngineHost.Engine.GetInstanceBoundingSphere(Index, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = Transform * center;
        return radius;
    }

    public virtual Vector GetCenterOfMass()
    {
        if (Physical != null)
        {
            return PhysicsSystem.GetCenterOfMass(this);
        }
        return GetPosition();
    }

    public virtual float GetMass()
    {
        if (Physical != null)
        {
            return PhysicsSystem.GetMass(this);
        }
        return archetype!.Mass;
    }

    public virtual void BeamObject(in Vector position, in Matrix3 orientation, bool wake)
    {
        PhysicsSystem.BeamWithChildren(this, position, orientation, wake);
    }

    internal static LinkedList<GameObject?> s_objectList = [];

    internal static LinkedList<GameObject?> s_shipList = [];

    internal static LinkedList<GameObject?> s_beamList = [];

    internal static LinkedList<GameObject?> s_guidedList = [];

    internal static LinkedList<GameObject?> s_lootList = [];

    internal static LinkedList<GameObject?> s_mineList = [];

    internal static LinkedList<GameObject?> s_countermeasureList = [];

    internal static LinkedList<GameObject?> s_solarList = [];

    internal static LinkedList<GameObject?> s_asteroidList = [];

    internal static LinkedList<GameObject?> s_dynamicAsteroidList = [];

    internal static LinkedList<GameObject?> s_equipmentList = [];

    internal static LinkedListNode<GameObject?>? s_findNode;

    internal static LinkedList<GameObject?>? ClassList(GameObject.Class objectClass)
    {
        switch (objectClass)
        {
            case GameObject.Class.ObjectMask:
                return GameObject.s_objectList;
            case GameObject.Class.Beam:
                return GameObject.s_beamList;
            case GameObject.Class.Guided:
                return GameObject.s_guidedList;
            case GameObject.Class.Mine:
                return GameObject.s_mineList;
            case GameObject.Class.Countermeasure:
                return GameObject.s_countermeasureList;
            case GameObject.Class.Ship:
                return GameObject.s_shipList;
            case GameObject.Class.Solar:
                return GameObject.s_solarList;
            case GameObject.Class.Loot:
                return GameObject.s_lootList;
            case GameObject.Class.Asteroid:
                return GameObject.s_asteroidList;
            case GameObject.Class.DynamicAsteroid:
                return GameObject.s_dynamicAsteroidList;
            case GameObject.Class.EquipmentObject:
                return GameObject.s_equipmentList;
            default:
                return null;
        }
    }

    internal static void CollectAttached(GameObject? @object, int index, List<GameObject?> objects)
    {
        int child = -1;
        while ((child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child)) != -1)
        {
            GameObject? childObject = (GameObject?)EngineHost.Engine.GetUserObject(child);
            if (childObject != @object)
            {
                if (!objects.Contains(childObject))
                {
                    objects.Add(childObject);
                }
                CollectAttached(childObject, childObject!.Index, objects);
            }
            else
            {
                CollectAttached(@object, child, objects);
            }
        }
    }
}
