using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Engine.Scene;
using Liberty.Physics.World;

namespace Liberty.Game.Common;

public class GameObject : EngineObject, IPhysicsObjectUser
{
    private static long s_made;

    public readonly long creationOrder = Interlocked.Increment(ref s_made);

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
        Object,
        EquipmentObject,
        DynamicAsteroid,
        Loot,
        Asteroid,
        Mine,
        Countermeasure,
        Beam,
        Guided,
        Solar,
        Ship,
    }

    public const int AnimOwnObject = 0;
    public const int AnimGolem = 1;
    public const int AnimAttached = 2;

    public class PartInstance
    {
        public uint Part;
        public EngineInstance? Instance;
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

    public uint InstanceToPart(EngineInstance? instance)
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

    bool IPhysicsObjectUser.HasPart(uint part) => PartToInstance(part) != null;

    public EngineInstance? PartToInstance(uint part)
    {
        if (Multipart == null)
        {
            return Instance;
        }
        foreach (GameObject.PartInstance partInstance in Parts)
        {
            if (partInstance.Part == part)
            {
                return partInstance.Instance;
            }
        }
        return null;
    }

    public GameObject.Class ObjectClass;
    public SystemId System;
    public PhysicsBody? Physical;
    public PhysicsBody RequiredPhysical => Physical ?? throw new InvalidOperationException("The object is not in the physics simulation.");
    public PhysicsArchetype.Part? SurfaceExtents;
    public PhysicsShape? Multipart;
    public PhysicsSystem.ObjectController? Controller;
    public List<GameObject.PartInstance> Parts = [];
    public uint AnimTechnique;
    public List<PhysicsSystem.Phantom> Phantoms = [];
    public PhysicsSystem.CollisionStateManager? CollisionStateManager;
    public PhysicsSystem.CollisionStateManager RequiredCollisionStateManager => CollisionStateManager ?? throw new InvalidOperationException("The object has no collision states.");
    public Archetype.Root? archetype;
    public uint ReferenceCount;

    public LinkedSpaceObject? ServerWrapper;

    public LinkedSpaceObject? ClientWrapper;

    protected GameObject(GameObject.Class objectClass = GameObject.Class.Object)
    {
        ObjectClass = objectClass;
        AnimTechnique = AnimOwnObject;
    }

    protected override void Destruct()
    {
        ClassList(ObjectClass).Remove(this);

        if (Instance != null)
        {
            Instance?.Destroy();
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

    public static GameObject Alloc(GameObject.Class objectClass)
    {
        GameObject @object;
        switch (objectClass)
        {
            case GameObject.Class.Object:
                @object = new GameObject(GameObject.Class.Object);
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
                throw new ArgumentOutOfRangeException(nameof(objectClass));
        }
        @object.ReferenceCount++;
        ClassList(objectClass).AddLast(@object);
        return @object;
    }

    public static GameObject? Find(ObjectId id, GameObject.Class objectClass)
    {
        foreach (GameObject @object in ClassList(objectClass))
        {
            if (@object is SimpleObject simple && simple.GetId() == id)
            {
                @object.AddReference();
                return @object;
            }
        }
        return null;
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

    public override void DestroyInstance()
    {
        Instance = null;
        if (ReferenceCount == 1)
        {
            ReferenceCount = 0;
            Delete();
            return;
        }
    }

    public virtual void Open(Archetype.Root root)
    {
        root.Load();
        archetype = root;
    }

    public virtual int Update(float delta, UpdateLevel level)
    {
        if (Physical != null && CollisionStateManager != null)
        {
            CollisionStateManager.Update();
        }
        return 0;
    }

    public Archetype.Root GetArchetype()
    {
        return archetype ?? throw new InvalidOperationException("The object has no archetype.");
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
        List<GameObject> objects = [this];
        CollectAttached(this, Instance, objects);

        foreach (GameObject? @object in objects)
        {
            if (@object.Physical != null)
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
        float radius = -1.0f;
        center = default;
        Instance?.GetBoundingSphere(out radius, out center);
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
        return GetArchetype().Mass;
    }

    public virtual void BeamObject(in Vector position, in Matrix3 orientation, bool wake)
    {
        PhysicsSystem.BeamWithChildren(this, position, orientation, wake);
    }

    internal static LinkedList<GameObject> s_objectList = [];

    internal static LinkedList<GameObject> s_shipList = [];

    internal static LinkedList<GameObject> s_beamList = [];

    internal static LinkedList<GameObject> s_guidedList = [];

    internal static LinkedList<GameObject> s_lootList = [];

    internal static LinkedList<GameObject> s_mineList = [];

    internal static LinkedList<GameObject> s_countermeasureList = [];

    internal static LinkedList<GameObject> s_solarList = [];

    internal static LinkedList<GameObject> s_asteroidList = [];

    internal static LinkedList<GameObject> s_dynamicAsteroidList = [];

    internal static LinkedList<GameObject> s_equipmentList = [];

    internal static LinkedList<GameObject> ClassList(GameObject.Class objectClass)
    {
        switch (objectClass)
        {
            case GameObject.Class.Object:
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
                throw new ArgumentOutOfRangeException(nameof(objectClass));
        }
    }

    internal static void CollectAttached(GameObject? @object, EngineInstance? instance, List<GameObject> objects)
    {
        if (instance == null)
        {
            return;
        }
        foreach (EngineInstance child in instance.Children)
        {
            GameObject childObject = Hierarchy.RequireObject(child);
            if (childObject != @object)
            {
                if (!objects.Contains(childObject))
                {
                    objects.Add(childObject);
                }
                CollectAttached(childObject, childObject.Instance, objects);
            }
            else
            {
                CollectAttached(@object, child, objects);
            }
        }
    }
}
