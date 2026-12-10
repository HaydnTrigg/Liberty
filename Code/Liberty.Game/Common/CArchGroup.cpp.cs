
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CArchGroup_cpp;

public partial class CArchGroup
{
    public CArchGroup(Archetype.CollisionGroup desc, CEqObj? eqObj)
    {
        owner = eqObj;
        group = desc;
        rootIndex = -1;
        hitPoints = 0.0f;
        unknown10 = 1;
        state = STATE_ALIVE;
        fate = DamageEntry.SubObjFate.SOF_ALIVE;
        destroyedObj = null;
        sphereCached = false;
        sphereRadius = 0.0f;
        sphereCenter = new Vector(0.0f, 0.0f, 0.0f);
        rootIndex = FindChild(owner!.get_index(), group.obj.get_string());
        hitPoints = (float)group.hitPts;
        LoadDamageObjs();
    }

    protected virtual void Destruct()
    {
        if (destroyedObj != null)
        {
            destroyedObj.Release();
        }
        FreeDamageObjs();
    }

    public void Delete() => Destruct();

    public float GetMaxHitPoints()
    {
        return (float)group!.hitPts;
    }

    public void SetHitPoints(float hit_points)
    {
        float old = hitPoints;
        hitPoints = hit_points;
        if (hit_points > 0.0f && hit_points < old)
        {
            owner!.notify(INotify.Event.ARCH_GROUP_DAMAGED, this);
        }
    }

    public float GetHitPoints()
    {
        return hitPoints;
    }

    public float GetRelativeHealth()
    {
        return GetHitPoints() / group!.hitPts;
    }

    public void SetRelativeHealth(float health)
    {
        hitPoints = group!.hitPts * health;
    }

    public void GetCollisionGroupDesc(ref CollisionGroupDesc desc)
    {
        desc.id = group!.id;
        desc.health = GetRelativeHealth();
    }

    public DamageEntry.SubObjFate GetFate()
    {
        return fate;
    }

    public int GetRootIndex()
    {
        if (state != STATE_DESTROYED)
        {
            return rootIndex;
        }
        return -1;
    }

    public bool IsInstInGroup(int instance)
    {
        if (state != STATE_DESTROYED)
        {
            return IsDescendant(rootIndex, instance);
        }
        return false;
    }

    public int InstDepthInGroup(int instance)
    {
        if (state != STATE_DESTROYED)
        {
            return Hierarchy.GetDepth(rootIndex, instance);
        }
        return -1;
    }

    public void Kill(DamageEntry.SubObjFate how)
    {
        state = STATE_DEAD;
        fate = how;
    }

    public CObject? RetreiveDestroyedObj()
    {
        CObject? @object = destroyedObj;
        destroyedObj = null;
        return @object;
    }

    public bool GetVelocity(ref Vector velocity)
    {
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        if (state == STATE_DESTROYED || rootIndex == -1)
        {
            return false;
        }
        velocity = PhySys.GetVelocity((CObject?)DALib.Engine.GetUserObject(rootIndex));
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
        if (!sphereCached)
        {
            sphereCached = true;
            GetBoundingSphere(ref sphereRadius, ref sphereCenter);
        }
        center = DALib.Engine.GetTransform(root).RotateTranslate(sphereCenter);
        return true;
    }

    public bool GetRadius(ref float radius)
    {
        radius = 0.0f;
        if (state == STATE_DESTROYED || rootIndex == -1)
        {
            return false;
        }
        if (!sphereCached)
        {
            sphereCached = true;
            GetBoundingSphere(ref sphereRadius, ref sphereCenter);
        }
        radius = sphereRadius;
        return true;
    }

    protected internal void Destroy()
    {
        if (group!.separable && rootIndex != -1)
        {
            AttachDamageObjs(owner, group.parentDmgObjs);

            if (fate == DamageEntry.SubObjFate.SOF_DEBRIS)
            {
                Vector parentImpulse = default;
                Vector groupImpulse = default;
                Vector point = default;
                ComputeExplosiveImpulses(rootIndex, ref parentImpulse, ref groupImpulse, ref point);
                parentImpulse *= group.parentImpulse;
                groupImpulse *= group.childImpulse;

                PhySys.DetachParms parms = new();
                parms.mass = group.mass;
                if (group.hasRotationInertia)
                {
                    parms.inertia = group.rotationInertia;
                    parms.hasInertia = true;
                }
                parms.linearDamping = 0.0f;
                parms.angularDamping = new Vector(0.0f, 0.0f, 0.0f);
                parms.collisionGroup = CRuntime._itoa((int)owner!.id, 24);

                destroyedObj = PhySys.DetachPart(rootIndex, parms);
                if (destroyedObj != null)
                {
                    AttachDamageObjs(destroyedObj, group.groupDmgObjs);
                    if (destroyedObj.physical != null)
                    {
                        PhySys.AddImpulseAtPoint(destroyedObj, groupImpulse, point);
                    }
                    if (owner.physical != null)
                    {
                        PhySys.AddImpulseAtPoint(owner, parentImpulse, point);
                    }
                    owner.notify(INotify.Event.ARCH_GROUP_DETACHED, this);
                }
            }
            else if (fate == DamageEntry.SubObjFate.SOF_DISAPPEAR || fate == DamageEntry.SubObjFate.SOF_LOOT || fate == DamageEntry.SubObjFate.SOF_LOOT_SILENT)
            {
                owner!.notify(INotify.Event.ARCH_GROUP_VANISHED, this);
                PhySys.DestroyPart(rootIndex);
            }
            rootIndex = -1;
        }
        state = STATE_DESTROYED;
    }

    public ref readonly CacheString Name()
    {
        return ref group!.obj;
    }

    public uint GetCollisionGroupType()
    {
        return group!.type;
    }

    public bool Separable()
    {
        return group!.separable;
    }

    public bool DestroysParent()
    {
        return group!.destroyParent;
    }

    public bool IsRootHealthProxy()
    {
        return group!.rootHealthProxy;
    }

    public ref readonly ID_String ExplosionTypeName()
    {
        return ref group!.separationExplosion;
    }

    public ref readonly ID_String DebrisTypeName()
    {
        return ref group!.debrisType;
    }

    public float ExplosionParentImpulse()
    {
        return group!.parentImpulse;
    }

    public float ExplosionGroupImpulse()
    {
        return group!.childImpulse;
    }

    public Archetype.DamageObjInfoList ParentDamageObjs()
    {
        return group!.parentDmgObjs;
    }

    public Archetype.DamageObjInfoList GroupDamageObjs()
    {
        return group!.groupDmgObjs;
    }

    public Archetype.FuseIgnitionList FuseIgnitions()
    {
        return group!.fuses;
    }

    public uint LinkedEquipmentType()
    {
        return group!.linkedEquipType;
    }

    public float LinkedEquipmentDamage()
    {
        return group!.linkedEquipDamage;
    }

    public float ExplosionResistance()
    {
        return group!.explosionResistance;
    }

    protected internal void GetBoundingSphere(ref float radius, ref Vector center)
    {
        int root = GetRootIndex();

        float rootRadius;
        Vector rootCenter;
        DALib.Engine.GetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out rootRadius, out rootCenter);
        Transform rootTransform = DALib.Engine.GetTransform(root);
        rootCenter = rootTransform.RotateTranslate(rootCenter);

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;

        StdVector<Geometry.Sphere> spheres = new();
        for (int child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, -1); child != -1;
            child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            if (owner!.inst_to_subobj_id(child) != group!.id)
            {
                continue;
            }

            float childRadius = 0.0f;
            Vector childCenter;
            DALib.Engine.GetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out childRadius, out childCenter);

            Geometry.Sphere sphere = new();
            sphere.center = DALib.Engine.GetTransform(child).RotateTranslate(childCenter);
            sphere.radius = childRadius;
            spheres.push_back(sphere);

            minX = global::System.Math.Min(minX, sphere.center.X - sphere.radius);
            maxX = global::System.Math.Max(maxX, sphere.center.X + sphere.radius);
            minY = global::System.Math.Min(minY, sphere.center.Y - sphere.radius);
            maxY = global::System.Math.Max(maxY, sphere.center.Y + sphere.radius);
            minZ = global::System.Math.Min(minZ, sphere.center.Z - sphere.radius);
            maxZ = global::System.Math.Max(maxZ, sphere.center.Z + sphere.radius);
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
            reach = (sphere.center - center).Magnitude() + sphere.radius;
            if (reach > radius)
            {
                radius = reach;
            }
        }
        center = rootTransform.InverseRotateTranslate(center);
    }

    protected internal void AttachDamageObjs(CObject? @object, Archetype.DamageObjInfoList list)
    {
        foreach (var info in list)
        {
            int parent = default;
            global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
            if (!FindHardpoint_PS(@object!.get_index(), info.dmgHp.get_string(), ref parent, ref hardpoint) ||
                owner!.is_damaged_obj_attached(info.dmgHp))
            {
                continue;
            }

            Archetype.Root? archetype = Archetype.GetSimpleByName(info.dmgObj);
            if (archetype == null)
            {
                continue;
            }

            owner.attaching_damaged_obj(info.dmgHp);
            archetype.load();
            if (archetype.cliObj != null)
            {
                archetype.cliObj.load(false);
            }

            CObject? damageObj = CObject.Alloc(CObject.Class.COBJECT_MASK);
            archetype.create_instance(damageObj);
            damageObj!.open(archetype);
            if (DALib.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.Of(info.dmgHp.get_string()), damageObj.get_index(),
                global::Liberty.Engine.Scene.PartName.Of("DpConnect")) == 0)
            {
                DALib.Engine.UpdateInstance(damageObj.get_index(), global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

                PhySys.CreateParms parms = new();
                parms.unmoveable = false;
                parms.mass = archetype.mass;
                parms.collisionState = true;
                parms.system = owner.system;
                parms.collisionGroup = PhySys.GetCollisionGroup(@object)!;
                PhySys.BuildIVP_Real(damageObj, parms);
                PhySys.Attach(@object, damageObj);
            }
            archetype.Release();
        }
    }

    protected internal void LoadDamageObjs()
    {
        LoadDamageObjArchetypes(group!.parentDmgObjs, true);
        LoadDamageObjArchetypes(group.groupDmgObjs, true);
    }

    protected internal void FreeDamageObjs()
    {
        LoadDamageObjArchetypes(group!.parentDmgObjs, false);
        LoadDamageObjArchetypes(group.groupDmgObjs, false);
    }
}

internal static partial class CArchGroup_cpp
{
    internal const int STATE_ALIVE = 1;
    internal const int STATE_DEAD = 2;
    internal const int STATE_DESTROYED = 3;

    internal static void LoadDamageObjArchetypes(Archetype.DamageObjInfoList list, bool load)
    {
        foreach (var info in list)
        {
            Archetype.Root? archetype = Archetype.GetSimple(info.dmgObj.get_id());
            if (archetype == null)
            {
                continue;
            }
            if (load)
            {
                archetype.load();
            }
            else
            {
                archetype.Release();
            }
        }
    }
}
