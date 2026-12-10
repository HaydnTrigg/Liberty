
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CAttachedEquip_cpp;

public partial class CAttachedEquip
{
    public CAttachedEquip(uint type, CEqObj? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        attachment = null;
        debris_object = null;
        hit_points = 0.0f;
        fate = DamageEntry.SubObjFate.SOF_DESTROYED;
        sphere_cached = false;
        sphere_radius = 0.0f;
        sphere_centre = new Vector(0.0f, 0.0f, 0.0f);
        this.archetype!.load();
        hit_points = base.GetMaxHitPoints();
    }

    protected override void Destruct()
    {
        if (debris_object != null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Common/CAttachedEquip.cpp", 141,
                "Deleting equipment with un-retrieved debris object!");
            debris_object.Release();
            debris_object = null;
        }
        attachment?.Delete();
        archetype!.Release();
        base.Destruct();
    }

    public new static CAttachedEquip? cast(CEquip? equip)
    {
        if (equip != null && (equip.GetType() & ATTACHED_TYPES) != 0)
        {
            return (CAttachedEquip)equip;
        }
        return null;
    }

    public Archetype.AttachedEquipment? AttachedEquipArch()
    {
        return (Archetype.AttachedEquipment?)archetype;
    }

    public virtual int GetToughness()
    {
        return AttachedEquipArch()!.toughness;
    }

    public override bool Update(float delta, uint flags)
    {
        if (IsDestroyed() && debris_object != null)
        {
            return true;
        }
        return base.Update(delta, flags);
    }

    public override float GetHitPoints()
    {
        return hit_points;
    }

    public override void SetHitPoints(float hit_pts)
    {
        hit_points = hit_pts;
        base.SetHitPoints(hit_pts);
    }

    public virtual void SetFate(DamageEntry.SubObjFate sub_obj_fate)
    {
        fate = sub_obj_fate;
    }

    public override bool IsConnected()
    {
        if (base.IsConnected() && attachment != null)
        {
            return attachment.GetRootIndex() != -1;
        }
        return false;
    }

    public override bool Connect(string? hardpoint)
    {
        bool result = base.Connect(hardpoint);
        if (result)
        {
            uint crc = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(hardpoint!));
            CObject? parent = (CObject?)DALib.Engine.GetUserObject(parent_connector);
            PhyArch.Part? part = parent!.surfaceExtents;
            if (part != null && part.hardpoints.contains(crc))
            {
                attachment = new CNonPhysAttachment();
            }
            else
            {
                attachment = new CPhysAttachment();
            }
            result = attachment.Connect(this);
        }
        return result;
    }

    protected override void Disconnect()
    {
        if (IsConnected())
        {
            if (fate == DamageEntry.SubObjFate.SOF_DEBRIS)
            {
                Vector parent_impulse = default;
                Vector child_impulse = default;
                Vector point = default;
                ComputeExplosiveImpulses(GetRootIndex(), ref parent_impulse, ref child_impulse, ref point);
                parent_impulse *= AttachedEquipArch()!.parentImpulse;
                child_impulse *= AttachedEquipArch()!.childImpulse;
                debris_object = attachment!.Disconnect(this, true);
                if (debris_object != null)
                {
                    debris_object.add_impulse(child_impulse, point);
                    owner!.notify(INotify.Event.EQUIP_DEBRIS, this);
                }
                owner!.add_impulse(parent_impulse, point);
            }
            else if (fate != DamageEntry.SubObjFate.SOF_DESTROYED)
            {
                owner!.notify(INotify.Event.EQUIP_DETACHED, this);
                attachment!.Disconnect(this, false);
                if (fate != DamageEntry.SubObjFate.SOF_DISAPPEAR && fate != DamageEntry.SubObjFate.SOF_LOOT)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Common/CAttachedEquip.cpp", 262,
                        "Disconnecting equipment with FATE_UNKNOWN, using FATE_DISAPPEAR");
                }
            }
            attachment!.Delete();
            attachment = null;
        }
        base.Disconnect();
    }

    public override bool GetVelocity(ref Vector velocity)
    {
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        if (IsConnected())
        {
            CObject? @object = attachment!.GetPhysicsOwner();
            if (@object != null)
            {
                velocity = @object.get_velocity();
                return true;
            }
        }
        return false;
    }

    public override bool GetCenterOfMass(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);
        if (!IsConnected())
        {
            return false;
        }
        if (!sphere_cached)
        {
            sphere_cached = true;
            ComputeBoundingSphere(ref sphere_radius, ref sphere_centre);
        }
        center = DALib.Engine.GetTransform(attachment!.GetRootIndex()) * sphere_centre;
        return true;
    }

    public virtual bool GetRadius(ref float radius)
    {
        if (!IsConnected())
        {
            return false;
        }
        if (!sphere_cached)
        {
            sphere_cached = true;
            ComputeBoundingSphere(ref sphere_radius, ref sphere_centre);
        }
        radius = sphere_radius;
        return true;
    }

    public virtual bool IsInstOnEquip(int instance)
    {
        if (instance == -1)
        {
            return false;
        }
        return instance == GetRootIndex() || IsDescendant(GetRootIndex(), instance);
    }

    public virtual int GetRootIndex()
    {
        if (IsConnected())
        {
            return attachment!.GetRootIndex();
        }
        return -1;
    }

    public CObject? GetPhysicsOwner()
    {
        if (IsConnected())
        {
            return attachment!.GetPhysicsOwner();
        }
        return null;
    }

    public CObject? RetrieveDebrisObject()
    {
        CObject? @object = debris_object;
        debris_object = null;
        return @object;
    }

    protected virtual void ComputeBoundingSphere(ref float radius, ref Vector center)
    {
        DALib.Engine.GetInstanceBoundingSphere(GetRootIndex(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
    }
}

public partial class CNonPhysAttachment
{
    public CNonPhysAttachment()
    {
        instance = -1;
        part = 0;
        listed = false;
    }

    public override int GetRootIndex()
    {
        return instance;
    }

    public override CObject? GetPhysicsOwner()
    {
        if (instance != -1)
        {
            return (CObject?)DALib.Engine.GetUserObject(instance);
        }
        return null;
    }

    public override void EnableCollisions(bool on)
    {
        if (on == listed || instance == -1)
        {
            return;
        }
        CObject? owner = GetPhysicsOwner();
        if (owner == null)
        {
            return;
        }
        if (on)
        {
            owner.parts.push_back(new CObject.PartInstance { part = part, inst = instance, shield = shield });
            listed = true;
        }
        else
        {
            for (StdVector<CObject.PartInstance>.Iterator it = owner.parts.begin(); it != owner.parts.end(); ++it)
            {
                if (instance == it.Value.inst)
                {
                    shield = it.Value.shield;
                    owner.parts.erase(it);
                    break;
                }
            }
            listed = false;
        }
    }

    public override bool Connect(CAttachedEquip? equipment)
    {
        instance = equipment!.EquipArch()!.create_instance(null);
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        if (instance == -1)
        {
            return false;
        }
        if (ConnectHardpoints(equipment.GetParentConnector(false), equipment.GetParentHPName().get_string(), instance,
            equipment.AttachedEquipArch()!.hpChild.get_string()) == null)
        {
            report_connect_failure(equipment);
            return false;
        }

        part = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(equipment.GetParentHPName().get_string()));
        CObject? owner = (CObject?)DALib.Engine.GetUserObject(equipment.GetParentConnector(false));
        DALib.Engine.SetUserObject(instance, owner);
        owner!.parts.push_back(new CObject.PartInstance { part = part, inst = instance, shield = false });
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, -1); child != -1;
            child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            DALib.Engine.SetUserObject(child, owner);
        }
        listed = true;
        return true;
    }

    public override CObject? Disconnect(CAttachedEquip? equipment, bool explode)
    {
        CObject? @object = null;
        CObject? owner = (CObject?)DALib.Engine.GetUserObject(instance);
        if (owner == null)
        {
            DALib.Engine.DestroyInstance(instance);
        }
        else if (explode)
        {
            for (StdVector<CObject.PartInstance>.Iterator it = owner.parts.begin(); it != owner.parts.end(); ++it)
            {
                if (part == it.Value.part)
                {
                    owner.parts.erase(it);
                    break;
                }
            }
            DALib.Engine.DestroyJoint(DALib.Engine.GetInstanceParent(instance), instance);
            @object = CObject.Alloc(CObject.Class.CEQUIPMENT_OBJECT);
            @object!.open(equipment!.EquipArch());
            DALib.Engine.SetInstanceHandler(instance, @object);

            PhySys.CreateParms parms = new();
            parms.collisionGroup = CRuntime._itoa((int)equipment.GetOwner()!.id, 24);
            parms.unmoveable = false;
            parms.animTechnique = 2;
            parms.system = owner.system;
            parms.mass = equipment.EquipArch()!.mass;
            if (equipment.EquipArch()!.hasRotationInertia)
            {
                parms.hasInertia = true;
                parms.momentOfInertia = equipment.EquipArch()!.rotationInertia;
            }
            parms.linearDamping = 0.0f;
            parms.angularDamping = new Vector(0.0f, 0.0f, 0.0f);
            parms.collisionState = true;
            PhySys.BuildIVP_Real(@object, parms);
            if (@object.physical != null)
            {
                PhySys.AddToVelocity(@object, PhySys.GetVelocity(owner));
            }
            else
            {
                report_physics_failure(equipment);
                @object.Release();
                @object = null;
            }
        }
        else
        {
            PhySys.DestroyPart(GetRootIndex());
        }
        instance = -1;
        part = 0;
        listed = false;
        return @object;
    }
}

public partial class CPhysAttachment
{
    public CPhysAttachment()
    {
        @object = null;
    }

    protected override void Destruct()
    {
        if (@object != null)
        {
            @object.Release();
        }
        base.Destruct();
    }

    public override int GetRootIndex()
    {
        if (@object != null)
        {
            return @object.get_index();
        }
        return -1;
    }

    public override CObject? GetPhysicsOwner()
    {
        return @object;
    }

    public override void EnableCollisions(bool on)
    {
        if (@object != null && PhySys.GetCollisionState(@object) != on)
        {
            PhySys.SetCollisionState(@object, on);
        }
    }

    public override bool Connect(CAttachedEquip? equipment)
    {
        CEqObj? owner = equipment!.GetOwner();
        @object = CObject.Alloc(CObject.Class.CEQUIPMENT_OBJECT);
        @object!.open(equipment.EquipArch());
        equipment.EquipArch()!.create_instance(@object);
        DALib.Engine.UpdateInstance(@object.get_index(), global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);

        bool connected = false;
        if (ConnectHardpoints(equipment.GetParentConnector(false), equipment.GetParentHPName().get_string(), @object.get_index(),
            equipment.AttachedEquipArch()!.hpChild.get_string()) != null)
        {
            PhySys.CreateParms parms = new();
            parms.collisionGroup = CRuntime._itoa((int)owner!.id, 24);
            parms.unmoveable = false;
            parms.animTechnique = 2;
            parms.system = owner.system;
            parms.collisionState = false;
            PhySys.BuildIVP_Real(@object, parms);
            if (@object.physical != null)
            {
                PhySys.Attach(owner, @object);
                @object.enable_collisions_r(true);
                connected = true;
            }
            else
            {
                report_physics_failure(equipment);
            }
        }
        else
        {
            report_connect_failure(equipment);
        }

        if (connected)
        {
            @object.AddRef();
        }
        else
        {
            @object.Release();
            @object = null;
        }
        return connected;
    }

    public override CObject? Disconnect(CAttachedEquip? equipment, bool explode)
    {
        CObject? debris = null;
        if (explode)
        {
            PhySys.DetachParms parms = new();
            parms.mass = equipment!.EquipArch()!.mass;
            if (equipment.EquipArch()!.hasRotationInertia)
            {
                parms.hasInertia = true;
                parms.inertia = equipment.EquipArch()!.rotationInertia;
            }
            debris = PhySys.DetachPart(GetRootIndex(), parms);
        }
        else
        {
            PhySys.DestroyPart(GetRootIndex());
        }
        @object!.Release();
        @object = null;
        return debris;
    }
}

public partial class CEquipmentObj
{
    public CEquipmentObj(CObject.Class object_class = CObject.Class.CEQUIPMENT_OBJECT) : base(object_class)
    {
    }
}

public partial class CECloakingDevice
{
    public CECloakingDevice(CEqObj? owner, ushort id, Archetype.CloakingDevice? archetype, bool temporary) : base(CLOAKING_DEVICE_TYPE, owner, id, archetype, temporary)
    {
        cloaking = false;
        cloaked = false;
        Activate_Own(true);
        timer = CloakArch()!.cloakoutTime;
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.CloakingDevice? CloakArch()
    {
        return (Archetype.CloakingDevice?)archetype;
    }

    public new static CECloakingDevice? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == CLOAKING_DEVICE_TYPE)
        {
            return (CECloakingDevice)equip;
        }
        return null;
    }

    public float cloak_percent()
    {
        if (cloaking == cloaked)
        {
            return cloaked ? 1.0f : 0.0f;
        }
        if (cloaking)
        {
            float time = CloakArch()!.cloakoutTime;
            float percent = 1.0f;
            if (time > 0.001)
            {
                percent = timer / time;
            }
            return percent;
        }
        float time2 = CloakArch()!.cloakinTime;
        float percent2 = 0.0f;
        if (time2 > 0.001)
        {
            percent2 = timer / time2;
        }
        return (float)(1.0 - percent2);
    }

    public override bool Update(float delta, uint flags)
    {
        if (!IsDestroyed() && cloaking != cloaked)
        {
            float duration = cloaking ? CloakArch()!.cloakoutTime : CloakArch()!.cloakinTime;
            timer += delta;
            if (timer > duration)
            {
                cloaked = cloaking;
                timer = 0.0f;
            }
            if (owner != null)
            {
                owner.cloakPercentage = cloak_percent();
            }
        }
        return base.Update(delta, flags);
    }

    public override bool Activate(bool on)
    {
        return Activate_Own(on);
    }

    private bool Activate_Own(bool on)
    {
        if (IsActive() == on)
        {
            return on;
        }
        bool result = base.Activate(on);
        if (cloaking != active)
        {
            if (cloaking == cloaked)
            {
                cloaking = active;
                timer = 0.0f;
            }
            else
            {
                float percent = cloak_percent();
                if (cloaking)
                {
                    timer = (float)((1.0 - percent) * CloakArch()!.cloakinTime);
                }
                else
                {
                    timer = percent * CloakArch()!.cloakoutTime;
                }
                cloaking = active;
            }
        }
        return result;
    }
}

internal static partial class CAttachedEquip_cpp
{
    internal static global::Liberty.Engine.Scene.JointInfo? ConnectHardpoints(int parent, string? parent_hardpoint, int child, string? child_hardpoint)
    {
        global::Liberty.Engine.Scene.JointInfo? joint = null;
        int parent_arch = DALib.Engine.GetInstanceArchetype(parent);
        global::Liberty.Engine.Scene.HardpointInfo parent_info;
        if (parent_arch != -1 &&
            DALib.Hardpoint.RetrieveHardpointInfo(parent_arch, global::Liberty.Engine.Scene.PartName.Of(parent_hardpoint), out parent_info))
        {
            int child_arch = DALib.Engine.GetInstanceArchetype(child);
            global::Liberty.Engine.Scene.HardpointInfo child_info;
            if (child_arch != -1 &&
                DALib.Hardpoint.RetrieveHardpointInfo(child_arch, global::Liberty.Engine.Scene.PartName.Of(child_hardpoint), out child_info))
            {
                if (child_info.Type == global::Liberty.Engine.Scene.JointType.Revolute && parent_info.Type == global::Liberty.Engine.Scene.JointType.Revolute)
                {
                    global::Liberty.Engine.Scene.JointInfo info = new global::Liberty.Engine.Scene.JointInfo { Type = global::Liberty.Engine.Scene.JointType.Revolute };
                    info.ParentPoint = parent_info.Point;
                    info.ChildPoint = child_info.Point;
                    info.RelativeOrientation = parent_info.Orientation * child_info.Orientation;
                    info.Axis = info.RelativeOrientation * child_info.Axis;

                    float parent_range = parent_info.Max0 - parent_info.Min0;
                    if (parent_range >= 2 * MathConstants.Pi)
                    {
                        parent_info.Min0 = -MathConstants.Pi;
                        parent_info.Max0 = MathConstants.Pi;
                    }
                    else
                    {
                        while (parent_range < 0.0)
                        {
                            parent_range = (float)(parent_range + 2.0 * MathConstants.Pi);
                        }
                    }

                    float child_range = child_info.Max0 - child_info.Min0;
                    if (child_range >= 2 * MathConstants.Pi)
                    {
                        child_info.Min0 = -MathConstants.Pi;
                        child_info.Max0 = MathConstants.Pi;
                    }
                    else
                    {
                        while (child_range < 0.0)
                        {
                            child_range = (float)(child_range + 2.0 * MathConstants.Pi);
                        }
                    }

                    if (parent_range < child_range)
                    {
                        info.Min0 = parent_info.Min0;
                        info.Max0 = parent_info.Max0;
                    }
                    else
                    {
                        info.Min0 = child_info.Min0;
                        info.Max0 = child_info.Max0;
                    }
                    DALib.Engine.CreateJoint(parent, child, info);
                }
                else
                {
                    DALib.Hardpoint.Connect(parent, global::Liberty.Engine.Scene.PartName.Of(parent_hardpoint), child, global::Liberty.Engine.Scene.PartName.Of(child_hardpoint));
                }
                joint = DALib.Engine.GetJointInfo(child);
            }
            DALib.Engine.ReleaseArchetype(child_arch);
        }
        DALib.Engine.ReleaseArchetype(parent_arch);
        return joint;
    }

    internal static void report_connect_failure(CAttachedEquip? equipment)
    {
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: CAttachedEquip: Failed to connect %s on %s to %s (Ignorable)",
            "Common/CAttachedEquip.cpp", 115, equipment!.AttachedEquipArch()!.hpChild.value, equipment.EquipArch()!.archName.get_string(),
            equipment.GetParentHPName().value);
    }

    internal static void report_physics_failure(CAttachedEquip? equipment)
    {
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: CAttachedEquip: Failed to create physics for [%s]: %s (Ignorable)",
            "Common/CAttachedEquip.cpp", 122, equipment!.EquipArch()!.archID.get_string(), equipment.EquipArch()!.archName.get_string());
    }
}
