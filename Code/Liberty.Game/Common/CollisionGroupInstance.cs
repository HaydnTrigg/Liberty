using System.Collections.Generic;

namespace Liberty.Game.Common;

public class CollisionGroupInstance
{
    public ushort GetId()
    {
        return Group!.Id;
    }

    public bool IsDead()
    {
        return State == StateDead || State == StateDestroyed;
    }

    public bool IsDestroyed()
    {
        return State == StateDestroyed;
    }

    public EquippedObject? Owner;
    public Archetype.CollisionGroup? Group;
    public int RootIndex;
    public float HitPoints;
    public int State;
    public DamageEntry.SubObjectFate Fate;
    public GameObject? DebrisObject;
    public bool SphereCached;
    public float SphereRadius;
    public Vector SphereCenter;

    public CollisionGroupInstance(Archetype.CollisionGroup group, EquippedObject? owner)
    {
        Owner = owner;
        Group = group;
        RootIndex = -1;
        HitPoints = 0.0f;
        State = StateAlive;
        Fate = DamageEntry.SubObjectFate.Alive;
        DebrisObject = null;
        SphereCached = false;
        SphereRadius = 0.0f;
        SphereCenter = new Vector(0.0f, 0.0f, 0.0f);
        RootIndex = Hierarchy.FindChild(Owner!.GetIndex(), Group.Part.GetString());
        HitPoints = (float)Group.HitPoints;
        LoadDamageObjects();
    }

    protected virtual void Destruct()
    {
        if (DebrisObject != null)
        {
            DebrisObject.Release();
        }
        FreeDamageObjects();
    }

    public void Delete() => Destruct();

    public float GetMaxHitPoints()
    {
        return (float)Group!.HitPoints;
    }

    public void SetHitPoints(float hitPoints)
    {
        float previousHitPoints = HitPoints;
        HitPoints = hitPoints;
        if (hitPoints > 0.0f && hitPoints < previousHitPoints)
        {
            Owner!.Notify(INotify.Event.CollisionGroupDamaged, this);
        }
    }

    public float GetHitPoints()
    {
        return HitPoints;
    }

    public float GetRelativeHealth()
    {
        return GetHitPoints() / Group!.HitPoints;
    }

    public void SetRelativeHealth(float health)
    {
        HitPoints = Group!.HitPoints * health;
    }

    public void GetCollisionGroupState(ref CollisionGroupState state)
    {
        state.Id = Group!.Id;
        state.Health = GetRelativeHealth();
    }

    public int GetRootIndex()
    {
        if (State != StateDestroyed)
        {
            return RootIndex;
        }
        return -1;
    }

    public bool IsInstanceInGroup(int instance)
    {
        if (State != StateDestroyed)
        {
            return Hierarchy.IsDescendant(RootIndex, instance);
        }
        return false;
    }

    public int InstanceDepthInGroup(int instance)
    {
        if (State != StateDestroyed)
        {
            return Hierarchy.GetDepth(RootIndex, instance);
        }
        return -1;
    }

    public void Kill(DamageEntry.SubObjectFate how)
    {
        State = StateDead;
        Fate = how;
    }

    public GameObject? TakeDebrisObject()
    {
        GameObject? @object = DebrisObject;
        DebrisObject = null;
        return @object;
    }

    public bool GetVelocity(ref Vector velocity)
    {
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        if (State == StateDestroyed || RootIndex == -1)
        {
            return false;
        }
        velocity = PhysicsSystem.GetVelocity((GameObject?)EngineHost.Engine.GetUserObject(RootIndex));
        return true;
    }

    public bool GetCenterOfMass(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);

        int root = GetRootIndex();
        if (root == -1)
        {
            return false;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            GetBoundingSphere(ref SphereRadius, ref SphereCenter);
        }
        center = EngineHost.Engine.GetTransform(root).RotateTranslate(SphereCenter);
        return true;
    }

    public void GetRadius(ref float radius)
    {
        radius = 0.0f;
        if (State == StateDestroyed || RootIndex == -1)
        {
            return;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            GetBoundingSphere(ref SphereRadius, ref SphereCenter);
        }
        radius = SphereRadius;
    }

    protected internal void Destroy()
    {
        if (Group!.Separable && RootIndex != -1)
        {
            AttachDamageObjects(Owner, Group.ParentDamageObjects);

            if (Fate == DamageEntry.SubObjectFate.Debris)
            {
                Vector parentImpulse = default;
                Vector groupImpulse = default;
                Vector point = default;
                ExplosiveImpulses.Compute(RootIndex, ref parentImpulse, ref groupImpulse, ref point);
                parentImpulse *= Group.ParentImpulse;
                groupImpulse *= Group.ChildImpulse;

                PhysicsSystem.DetachParameters parameters = new();
                parameters.Mass = Group.Mass;
                if (Group.HasRotationInertia)
                {
                    parameters.Inertia = Group.RotationInertia;
                    parameters.HasInertia = true;
                }
                parameters.LinearDamping = 0.0f;
                parameters.AngularDamping = new Vector(0.0f, 0.0f, 0.0f);
                parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner!.Id);

                DebrisObject = PhysicsSystem.DetachPart(RootIndex, parameters);
                if (DebrisObject != null)
                {
                    AttachDamageObjects(DebrisObject, Group.GroupDamageObjects);
                    if (DebrisObject.Physical != null)
                    {
                        PhysicsSystem.AddImpulseAtPoint(DebrisObject, groupImpulse, point);
                    }
                    if (Owner.Physical != null)
                    {
                        PhysicsSystem.AddImpulseAtPoint(Owner, parentImpulse, point);
                    }
                    Owner.Notify(INotify.Event.CollisionGroupDetached, this);
                }
            }
            else if (Fate == DamageEntry.SubObjectFate.Disappear || Fate == DamageEntry.SubObjectFate.Loot || Fate == DamageEntry.SubObjectFate.LootSilent)
            {
                Owner!.Notify(INotify.Event.CollisionGroupVanished, this);
                PhysicsSystem.DestroyPart(RootIndex);
            }
            RootIndex = -1;
        }
        State = StateDestroyed;
    }

    public ref readonly CacheString Name()
    {
        return ref Group!.Part;
    }

    public uint GetCollisionGroupType()
    {
        return Group!.Type;
    }

    public bool DestroysParent()
    {
        return Group!.DestroyParent;
    }

    public bool IsRootHealthProxy()
    {
        return Group!.RootHealthProxy;
    }

    public ref readonly IdString ExplosionTypeName()
    {
        return ref Group!.SeparationExplosion;
    }

    public ref readonly IdString DebrisTypeName()
    {
        return ref Group!.DebrisType;
    }

    public Archetype.FuseIgnitionList FuseIgnitions()
    {
        return Group!.Fuses;
    }

    public uint LinkedEquipmentType()
    {
        return Group!.LinkedEquipmentType;
    }

    public float LinkedEquipmentDamage()
    {
        return Group!.LinkedEquipmentDamage;
    }

    public float ExplosionResistance()
    {
        return Group!.ExplosionResistance;
    }

    protected internal void GetBoundingSphere(ref float radius, ref Vector center)
    {
        int root = GetRootIndex();

        float rootRadius;
        Vector rootCenter;
        EngineHost.Engine.GetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out rootRadius, out rootCenter);
        Transform rootTransform = EngineHost.Engine.GetTransform(root);
        rootCenter = rootTransform.RotateTranslate(rootCenter);

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;

        List<Geometry.Sphere> spheres = [];
        for (int child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, -1); child != -1;
            child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            if (Owner!.InstanceToSubObjectId(child) != Group!.Id)
            {
                continue;
            }

            float childRadius = 0.0f;
            Vector childCenter;
            EngineHost.Engine.GetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out childRadius, out childCenter);

            Geometry.Sphere sphere = new();
            sphere.Center = EngineHost.Engine.GetTransform(child).RotateTranslate(childCenter);
            sphere.Radius = childRadius;
            spheres.Add(sphere);

            minX = global::System.Math.Min(minX, sphere.Center.X - sphere.Radius);
            maxX = global::System.Math.Max(maxX, sphere.Center.X + sphere.Radius);
            minY = global::System.Math.Min(minY, sphere.Center.Y - sphere.Radius);
            maxY = global::System.Math.Max(maxY, sphere.Center.Y + sphere.Radius);
            minZ = global::System.Math.Min(minZ, sphere.Center.Z - sphere.Radius);
            maxZ = global::System.Math.Max(maxZ, sphere.Center.Z + sphere.Radius);
        }

        center = new Vector(maxX + minX, maxY + minY, maxZ + minZ) * 0.5f;
        radius = global::System.Math.Max(global::System.Math.Max(maxX - minX, maxY - minY), maxZ - minZ) * 0.5f;

        float reach = (center - rootCenter).Magnitude() + rootRadius;
        if (reach > radius)
        {
            radius = reach;
        }
        foreach (var sphere in spheres)
        {
            reach = (sphere.Center - center).Magnitude() + sphere.Radius;
            if (reach > radius)
            {
                radius = reach;
            }
        }
        center = rootTransform.InverseRotateTranslate(center);
    }

    protected internal void AttachDamageObjects(GameObject? @object, Archetype.DamageObjectInfoList list)
    {
        foreach (var entry in list)
        {
            int parent = default;
            global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
            if (!Hierarchy.FindHardpointInParentSpace(@object!.GetIndex(), entry.Hardpoint.GetString(), ref parent, ref hardpoint) ||
                Owner!.IsDamagedObjectAttached(entry.Hardpoint))
            {
                continue;
            }

            Archetype.Root? archetype = Archetype.GetSimpleByName(entry.ArchetypeNickname);
            if (archetype == null)
            {
                continue;
            }

            Owner.AttachingDamagedObject(entry.Hardpoint);
            archetype.Load();
            if (archetype.ClientObject != null)
            {
                archetype.ClientObject.Load();
            }

            GameObject? damageObject = GameObject.Alloc(GameObject.Class.ObjectMask);
            archetype.CreateInstance(damageObject);
            damageObject!.Open(archetype);
            if (EngineHost.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.FromName(entry.Hardpoint.GetString()), damageObject.GetIndex(),
                global::Liberty.Engine.Scene.PartName.FromName("DpConnect")) == 0)
            {
                EngineHost.Engine.UpdateInstance(damageObject.GetIndex(), global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

                PhysicsSystem.CreateParameters parameters = new();
                parameters.Unmovable = false;
                parameters.Mass = archetype.Mass;
                parameters.CollisionState = true;
                parameters.System = Owner.System;
                parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(@object)!;
                PhysicsSystem.MakePhysical(damageObject, parameters);
                PhysicsSystem.Attach(@object, damageObject);
            }
            archetype.Release();
        }
    }

    protected internal void LoadDamageObjects()
    {
        LoadDamageObjectArchetypes(Group!.ParentDamageObjects, true);
        LoadDamageObjectArchetypes(Group.GroupDamageObjects, true);
    }

    protected internal void FreeDamageObjects()
    {
        LoadDamageObjectArchetypes(Group!.ParentDamageObjects, false);
        LoadDamageObjectArchetypes(Group.GroupDamageObjects, false);
    }

    internal const int StateAlive = 1;

    internal const int StateDead = 2;

    internal const int StateDestroyed = 3;

    internal static void LoadDamageObjectArchetypes(Archetype.DamageObjectInfoList list, bool load)
    {
        foreach (var entry in list)
        {
            Archetype.Root? archetype = Archetype.GetSimple(entry.ArchetypeNickname.GetId());
            if (archetype == null)
            {
                continue;
            }
            if (load)
            {
                archetype.Load();
            }
            else
            {
                archetype.Release();
            }
        }
    }
}
