using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEqObj_cpp;

public partial class CEqObj
{
    protected CEqObj(CObject.Class object_class = CObject.Class.CEQOBJ_MASK) : base(object_class)
    {
        vibe = -1;
        voiceID = 0;
        cloakPercentage = 0.0f;
        recovers = false;
        @base = 0;
        dockTarget = 0;
        notifier = null;
        explosionSphereValid = false;
        explosionRadius = 0.0f;
        explosionCenter = new Vector(0.0f, 0.0f, 0.0f);
        controlExclusion = ControlExclusion.NONE;
        behaviorManager = null;
        power = 0.0f;
        maxPower = 0.0f;

        equipManager.Init(this);
        archGroupManager.Init(this);
    }

    protected override void Destruct()
    {
        PhySys.SetCollisionState(this, false);

        CEquipTraverser traverser = new();
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            equip.DisableController();
        }
        behaviorManager?.Delete();
        behaviorManager = null;
        equipManager.Clear();
        archGroupManager.Clear();

        archGroupManager.Delete();
        equipManager.Delete();
        base.Destruct();
    }

    public virtual void connect(INotify? notify)
    {
        notifier = notify;
    }

    public virtual void disconnect()
    {
        notifier = null;
    }

    public virtual void notify(INotify.Event @event, object? data)
    {
        if (notifier != null)
        {
            notifier.notify(@event, data);
        }
    }

    protected virtual void init(CEqObj.CreateParms parms)
    {
        base.init(parms);
        vibe = parms.vibe;
        commCostume = parms.costume;
        voiceID = parms.voiceID;
        load_arch_groups(parms.collisionGroups);
        load_equip_and_cargo(parms.equipment, true);
        if (equipManager.FindFirst(EquipType.SHIELD_GENERATOR) != null)
        {
            link_shields();
        }

        maxPower = 0.0f;
        CEquipTraverser traverser = new(EquipType.POWER);
        CEPower? plant;
        while ((plant = (CEPower?)equipManager.Traverse(traverser)) != null)
        {
            maxPower += plant.GetCapacity();
        }
        power = maxPower;
    }

    public void load_arch_groups(List<CollisionGroupDesc> groups)
    {
        foreach (ref var desc in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
        {
            Archetype.CollisionGroup? arch = eqobjarch().get_group_by_id(desc.id);
            CArchGroup group = new(arch, this);
            group.SetRelativeHealth(desc.health);
            if (desc.health == 0.0)
            {
                group.Kill(DamageEntry.SubObjFate.SOF_DISAPPEAR);
            }
            archGroupManager.AddNewArchGroup(group);
        }
        archGroupManager.DestroyDeadGroups();
    }

    public void get_collision_group_description(List<CollisionGroupDesc> groups)
    {
        CArchGrpTraverser traverser = new();
        CArchGroup? group;
        while ((group = archGroupManager.Traverse(traverser)) != null)
        {
            CollisionGroupDesc desc = default;
            group.GetCollisionGroupDesc(ref desc);
            groups.Add(desc);
        }
    }

    public bool is_damaged_obj_attached(in CacheString hardpoint)
    {
        return damagedObjs.Contains(hardpoint.value);
    }

    public void attaching_damaged_obj(in CacheString hardpoint)
    {
        damagedObjs.Add(hardpoint.value);
    }

    public virtual void load_equip_and_cargo(EquipDescVector equipment, bool clear)
    {
        if (clear)
        {
            clear_equip_and_cargo();
        }
        foreach (var desc in equipment.equip)
        {
            add_item(desc);
        }
    }

    public virtual void clear_equip_and_cargo()
    {
        equipManager.Clear();
    }

    public virtual bool add_item(EquipDesc item)
    {
        if (item.is_equipped())
        {
            return add_equipped_item(item);
        }
        return add_cargo_item(item);
    }

    protected bool add_equipped_item(EquipDesc item)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
        if (arch == null)
        {
            GameLog.Warning($"Common/CEqObj.cpp(206) : *** WARNING: Object({get_archetype().archID.get_string()}) missing equipment archetype({item.get_arch_id():X})\n");
            return false;
        }
        CEquip? equip = alloc_equip(item.get_id(), arch, item.get_temporary());
        if (equip == null)
        {
            return false;
        }
        equip.SetHitPoints(item.get_status() * arch.hitPoints);
        if (!item.is_internal())
        {
            CExternalEquip? external = CExternalEquip.cast(equip);
            if (external != null)
            {
                external.Connect(item.get_hardpoint().get_string());
            }
            else
            {
                GameLog.Warning($"Common/CEqObj.cpp(225) : *** WARNING: Object({get_archetype().archID.get_string()}) tried to connect internal type({arch.archID.get_string()}) to hardpoint({item.get_hardpoint().get_string()}). Ignorable.");
            }
        }
        equipManager.AddNewEquipment(equip);
        return true;
    }

    protected bool add_cargo_item(EquipDesc item)
    {
        Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
        if (arch == null)
        {
            GameLog.Warning($"Common/CEqObj.cpp(239) : *** WARNING: Object({get_archetype().archID.get_string()}) missing equipment archetype({item.get_arch_id():X})\n");
            return false;
        }
        CECargo cargo = new(this, item.get_id(), arch, item.get_temporary());
        cargo.Init(item.get_status(), (uint)item.get_count(), item.get_hardpoint());
        equipManager.AddNewEquipment(cargo);
        return true;
    }

    public void sync_cargo(EquipDescList list)
    {
        CEquipTraverser traverser = new(EquipType.CARGO);
        CECargo? cargo;
        while ((cargo = (CECargo?)equipManager.Traverse(traverser)) != null)
        {
            EquipDesc? desc = list.find_equipment_item(cargo.GetID());
            if (desc != null)
            {
                cargo.SetCount((uint)desc.get_count());
                cargo.SetHitPoints(desc.get_status() * cargo.GetMaxHitPoints());
            }
            else
            {
                cargo.SetCount(0);
            }
        }
        foreach (var desc in list.equip)
        {
            if (!desc.is_equipped() && equipManager.FindByID(desc.get_id()) == null)
            {
                add_cargo_item(desc);
            }
        }
    }

    protected virtual CEquip? alloc_equip(ushort id, Archetype.Equipment? arch, bool temporary)
    {
        switch (arch.get_class_type())
        {
            case Archetype.AClassType.LIGHT:
                return new CELightEquip(this, id, (Archetype.Light?)arch, temporary);
            case Archetype.AClassType.ATTACHED_FX_EQUIP:
                return new CEAttachedFX(this, id, (Archetype.AttachedFXEquip?)arch, temporary);
            case Archetype.AClassType.INTERNAL_FX_EQUIP:
                return new CEInternalFX(this, id, (Archetype.InternalFXEquip?)arch, temporary);
            case Archetype.AClassType.GUN:
                return new CEGun(this, id, (Archetype.Gun?)arch, temporary);
            case Archetype.AClassType.MINE_DROPPER:
                return new CEMineDropper(this, id, (Archetype.MineDropper?)arch, temporary);
            case Archetype.AClassType.COUNTER_MEASURE_DROPPER:
                return new CECounterMeasureDropper(this, id, (Archetype.CounterMeasureDropper?)arch, temporary);
            case Archetype.AClassType.SHIELD_GENERATOR:
                return new CEShieldGenerator(this, id, (Archetype.ShieldGenerator?)arch, temporary);
            case Archetype.AClassType.CARGO_POD:
                return new CECargoPod(this, id, (Archetype.CargoPod?)arch, temporary);
            case Archetype.AClassType.POWER:
                return new CEPower(this, id, (Archetype.Power?)arch, temporary);
            case Archetype.AClassType.SCANNER:
                return new CEScanner(this, id, (Archetype.Scanner?)arch, temporary);
            case Archetype.AClassType.REPAIR_DROID:
                return new CERepairDroid(this, id, (Archetype.RepairDroid?)arch, temporary);
            case Archetype.AClassType.CLOAKING_DEVICE:
                return new CECloakingDevice(this, id, (Archetype.CloakingDevice?)arch, temporary);
            case Archetype.AClassType.ARMOR:
                return new CEArmor(this, id, (Archetype.Armor?)arch, temporary);
            default:
                GameLog.Warning($"Common/CEqObj.cpp(310) : *** WARNING: alloc_equip: Archetype[{arch.archID.get_string()}] not supported/equippable!");
                return null;
        }
    }

    public virtual void get_equip_desc_list(EquipDescVector list)
    {
        EquipDesc desc = new();
        CEquipTraverser traverser = new();
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            if (equip.GetEquipDesc(desc))
            {
                list.equip.Add(desc.Clone());
            }
        }
    }

    public override void connect(IObjDB? database)
    {
        base.connect(database);
        if (behaviorManager != null)
        {
            behaviorManager.connect(objectDB);
        }
    }

    public override void disconnect(IObjDB? database)
    {
        if (objectDB == null || objectDB != database)
        {
            return;
        }
        if (behaviorManager != null)
        {
            behaviorManager.connect(null);
        }
        base.disconnect(database);

        CEScanner? scanner = (CEScanner?)equipManager.FindFirst(EquipType.SCANNER);
        if (scanner != null)
        {
            scanner.scanList.reset();
            scanner.scannedCargo.Clear();
        }
    }

    public override void enable_controllers()
    {
        CEquipTraverser traverser = new();
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            equip.EnableController();
        }
    }

    public override void disable_controllers()
    {
        CEquipTraverser traverser = new();
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            equip.DisableController();
        }
    }

    public override void unmake_physical()
    {
        CEquipTraverser traverser = new(EquipType.SHIELD);
        CEShield? shield;
        while ((shield = CEShield.cast(equipManager.Traverse(traverser))) != null)
        {
            shield.DestroyIntruderChecker();
        }
        base.unmake_physical();
    }

    public override void remake_physical(PhySys.CreateParms parms, float mass)
    {
        base.remake_physical(parms, mass);
        CEquipTraverser traverser = new(EquipType.SHIELD);
        CEShield? shield;
        while ((shield = CEShield.cast(equipManager.Traverse(traverser))) != null)
        {
            shield.AttachIntruderChecker();
        }
    }

    public virtual void disconnect(IObjRW? @object)
    {
        if (behaviorManager != null && behaviorManager.owner.get() == @object)
        {
            behaviorManager.Delete();
            behaviorManager = null;
        }
    }

    public override uint get_name()
    {
        FmtStr name = new();
        FmtStr info = new();
        string? text = null;
        Reputation.Vibe.GetName(vibe, name, info, ref text);
        return name.strid;
    }

    public override int update(float delta, UpdateFlags flags)
    {
        base.update(delta, flags);

        bool dead = recovers && get_relative_health() <= 0.0;
        CEquipTraverser traverser = new(~EquipType.PASSIVE);
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            equip.Update(delta, flags);
        }
        if (behaviorManager != null && !dead && (flags & UpdateFlags.NO_BEHAVIOR) == 0 && (controlExclusion & ControlExclusion.BEHAVIOR) == 0)
        {
            behaviorManager.update(delta);
        }
        update_docking_animations();
        return 0;
    }

    public void attitude_towards_symmetrical(ref float attitude, CEqObj? other, ref float other_attitude)
    {
        if (Reputation.Vibe.AttitudeTowardsSymmetrical(vibe, other.vibe, ref attitude, ref other_attitude) != 0)
        {
            attitude = 0.0f;
            other_attitude = 0.0f;
        }
    }

    public float attitude_towards(CEqObj? other)
    {
        float attitude = default;
        if (Reputation.Vibe.AttitudeTowards(vibe, other.vibe, ref attitude) != 0)
        {
            return 0.0f;
        }
        return attitude;
    }

    public void launch_pos(ref Vector position, ref Matrix3 orientation, int dock)
    {
        if (dock != -1 && (uint)dock < (uint)eqobjarch().dockInfo.Count)
        {
            HardpointPosition(get_index(), eqobjarch().dockInfo[dock].hardpoint.get_string(), ref position, ref orientation);
            Matrix3 rotation = new(new Quaternion(orientation.GetJ(), MathConstants.Pi));
            orientation = rotation * orientation;
            return;
        }
        position = get_position();
        orientation = get_orientation();
        orientation.YRotateLeft(MathConstants.Pi);
    }

    private void update_docking_animations()
    {
        foreach (var info in dockAnimations)
        {
            if (info.index == -1)
            {
                continue;
            }
            float time = EngineHost.Anim.GetCurrentTime(info.index);
            float duration = EngineHost.Anim.GetDuration(info.index);
            if (info.active)
            {
                if (time < duration)
                {
                    if (time == 0.0f)
                    {
                        bool opening = true;
                        notify(INotify.Event.DOCK_ANIMATION, opening);
                        EngineHost.Anim.ScriptStart(info.index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward,
                            global::Liberty.Engine.Scene.Animation.AnimationTime.Begin, 1.0f, 0.0f, 1.0f, 1.0f, null);
                        AnimDB.Add(info.index);
                    }
                    else if (time <= info.time)
                    {
                        EngineHost.Anim.ScriptStart(info.index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward,
                            global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                    }
                }
            }
            else if (time > 0.0f)
            {
                if (time >= duration)
                {
                    bool opening = false;
                    notify(INotify.Event.DOCK_ANIMATION, opening);
                    EngineHost.Anim.ScriptStart(info.index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards,
                        global::Liberty.Engine.Scene.Animation.AnimationTime.End, 1.0f, 0.0f, 1.0f, 1.0f, null);
                    AnimDB.Add(info.index);
                }
                else if (time >= info.time)
                {
                    EngineHost.Anim.ScriptStart(info.index, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards,
                        global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                }
            }
            info.time = time;
        }
    }

    public virtual void flush_animations()
    {
        foreach (var info in dockAnimations)
        {
            if (info.index != -1)
            {
                AnimDB.Rem(info.index);
                EngineHost.Anim.ReleaseScriptInstance(info.index);
            }
        }
        dockAnimations.Clear();
    }

    protected void init_docking_points(uint target)
    {
        dockTarget = target;
        List<Archetype.DockHardpointInfo> docks = eqobjarch().dockInfo;
        foreach (var dock in docks)
        {
            DockAnimInfo info = new();
            if (dock.animation.get_string().Length != 0)
            {
                info.index = EngineHost.Anim.CreateScriptInstance(eqobjarch().get_script_index(), get_index(), dock.animation.get_string());
                if (info.index == -1)
                {
                    GameLog.Error($"Common/CEqObj.cpp(600) : *** ERROR: failed to find animation ({dock.animation.get_string()}) in object ({archetype.archID.get_string()})\n");
                }
            }
            else
            {
                info.index = -1;
            }
            dockAnimations.Add(info);
        }
    }

    public virtual ObjActivateResult activate(bool on, uint index)
    {
        if (index == unchecked((uint)-1) || index >= (uint)dockAnimations.Count)
        {
            return (ObjActivateResult)0;
        }
        DockAnimInfo info = dockAnimations[(int)index];
        bool changed = on != info.active;
        info.active = on;
        return (ObjActivateResult)(changed ? 1 : 2);
    }

    public virtual bool get_activate_state(List<bool> states)
    {
        bool any = false;
        foreach (var info in dockAnimations)
        {
            states.Add(info.active);
            if (info.active)
            {
                any = true;
            }
        }
        return any;
    }

    public virtual bool get_sub_obj_velocity(ushort sub_obj, ref Vector velocity)
    {
        velocity = get_velocity();
        Vector own = default;
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CExternalEquip? external = CExternalEquip.cast(equipManager.FindByID(sub_obj));
            if (external != null && external.GetVelocity(ref own))
            {
                velocity = own;
                return true;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null && group.GetVelocity(ref own))
            {
                velocity = own;
                return true;
            }
        }
        return false;
    }

    public virtual bool get_sub_obj_center_of_mass(ushort sub_obj, ref Vector center)
    {
        Vector own = default;
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CExternalEquip? external = CExternalEquip.cast(equipManager.FindByID(sub_obj));
            if (external != null && external.GetCenterOfMass(ref own))
            {
                center = own;
                return true;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null && group.GetCenterOfMass(ref own))
            {
                center = own;
                return true;
            }
        }
        return false;
    }

    public virtual float get_total_max_hit_pts()
    {
        float total = get_max_hit_pts();
        CEquipTraverser equip_traverser = new(HEALTH_EQUIP_TYPES);
        CEquip? equip;
        while ((equip = equipManager.Traverse(equip_traverser)) != null)
        {
            total += equip.GetMaxHitPoints();
        }
        CArchGrpTraverser group_traverser = new();
        CArchGroup? group;
        while ((group = archGroupManager.Traverse(group_traverser)) != null)
        {
            if (!group.IsDead())
            {
                total += group.GetMaxHitPoints();
            }
        }
        return total;
    }

    public virtual bool get_sub_obj_hit_pts(ushort sub_obj, ref float hit_pts)
    {
        hit_pts = 0.0f;
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CEquip? equip = equipManager.FindByID(sub_obj);
            if (equip != null)
            {
                hit_pts = equip.GetHitPoints();
                return true;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null)
            {
                hit_pts = group.GetHitPoints();
                return true;
            }
        }
        return false;
    }

    public virtual void set_sub_obj_hit_pts(ushort sub_obj, float hit_pts)
    {
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CEquip? equip = equipManager.FindByID(sub_obj);
            if (equip != null)
            {
                equip.SetHitPoints(hit_pts);
                return;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null)
            {
                group.SetHitPoints(hit_pts);
                return;
            }
        }
    }

    public virtual void get_sub_obj_max_hit_pts(ushort sub_obj, ref float hit_pts)
    {
        hit_pts = 0.0f;
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CEquip? equip = equipManager.FindByID(sub_obj);
            if (equip != null)
            {
                hit_pts = equip.GetMaxHitPoints();
                return;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null)
            {
                hit_pts = group.GetMaxHitPoints();
                return;
            }
        }
    }

    public virtual bool get_sub_obj_relative_health(ushort sub_obj, ref float health)
    {
        health = 0.0f;
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CEquip? equip = equipManager.FindByID(sub_obj);
            if (equip != null)
            {
                health = equip.GetRelativeHealth();
                return true;
            }
        }
        else if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            if (group != null)
            {
                health = group.GetRelativeHealth();
                return true;
            }
        }
        else if (sub_obj == SUBOBJ_ID_ROOT)
        {
            health = get_relative_health();
            return true;
        }
        return false;
    }

    public virtual ushort inst_to_subobj_id(int instance)
    {
        if (instance == get_index())
        {
            return SUBOBJ_ID_ROOT;
        }
        ushort id = equipManager.InstToSubObjID(instance);
        if (id == SUBOBJ_ID_NONE)
        {
            id = archGroupManager.InstToSubObjID(instance);
            if (id == SUBOBJ_ID_NONE)
            {
                id = SUBOBJ_ID_ROOT;
            }
        }
        return id;
    }

    public virtual int sub_obj_id_to_inst(ushort sub_obj)
    {
        if (SubObjectID.IsEquipID(sub_obj))
        {
            CEquip? equip = equipManager.FindByID(sub_obj);
            if (equip == null)
            {
                return -1;
            }
            CAttachedEquip? attached = CAttachedEquip.cast(equip);
            if (attached == null)
            {
                GameLog.Warning("Common/CEqObj.cpp(904) : *** WARNING: Tried to get inst for non-attached equipment.");
                return -1;
            }
            return attached.GetRootIndex();
        }
        if (SubObjectID.IsArchGroupID(sub_obj))
        {
            CArchGroup? group = archGroupManager.FindByID(sub_obj);
            return group != null ? group.GetRootIndex() : -1;
        }
        if (sub_obj == SUBOBJ_ID_ROOT)
        {
            return get_index();
        }
        return -1;
    }

    public virtual void destroy_sub_objs(DamageList damage, bool explode)
    {
        destroy_equipment(damage, explode);
        archGroupManager.DestroyGroups(damage);
    }

    private void destroy_equipment(DamageList damage, bool explode)
    {
        foreach (DamageEntry entry in damage.damageEntries)
        {
            if (entry.fate == DamageEntry.SubObjFate.SOF_ALIVE)
            {
                continue;
            }
            if (SubObjectID.IsEquipID(entry.subObj))
            {
                CEquip? equip = equipManager.FindByID(entry.subObj);
                if (equip == null)
                {
                    continue;
                }
                if (damage.get_cause() == DamageCause.DC_DECAY)
                {
                    object id = (long)entry.subObj;
                    notify(equip.GetType() == EquipType.CARGO ? INotify.Event.CARGO_DECAYED : INotify.Event.EQUIP_DECAYED, id);
                }
                CAttachedEquip? attached = CAttachedEquip.cast(equip);
                if (attached != null)
                {
                    if (entry.fate == DamageEntry.SubObjFate.SOF_DEBRIS && !explode)
                    {
                        attached.SetFate(DamageEntry.SubObjFate.SOF_DISAPPEAR);
                    }
                    else
                    {
                        attached.SetFate(entry.fate);
                    }
                }
                equip.Destroy();
            }
            else if (SubObjectID.IsArchGroupID(entry.subObj))
            {
                CEquipTraverser traverser = new();
                CEquip? equip;
                while ((equip = equipManager.Traverse(traverser)) != null)
                {
                    equip.NotifyArchGroupDestroyed(entry.subObj);
                }
            }
        }
    }

    protected virtual void link_shields()
    {
        foreach (var link in eqobjarch().shieldLinks)
        {
            CEShield? shield = null;
            foreach (CacheString hardpoint in link.linkedHardpoints)
            {
                CEShieldGenerator? generator = CEShieldGenerator.cast(equipManager.FindByHardpoint(hardpoint));
                if (generator == null || generator.IsLinked())
                {
                    continue;
                }
                if (shield == null)
                {
                    Archetype.Shield? shield_arch =
                        (Archetype.Shield?)Archetype.GetEquipmentByName(link.shieldArch);
                    if (shield_arch == null)
                    {
                        GameLog.Error($"Common/CEqObj.cpp(1004) : *** ERROR: Failed to create shield({link.shieldArch.get_string()}) on hardpoint({link.hardpoint.get_string()}). (Ignorable)");
                        return;
                    }
                    shield = new CEShield(this, link.shieldID, shield_arch, false);
                    shield.Connect(link.hardpoint.get_string());
                    equipManager.AddNewEquipment(shield);
                }
                generator.LinkShield(shield);
            }
        }
    }

    public void get_explosion_dmg_bounding_sphere(ref float radius, ref Vector center)
    {
        if (!explosionSphereValid)
        {
            explosionSphereValid = true;
            compute_explosion_dmg_bounding_sphere(ref explosionRadius, ref explosionCenter);
        }
        radius = explosionRadius;
        center = get_transform() * explosionCenter;
    }

    protected void compute_explosion_dmg_bounding_sphere(ref float radius, ref Vector center)
    {
        int root = get_index();
        EngineHost.Engine.GetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out float root_radius, out Vector root_center);
        root_center = get_transform() * root_center;

        float min_x = root_center.X - root_radius;
        float max_x = root_center.X + root_radius;
        float min_y = root_center.Y - root_radius;
        float max_y = root_center.Y + root_radius;
        float min_z = root_center.Z - root_radius;
        float max_z = root_center.Z + root_radius;
        List<Geometry.Sphere> spheres = [];

        for (int instance = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, -1); instance != -1;
            instance = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, instance))
        {
            if (inst_to_subobj_id(instance) != SUBOBJ_ID_ROOT)
            {
                continue;
            }
            EngineHost.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out float part_radius, out Vector part_center);
            Geometry.Sphere sphere = new(EngineHost.Engine.GetTransform(instance) * part_center, part_radius);
            spheres.Add(sphere);
            min_x = global::System.Math.Min(min_x, sphere.center.X - sphere.radius);
            max_x = global::System.Math.Max(max_x, sphere.center.X + sphere.radius);
            min_y = global::System.Math.Min(min_y, sphere.center.Y - sphere.radius);
            max_y = global::System.Math.Max(max_y, sphere.center.Y + sphere.radius);
            min_z = global::System.Math.Min(min_z, sphere.center.Z - sphere.radius);
            max_z = global::System.Math.Max(max_z, sphere.center.Z + sphere.radius);
        }
        center = new Vector(max_x + min_x, max_y + min_y, max_z + min_z) * 0.5f;
        radius = global::System.Math.Max(global::System.Math.Max(max_x - min_x, max_y - min_y), max_z - min_z) * 0.5f;

        float reach = (center - root_center).Magnitude() + root_radius;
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
        center = get_transform().InverseRotateTranslate(center);
    }

    public IBehaviorManager? get_behavior_interface()
    {
        return behaviorManager;
    }

    public IBehaviorManager? create_behavior_interface(IObjRW? @object, int state_graph)
    {
        if (behaviorManager == null)
        {
            behaviorManager = new IBehaviorManager(@object);
        }
        behaviorManager.connect(objectDB);
        behaviorManager.set_state_graph(state_graph, false);
        return behaviorManager;
    }

    public void set_control_exclusion(ControlExclusion flags)
    {
        controlExclusion = flags;
    }

    public bool is_control_excluded(ControlExclusion flags)
    {
        return (controlExclusion & flags) != 0;
    }
}

public static partial class Globals
{
    public static void ComputeExplosiveImpulses(int instance, ref Vector away, ref Vector axis, ref Vector point)
    {
        int parent = EngineHost.Engine.GetInstanceParent(instance);
        global::Liberty.Engine.Scene.JointInfo? joint = EngineHost.Engine.GetJointInfo(instance);
        if (joint.Value.Type > global::Liberty.Engine.Scene.JointType.Fixed && joint.Value.Type <= global::Liberty.Engine.Scene.JointType.Spherical)
        {
            point = EngineHost.Engine.GetOrientation(instance) * joint.Value.ChildPoint;
            point = EngineHost.Engine.GetPosition(instance) + point;
            axis = EngineHost.Engine.GetOrientation(parent) * joint.Value.ParentPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = point - EngineHost.Engine.GetPosition(instance);
            length = away.Magnitude();
            if (length != 0.0f)
            {
                away *= 1.0f / length;
            }
        }
        else
        {
            point = EngineHost.Engine.GetPosition(instance);
            axis = EngineHost.Engine.GetOrientation(parent) * joint.Value.ChildPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = -axis;
        }
    }
}

internal static partial class CEqObj_cpp
{
    internal const EquipType HEALTH_EQUIP_TYPES = EquipType.ATTACHED & ~EquipType.SHIELD;
}
