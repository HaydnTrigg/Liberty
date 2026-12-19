using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class CollisionGroupInstance
{
    public ushort GetId()
    {
        return Group.Id;
    }

    public bool IsDead()
    {
        return State == CollisionGroupStatus.Dead || State == CollisionGroupStatus.Destroyed;
    }

    public bool IsDestroyed()
    {
        return State == CollisionGroupStatus.Destroyed;
    }

    public EquippedObject Owner;
    public Archetype.CollisionGroup Group;
    public EngineInstance? RootInstance;
    public float HitPoints;
    public CollisionGroupStatus State;
    public DamageEntry.SubObjectFate Fate;
    public GameObject? DebrisObject;
    public bool SphereCached;
    public float SphereRadius;
    public Vector SphereCenter;

    public CollisionGroupInstance(Archetype.CollisionGroup group, EquippedObject owner)
    {
        Owner = owner;
        Group = group;
        Fate = DamageEntry.SubObjectFate.Alive;
        RootInstance = Hierarchy.FindChild(Owner.Instance, Group.Part.GetString());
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
        return (float)Group.HitPoints;
    }

    public void SetHitPoints(float hitPoints)
    {
        float previousHitPoints = HitPoints;
        HitPoints = hitPoints;
        if (hitPoints > 0.0f && hitPoints < previousHitPoints)
        {
            Owner.Notify(new CollisionGroupDamagedNotification(this));
        }
    }

    public float GetHitPoints()
    {
        return HitPoints;
    }

    public float GetRelativeHealth()
    {
        return GetHitPoints() / Group.HitPoints;
    }

    public void SetRelativeHealth(float health)
    {
        HitPoints = Group.HitPoints * health;
    }

    public void GetCollisionGroupState(ref CollisionGroupState state)
    {
        state.Id = Group.Id;
        state.Health = GetRelativeHealth();
    }

    public EngineInstance? GetRootInstance()
    {
        if (State != CollisionGroupStatus.Destroyed)
        {
            return RootInstance;
        }
        return null;
    }

    public bool IsInstanceInGroup(EngineInstance? instance)
    {
        if (State != CollisionGroupStatus.Destroyed)
        {
            return Hierarchy.IsDescendant(RootInstance, instance);
        }
        return false;
    }

    public int InstanceDepthInGroup(EngineInstance? instance)
    {
        if (State != CollisionGroupStatus.Destroyed)
        {
            return Hierarchy.GetDepth(RootInstance, instance);
        }
        return -1;
    }

    public void Kill(DamageEntry.SubObjectFate how)
    {
        State = CollisionGroupStatus.Dead;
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
        if (State == CollisionGroupStatus.Destroyed || RootInstance == null)
        {
            return false;
        }
        velocity = PhysicsSystem.GetVelocity(Hierarchy.RequireObject(RootInstance));
        return true;
    }

    public bool GetCenterOfMass(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);

        EngineInstance? root = GetRootInstance();
        if (root == null)
        {
            return false;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            GetBoundingSphere(root, ref SphereRadius, ref SphereCenter);
        }
        center = root.Transform.RotateTranslate(SphereCenter);
        return true;
    }

    public void GetRadius(ref float radius)
    {
        radius = 0.0f;
        if (State == CollisionGroupStatus.Destroyed || RootInstance == null)
        {
            return;
        }
        if (!SphereCached)
        {
            SphereCached = true;
            GetBoundingSphere(RootInstance, ref SphereRadius, ref SphereCenter);
        }
        radius = SphereRadius;
    }

    protected internal void Destroy()
    {
        if (Group.Separable && RootInstance != null)
        {
            AttachDamageObjects(Owner, Group.ParentDamageObjects);

            if (Fate == DamageEntry.SubObjectFate.Debris)
            {
                Vector parentImpulse = default;
                Vector groupImpulse = default;
                Vector point = default;
                ExplosiveImpulses.Compute(RootInstance, ref parentImpulse, ref groupImpulse, ref point);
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
                parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner.Id);

                DebrisObject = PhysicsSystem.DetachPart(RootInstance, parameters);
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
                    Owner.Notify(new CollisionGroupDetachedNotification(this));
                }
            }
            else if (Fate == DamageEntry.SubObjectFate.Disappear || Fate == DamageEntry.SubObjectFate.Loot || Fate == DamageEntry.SubObjectFate.LootSilent)
            {
                Owner.Notify(new CollisionGroupVanishedNotification(this));
                PhysicsSystem.DestroyPart(RootInstance);
            }
            RootInstance = null;
        }
        State = CollisionGroupStatus.Destroyed;
    }

    public ref readonly CacheString Name()
    {
        return ref Group.Part;
    }

    public CollisionGroupType GetCollisionGroupType()
    {
        return Group.Type;
    }

    public bool IsEngine()
    {
        return Group.Type is >= CollisionGroupType.Engine and <= CollisionGroupType.BottomEngine;
    }

    public bool DestroysParent()
    {
        return Group.DestroyParent;
    }

    public bool IsRootHealthProxy()
    {
        return Group.RootHealthProxy;
    }

    public ref readonly IdString ExplosionTypeName()
    {
        return ref Group.SeparationExplosion;
    }

    public ref readonly IdString DebrisTypeName()
    {
        return ref Group.DebrisType;
    }

    public Archetype.FuseIgnitionList FuseIgnitions()
    {
        return Group.Fuses;
    }

    public EquipType LinkedEquipmentType()
    {
        return Group.LinkedEquipmentType;
    }

    public float LinkedEquipmentDamage()
    {
        return Group.LinkedEquipmentDamage;
    }

    public float ExplosionResistance()
    {
        return Group.ExplosionResistance;
    }

    protected internal void GetBoundingSphere(EngineInstance root, ref float radius, ref Vector center)
    {
        float rootRadius;
        Vector rootCenter;
        root.GetBoundingSphere(out rootRadius, out rootCenter, recurse: false);
        Transform rootTransform = root.Transform;
        rootCenter = rootTransform.RotateTranslate(rootCenter);

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;

        List<Geometry.Sphere> spheres = [];
        foreach (EngineInstance child in root.Descendants)
        {
            if (Owner.InstanceToSubObjectId(child) != Group.Id)
            {
                continue;
            }

            float childRadius = 0.0f;
            Vector childCenter;
            child.GetBoundingSphere(out childRadius, out childCenter, recurse: false);

            Geometry.Sphere sphere = new();
            sphere.Center = child.Transform.RotateTranslate(childCenter);
            sphere.Radius = childRadius;
            spheres.Add(sphere);

            minX = Math.Min(minX, sphere.Center.X - sphere.Radius);
            maxX = Math.Max(maxX, sphere.Center.X + sphere.Radius);
            minY = Math.Min(minY, sphere.Center.Y - sphere.Radius);
            maxY = Math.Max(maxY, sphere.Center.Y + sphere.Radius);
            minZ = Math.Min(minZ, sphere.Center.Z - sphere.Radius);
            maxZ = Math.Max(maxZ, sphere.Center.Z + sphere.Radius);
        }

        center = new Vector(maxX + minX, maxY + minY, maxZ + minZ) * 0.5f;
        radius = Math.Max(Math.Max(maxX - minX, maxY - minY), maxZ - minZ) * 0.5f;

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

    protected internal void AttachDamageObjects(GameObject @object, Archetype.DamageObjectInfoList list)
    {
        foreach (var entry in list)
        {
            EngineInstance? parent = null;
            HardpointInfo hardpoint = default;
            if (!Hierarchy.FindHardpointInParentSpace(@object.Instance, entry.Hardpoint.GetString(), ref parent, ref hardpoint) ||
                Owner.IsDamagedObjectAttached(entry.Hardpoint))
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

            GameObject damageObject = GameObject.Alloc(GameObject.Class.Object);
            archetype.CreateInstance(damageObject);
            damageObject.Open(archetype);
            if (EngineHost.Engine.Hardpoints.Connect(parent, PartName.FromName(entry.Hardpoint.GetString()), damageObject.Instance,
                PartName.FromName("DpConnect")) == HardpointConnectResult.Ok)
            {
                damageObject.Instance?.UpdateJoints();

                PhysicsSystem.CreateParameters parameters = new();
                parameters.Unmovable = false;
                parameters.Mass = archetype.Mass;
                parameters.CollisionState = true;
                parameters.System = Owner.System;
                parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(@object);
                PhysicsSystem.MakePhysical(damageObject, parameters);
                PhysicsSystem.Attach(@object, damageObject);
            }
            archetype.Release();
        }
    }

    protected internal void LoadDamageObjects()
    {
        LoadDamageObjectArchetypes(Group.ParentDamageObjects, true);
        LoadDamageObjectArchetypes(Group.GroupDamageObjects, true);
    }

    protected internal void FreeDamageObjects()
    {
        LoadDamageObjectArchetypes(Group.ParentDamageObjects, false);
        LoadDamageObjectArchetypes(Group.GroupDamageObjects, false);
    }

    internal static void LoadDamageObjectArchetypes(Archetype.DamageObjectInfoList list, bool load)
    {
        foreach (var entry in list)
        {
            Archetype.Root? archetype = Archetype.GetSimple(new ArchetypeId(entry.ArchetypeNickname.GetId()));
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
