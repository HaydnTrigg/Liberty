
namespace Liberty.Game.Server;
using static Liberty.Game.Server.EqObj_cpp;

public partial class EqObj
{
    public EqObj()
    {
        decayTimer = 0.0f;
        dying = false;
    }

    protected override void Destruct()
    {
        dockings.clear();
        disconnect_equipment();
        foreach (var fuse in fuses)
        {
            fuse.Delete();
        }
        base.Destruct();
    }

    public override bool is_dying()
    {
        return is_fuse_burning();
    }

    public override int fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, in Vector target, int client)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }

        int result = 0;
        StdVector<ushort> fired = new();
        CSimple? gunTarget = null;
        ushort gunSubTarget = SUBOBJ_ID_NONE;

        for (uint i = 0; i < count; i++)
        {
            ServerEquip? server = find_server_equip(guns[(int)i]);
            if (server == null)
            {
                result = -2;
                continue;
            }

            CEquip? equip = server.equip;
            if (equip == null || CELauncher.cast(equip) == null)
            {
                continue;
            }
            SrvLauncher launcher = (SrvLauncher)server;

            bool ok;
            if (client == -1 || client == 0)
            {
                if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in target) || CELauncher.cast(equip).ProjectileArch().forceGunOri)
                {
                    launcher.fire_forward((uint)client);
                    continue;
                }
                ok = launcher.fire(target);
            }
            else
            {
                ok = launcher.fire_remote(target);
            }

            CEGun? gun = ok ? CEGun.cast(equip) : null;
            if (gun != null && gun.MunitionArch().seeker == Archetype.Munition.SeekerType.None)
            {
                fired.push_back(gun.GetID());
                if (gunTarget == null)
                {
                    gun.GetTarget(ref gunTarget, ref gunSubTarget);
                }
            }
        }

        if (!fired.empty())
        {
            Vector position = target;
            if (!SinglePlayer() && gunTarget != null)
            {
                Transform transform = gunTarget.get_transform();
                position = transform.InverseRotateTranslate(target);
            }
            get_system().guns_fired(get_id(), fired, position, (uint)client);
        }
        return result;
    }

    public override int tractor_single(ushort tractor, IObjRW? @object, int client)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }
        if (@object == null)
        {
            return -4;
        }

        int result = 0;
        if (client == -1)
        {
            client = 0;
        }

        if (!SinglePlayer() || client == 0)
        {
            CETractor? beam = CETractor.cast(ceqobj().equipManager.FindByID(tractor));
            if (beam == null)
            {
                result = -2;
            }
            else if ((int)beam.AddTarget(CObjectCast<CLoot>(@object.cobject())) != 0)
            {
                result = -5;
            }
        }

        if (client != 0 || result == 0)
        {
            XTractorObjects info = new();
            info.ship = get_id();
            info.unknown04 = tractor;
            info.objects.push_back(@object.get_id());
            starSystem.tractor_objects(client, info);
        }
        return result;
    }

    public override int tractor_objects(ushort tractor, StdVector<IObjRW?> objects, int client)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }

        int result = 0;
        if (client == -1)
        {
            client = 0;
        }

        if (!SinglePlayer() || client == 0)
        {
            CETractor? beam = CETractor.cast(ceqobj().equipManager.FindByID(tractor));
            if (beam == null)
            {
                result = -2;
            }
            else
            {
                int count = 0;
                foreach (var @object in objects)
                {
                    if (@object != null && (int)beam.AddTarget(CObjectCast<CLoot>(@object.cobject())) == 0)
                    {
                        count++;
                    }
                }
                if (count == 0)
                {
                    result = -4;
                }
            }
        }

        if (client != 0 || result == 0)
        {
            XTractorObjects info = new();
            info.ship = get_id();
            info.unknown04 = tractor;
            foreach (var @object in objects)
            {
                info.objects.push_back(@object.get_id());
            }
            starSystem.tractor_objects(client, info);
        }
        return result;
    }

    public override int set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }

        int result = 0;
        if (client == -1)
        {
            client = 0;
        }

        bool set = false;
        if (!SinglePlayer() || client == 0)
        {
            CEquip? equip = ceqobj().equipManager.FindByID(gun);
            if (equip == null || equip.IsDestroyed())
            {
                result = -2;
            }
            else
            {
                CEGun? cegun = CEGun.cast(equip);
                if (cegun == null)
                {
                    result = -4;
                }
                else
                {
                    CSimple? simple = target != null ? CObjectCast<CSimple>(target.cobject()) : null;
                    set = cegun.SetTarget(simple, sub_obj);
                }
            }
        }

        if (client != 0 || (set && result == 0))
        {
            starSystem.set_gun_target(get_id(), gun, target, sub_obj, client);
        }
        return result;
    }

    public override int toggle_item(ushort id, bool on, int client)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }

        int result = 0;
        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!SinglePlayer() || client == 0)
        {
            CEquip? equip = ceqobj().equipManager.FindByID(id);
            if (equip == null || equip.IsDestroyed())
            {
                result = -2;
            }
            else if (!on && equip.GetType() == EQUIP_ENGINE && IsThrusting(CObjectCast<CShip>(CBase_state.cobj)))
            {
                result = -5;
            }
            else if (equip.IsActive() != on)
            {
                equip.Activate(on);
                changed = true;
            }
        }

        if (client != 0 || (changed && result == 0))
        {
            starSystem.activate_equip(get_id(), id, on, client);
        }
        return result;
    }

    public override int use_item(ushort id, uint count, int arg2)
    {
        if (starSystem == null || is_dead())
        {
            return -5;
        }

        CECargo? cargo = CECargo.cast(ceqobj().equipManager.FindByID(id));
        if (cargo == null)
        {
            SERVER_WARNING("Server/Space/EqObj.cpp", 427, "EqObj::use_item() couldn't find target item on Client request.");
            return -2;
        }

        if (cargo.GetCount() < count)
        {
            count = cargo.GetCount();
        }

        int used = 0;
        switch (cargo.EquipArch().get_class_type())
        {
            case Archetype.AClassType.REPAIR_KIT:
                used = use_repair_kits(id, cargo.EquipArch(), (int)count);
                break;

            case Archetype.AClassType.SHIELD_BATTERY:
                used = use_shield_batteries(id, cargo.EquipArch(), (int)count);
                break;

            default:
                return -5;
        }

        if (used <= 0)
        {
            return -5;
        }

        cargo.RemoveFromStack((uint)used);
        starSystem.use_item(this, id, (uint)used);
        return 0;
    }

    public int use_repair_kits(ushort arg0, Archetype.Equipment? kit, int count)
    {
        if (ceqobj().get_relative_health() >= 1.0f)
        {
            return 0;
        }

        DamageList repair = new();
        repair.set_cause(DC_REPAIR_KIT);
        repair.set_inflictor_id(get_id());
        repair.set_inflictor_owner_player(csimple().GetOwnerPlayer());

        float hitPts = ceqobj().get_hit_pts();
        float maxHitPts = ceqobj().get_max_hit_pts();

        float needed = (maxHitPts - hitPts) / kit.hitPoints;
        int used = FloatToInt(needed);
        if (needed - used > 0.05f)
        {
            used++;
        }
        if (count < used)
        {
            used = count;
        }

        if (used > 0)
        {
            float repaired = used * kit.hitPoints + hitPts;
            repair.add_damage_entry(SUBOBJ_ID_ROOT, maxHitPts < repaired ? maxHitPts : repaired, DamageEntry.SubObjFate.SOF_ALIVE);
            apply_damage_list(repair);
        }
        return used;
    }

    public int use_shield_batteries(ushort arg0, Archetype.Equipment? battery, int count)
    {
        float lowest = 1.0f;
        CEquip? shield = null;

        CEquipTraverser traverser = new((int)EQUIP_SHIELD);
        for (CEquip? equip = ceqobj().equipManager.Traverse(traverser); equip != null;
            equip = ceqobj().equipManager.Traverse(traverser))
        {
            float health = equip.GetRelativeHealth();
            if (health < lowest && equip.GetMaxHitPoints() > 0.0f)
            {
                lowest = health;
                shield = equip;
            }
        }

        if (shield == null)
        {
            return 0;
        }

        DamageList damage = new();
        damage.set_cause(DC_SHIELD_BATTERY);
        damage.set_inflictor_id(get_id());
        damage.set_inflictor_owner_player(get_owner_player());

        float hitPts = shield.GetHitPoints();
        float maxHitPts = shield.GetMaxHitPoints();
        float needed = (maxHitPts - hitPts) / battery.hitPoints;
        int used = FloatToInt(needed);
        if (needed - used > 0.05f)
        {
            used++;
        }
        if (count < used)
        {
            used = count;
        }

        if (used > 0)
        {
            float charged = used * battery.hitPoints + hitPts;
            damage.add_damage_entry(shield.GetID(), maxHitPts < charged ? maxHitPts : charged, DamageEntry.SubObjFate.SOF_ALIVE);
            apply_damage_list(damage);
        }
        return used;
    }

    public int activate(bool on, uint index)
    {
        return (int)ceqobj().activate(on, index);
    }

    public void add_docking(int dock, uint @object)
    {
        EqObj.Docking docking = new();
        docking.dock = dock;
        docking.@object = @object;
        dockings.push_back(docking);
        starSystem.add_active(this);
    }

    public bool remove_docking(int dock, uint @object)
    {
        for (StdList<EqObj.Docking>.Iterator it = dockings.begin(); it != dockings.end(); ++it)
        {
            if (it.Value.@object == @object && (dock < 0 || it.Value.dock == dock))
            {
                dockings.erase(it);
                starSystem.remove_active(this);
                return true;
            }
        }
        return false;
    }

    public void update_docking(float arg0)
    {
        CEqObj? eqobj = ceqobj();
        StdList<EqObj.Docking>.Iterator it = dockings.begin();
        while (it != dockings.end())
        {
            GameObject? @object = starSystem.find(it.Value.@object, OBJ_SHIPS);
            if (@object == null)
            {
                it = dockings.erase(it);
                starSystem.remove_active(this);
                continue;
            }

            Archetype.DockHardpointInfo dock = eqobj.eqobjarch().dockInfo[it.Value.dock];

            Vector position = default;
            Matrix3 orientation = default;
            eqobj.launch_pos(ref position, ref orientation, it.Value.dock);

            int hardpoint = 0;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            FindHardpoint_OS(@object.get_index(), "hpmount", ref hardpoint, ref info);
            Transform mount = new(info.Orientation, info.Point);
            Transform world = DALib.Engine.GetTransform(@object.get_index()) * mount;

            Vector offset = world.Translation - position;
            if (offset.MagnitudeSquared() >= dock.radius * dock.radius)
            {
                ++it;
                continue;
            }

            uint type = get_object_type();
            if (type == (type & (OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE)) || (type & OBJ_JUMP_HOLE) != 0)
            {
                starSystem.jump_out(@object, this);
            }
            else
            {
                bool lands = !(dock.type == (int)TERMINAL_MOOR_SMALL || dock.type == (int)TERMINAL_MOOR_MEDIUM ||
                    dock.type == (int)TERMINAL_MOOR_LARGE);
                starSystem.queue_dock(@object, this, ceqobj().get_dock_target(), lands);
            }

            it = dockings.erase(it);
            starSystem.remove_active(this);
        }
    }

    public bool is_docking(uint @object)
    {
        foreach (var docking in dockings)
        {
            if (docking.@object == @object)
            {
                return true;
            }
        }
        return false;
    }

    public override void kill()
    {
        for (int i = 0; i < dockings.size(); i++)
        {
            starSystem.remove_active(this);
        }

        if (!SinglePlayer() || csimple().GetOwnerPlayer() == 0)
        {
            ceqobj().disconnect((IObjRW)this);
        }

        base.kill();
    }

    public void init_equipment()
    {
        connect_equipment();

        CEqObj? eqobj = ceqobj();
        foreach (var fuse in eqobj.eqobjarch().fuseIgnitions)
        {
            if (eqobj.get_hit_pts() <= fuse.hitPts)
            {
                light_fuse(0, fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT, -1.0f);
            }
        }

        CArchGrpTraverser traverser = new();
        for (CArchGroup? group = eqobj.archGroupManager.Traverse(traverser); group != null;
            group = eqobj.archGroupManager.Traverse(traverser))
        {
            foreach (var fuse in group.FuseIgnitions())
            {
                if (group.GetHitPoints() <= fuse.hitPts)
                {
                    light_fuse(0, fuse.fuse, group.GetID(), fuse.fuseT, -1.0f);
                }
            }
        }
    }

    public override bool update(float delta)
    {
        if (!base.update(delta))
        {
            return false;
        }

        if (ceqobj().recovers)
        {
            double now = Timing.read();

            DamageList damage = new();
            damage.set_cause(DC_RECOVERY);
            if (ceqobj().get_relative_health() <= 0.0 && now - lastDamageTime > RECOVERY_TIME)
            {
                damage.add_damage_entry(SUBOBJ_ID_ROOT, ceqobj().get_max_hit_pts(), DamageEntry.SubObjFate.SOF_ALIVE);
            }

            foreach (var server in equipment)
            {
                CEquip? equip = server.equip;
                if (CELauncher.cast(equip) != null && equip.IsDisabled() &&
                    now - ((SrvLauncher)server).lastDamage > RECOVERY_TIME)
                {
                    damage.add_damage_entry(equip.GetID(), equip.GetMaxHitPoints(), DamageEntry.SubObjFate.SOF_ALIVE);
                }
            }

            if (!damage.damageEntries.empty())
            {
                apply_damage_list(damage);
            }
        }

        update_docking(delta);

        foreach (var server in equipment)
        {
            server.update(delta);
        }

        decayTimer += delta;
        if (decayTimer > CARGO_DECAY_INTERVAL)
        {
            decay_cargo(decayTimer);
            decayTimer = 0.0f;
        }

        for (StdList<ServerFuse>.Iterator it = fuses.begin(); it != fuses.end(); ++it)
        {
            it.Value.Burn(delta);
        }

        return !is_dead();
    }

    public override bool object_destroyed(DestroyType type, uint killer)
    {
        if (!dying)
        {
            dying = true;
            if (csimple().GetOwnerPlayer() == 0)
            {
                if (type == FUSE)
                {
                    DeathFuseMessage fuse = new();
                    fuse.system = starSystem.get_id();
                    fuse.@object = get_id();
                    get_type(ref fuse.type);
                    fuse.time = 0.0f;
                    SendControllerMessage((int)CONTROLLER_MSG_DEATH_FUSE, fuse);

                    if (fuse.time > 0.0f && light_fuse(killer, DEATH_COMM_FUSE, SUBOBJ_ID_NONE, 0.0f, fuse.time))
                    {
                        IBehaviorManager? behavior = ceqobj().get_behavior_interface();
                        if (behavior != null)
                        {
                            uint id = get_id();
                            BehaviorEvent message = new();
                            message.type = BEHAVIOR_MSG_DYING;
                            message.data = id;
                            behavior.receive(message);
                        }

                        for (int i = 0; i < dockings.size(); i++)
                        {
                            starSystem.remove_active(this);
                        }

                        ceqobj().disconnect((IObjRW)this);
                        return false;
                    }
                }
            }
            else if (!SinglePlayer() && type == FUSE && is_player())
            {
                SendGroupMessageToAll((BaseGroupMessage.Type)20, get_owner_player());
                serverStats.deaths++;
            }
        }

        csimple().set_hit_pts(0.0f);

        ObjectDestroyedMessage message2 = new();
        message2.@object = get_id();
        message2.killer = killer;
        message2.system = starSystem.get_id();
        message2.type = (uint)type;
        message2.ownerPlayer = csimple().GetOwnerPlayer();
        message2.position = get_position();
        if (type == FUSE)
        {
            get_loot(message2.loot);
        }
        SendControllerMessage((int)CONTROLLER_MSG_OBJECT_DESTROYED, message2);

        starSystem.object_destroyed(this, type);
        kill();

        if (type == FUSE)
        {
            explode();
            if (SinglePlayer() || csimple().GetOwnerPlayer() == 0)
            {
                drop_loot(message2.loot);
            }
        }
        return true;
    }

    public void explode()
    {
        Archetype.EqObj? archetype = ceqobj().eqobjarch();
        if (archetype.explosionArch.IsEmpty())
        {
            return;
        }

        Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.explosionArch);
        if (IsDamagingExplosion(explosion))
        {
            ExplosionDamageEvent @event = new();
            @event.projectileID = get_id();
            @event.attackerID = get_id();
            @event.cause = DC_EXPLOSION;
            @event.position = get_position();
            @event.explosion = explosion;
            @event.collisionGroup = PhySys.GetCollisionGroup(CBase_state.cobj);
            starSystem.explosion(@event);
        }
    }

    public virtual void get_loot(EquipDescVector loot)
    {
        EquipDesc item = new();
        CEquipTraverser traverser = new();
        for (CEquip? equip = ceqobj().equipManager.Traverse(traverser); equip != null;
            equip = ceqobj().equipManager.Traverse(traverser))
        {
            if (!equip.IsDestroyed() && equip.GetType() != EQUIP_CARGO_POD && equip.IsLootable() && equip.GetEquipDesc(item))
            {
                loot.equip.push_back(item.Clone());
            }
        }
    }

    public void drop_loot(EquipDescVector loot)
    {
        StdVector<LootLaunch> launches = new();
        launches.reserve(loot.equip.size());

        int count = 0;
        foreach (var item in loot.equip)
        {
            if (count >= MAX_LOOT_PER_ITEM)
            {
                break;
            }
            count += make_loot(item, launches);
        }

        if (!launches.empty())
        {
            starSystem.create_loot(get_id(), LOOT_DROPPED, launches.data(), (uint)launches.size());
        }
    }

    public void connect_equipment()
    {
        disconnect_equipment();

        CEquipTraverser traverser = new();
        for (CEquip? equip = ceqobj().equipManager.Traverse(traverser); equip != null;
            equip = ceqobj().equipManager.Traverse(traverser))
        {
            create_server_equip(equip.GetID());
        }
    }

    public void disconnect_equipment()
    {
        foreach (var server in equipment)
        {
            server.Delete();
        }
        equipment.clear();
    }

    public void create_server_equip(ushort id)
    {
        CEquip? equip = ceqobj().equipManager.FindByID(id);
        switch (equip.GetType())
        {
            case EQUIP_TRACTOR:
                equipment.push_back(new SrvTractor(equip, this));
                break;

            case EQUIP_THRUSTER:
                equipment.push_back(new SrvThruster(equip, this));
                break;

            case EQUIP_REPAIR_DROID:
                equipment.push_back(new SrvRepairDroid(equip, this));
                break;

            case EQUIP_GUN:
                equipment.push_back(new SrvGun(equip, this));
                break;

            case EQUIP_MINE_DROPPER:
                equipment.push_back(new SrvMineDropper(equip, this));
                break;

            case EQUIP_COUNTERMEASURE_DROPPER:
                equipment.push_back(new SrvCounterMeasureDropper(equip, this));
                break;
        }
    }

    public ServerEquip? find_server_equip(ushort id)
    {
        CEquip? equip = ceqobj().equipManager.FindByID(id);
        foreach (var server in equipment)
        {
            if (server.equip == equip)
            {
                return server;
            }
        }
        return null;
    }

    public void damage_root(float hit_pts, bool relative, DamageList damage)
    {
        if (relative)
        {
            if (hit_pts >= 0.0f)
            {
                damage_hull(hit_pts, damage);
            }
        }
        else if (ceqobj().get_hit_pts() - hit_pts > 0.0f)
        {
            damage_hull(hit_pts, damage);
        }
    }

    public bool destroy_group(string? group, DamageEntry.SubObjFate fate, DamageList damage)
    {
        CArchGroup? archGroup = ceqobj().archGroupManager.FindByName(group);
        if (archGroup == null)
        {
            return false;
        }
        destroy_collision_group(archGroup, fate, damage, true);
        return true;
    }

    public bool damage_group(string? group, float hit_pts, bool relative, DamageList damage)
    {
        CArchGroup? archGroup = ceqobj().archGroupManager.FindByName(group);
        if (archGroup == null)
        {
            return false;
        }

        if (relative)
        {
            if (hit_pts >= 0.0f)
            {
                damage_collision_group(archGroup, hit_pts, damage);
            }
        }
        else
        {
            float loss = archGroup.GetHitPoints() - hit_pts;
            if (loss > 0.0f)
            {
                damage_collision_group(archGroup, loss, damage);
            }
        }
        return true;
    }

    public bool destroy_hp_attachment(string? hardpoint, DamageEntry.SubObjFate fate, DamageList damage)
    {
        CExternalEquip? equip = ceqobj().equipManager.FindByHardpoint(hardpoint);
        if (equip == null)
        {
            return false;
        }
        destroy_equipment(equip, fate, damage);
        return true;
    }

    public bool damage_hp_attachment(string? hardpoint, float hit_pts, bool relative, DamageList damage)
    {
        CExternalEquip? equip = ceqobj().equipManager.FindByHardpoint(hardpoint);
        if (equip == null)
        {
            return false;
        }

        if (relative)
        {
            damage_equipment(equip, hit_pts, damage);
        }
        else
        {
            float loss = equip.GetHitPoints() - hit_pts;
            if (loss > 0.0f)
            {
                damage_equipment(equip, loss, damage);
            }
        }
        return true;
    }

    public bool dump_cargo(string? hardpoint, DamageList damage)
    {
        bool dumped = false;
        CEquipTraverser traverser = new((int)EQUIP_CARGO);
        for (CECargo? cargo = (CECargo?)ceqobj().equipManager.Traverse(traverser); cargo != null;
            cargo = (CECargo?)ceqobj().equipManager.Traverse(traverser))
        {
            if (cargo.GetContainer() != null)
            {
                continue;
            }

            EquipDesc item = new();
            if (!cargo.GetEquipDesc(item))
            {
                continue;
            }

            uint inflictor = damage.get_inflictor_owner_player();
            if (CObjectCast<CSolar>(CBase_state.cobj) != null && !LootAllowed(inflictor, CBase_state.cobj))
            {
                continue;
            }

            dumped = true;
            if (hardpoint != null)
            {
                item.set_hardpoint(hardpoint);
            }

            StdVector<LootLaunch> loot = new();
            if (make_loot(item, loot) != 0)
            {
                starSystem.create_loot(get_id(), LOOT_DROPPED, loot.data(), (uint)loot.size());
            }

            damage.add_damage_entry(cargo.GetID(), 0.0f, DamageEntry.SubObjFate.SOF_DESTROYED);
            NoteLootVisit(CBase_state.cobj, damage.get_inflictor_owner_player());
        }
        return dumped;
    }

    public bool destroy_shields(DamageList damage)
    {
        CEquipTraverser traverser = new((int)EQUIP_SHIELD);
        for (CEquip? shield = ceqobj().equipManager.Traverse(traverser); shield != null;
            shield = ceqobj().equipManager.Traverse(traverser))
        {
            damage_shield(shield, -1.0f, damage);
        }
        return true;
    }

    public override void process_damage_hit(in DamageHit hit, DamageList damage)
    {
        base.process_damage_hit(hit, damage);
        if (hit.subObj == SUBOBJ_ID_ROOT)
        {
            return;
        }

        if (SubObjectID.IsArchGroupID(hit.subObj))
        {
            CArchGroup? group = ceqobj().archGroupManager.FindByID(hit.subObj);
            if (group != null)
            {
                damage_collision_group(group, hit.damage, damage);
            }
        }
        else if (SubObjectID.IsEquipID(hit.subObj))
        {
            CEquip? equip = ceqobj().equipManager.FindByID(hit.subObj);
            if (equip != null)
            {
                if (equip.GetType() != EQUIP_SHIELD)
                {
                    damage_equipment(equip, hit.damage, damage);
                }
                else
                {
                    damage_shield(equip, hit.damage, damage);
                }
            }
        }
    }

    public override void process_munition_impact(MunitionImpact impact, DamageList damage)
    {
        CEqObj? eqobj = ceqobj();
        IBehaviorManager? behavior = eqobj.get_behavior_interface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.type = BEHAVIOR_MSG_MUNITION_HIT;
            message.data = impact.attackerID;
            behavior.receive(message);
        }

        if (impact.subObj == SUBOBJ_ID_ROOT || impact.subObj == SUBOBJ_ID_NONE)
        {
            damage_hull(impact.munition.hullDamage, damage);
            damage_energy(impact.munition.energyDamage, damage);
        }
        else if (SubObjectID.IsArchGroupID(impact.subObj))
        {
            CArchGroup? group = eqobj.archGroupManager.FindByID(impact.subObj);
            if (group != null)
            {
                damage_collision_group(group, impact.munition.hullDamage, damage);
                damage_energy(impact.munition.energyDamage, damage);
            }
        }
        else if (SubObjectID.IsEquipID(impact.subObj))
        {
            CEquip? equip = eqobj.equipManager.FindByID(impact.subObj);
            if (equip != null)
            {
                if (equip.GetType() != EQUIP_SHIELD)
                {
                    damage_equipment(equip, impact.munition.hullDamage, damage);
                    damage_energy(impact.munition.energyDamage, damage);
                }
                else
                {
                    munition_hit_shield((CEShield)equip, impact.munition, damage);
                }
            }
        }
    }

    public void munition_hit_shield(CEShield? shield, Archetype.Munition? munition, DamageList damage)
    {
        float total = munition.hullDamage * ShieldEquipConsts.HULL_DAMAGE_FACTOR + munition.energyDamage;
        damage_shield(shield, shield.GetWeaponModifier(munition.weaponType) * total, damage);
    }

    public override void process_explosion_damage(ExplosionDamageEvent explosion, DamageList damage)
    {
        if (!process_explosion_damage_shield(explosion, damage))
        {
            process_explosion_damage_hull(explosion, damage);
            process_explosion_damage_external(explosion, damage);
            process_explosion_damage_energy(explosion, damage);
        }
    }

    public virtual void process_explosion_damage_hull(ExplosionDamageEvent explosion, DamageList damage)
    {
        CEqObj? eqobj = ceqobj();

        float radius = 0.0f;
        Vector center = default;
        eqobj.get_explosion_dmg_bounding_sphere(ref radius, ref center);
        int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
        if (thirds != 0)
        {
            float hull = (thirds / 3.0f) * explosion.explosion.hullDamage;
            damage_hull(eqobj.get_archetype().explosionResistance * hull, damage);
        }
    }

    public void process_explosion_damage_external(ExplosionDamageEvent explosion, DamageList damage)
    {
        CEqObj? eqobj = ceqobj();

        CEquipTraverser traverser = new((int)EQUIP_ATTACHED_NO_SHIELD);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
            equip = eqobj.equipManager.Traverse(traverser))
        {
            CAttachedEquip attached = (CAttachedEquip)equip;
            float radius = 0.0f;
            Vector center = default;
            attached.GetRadius(ref radius);
            attached.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
            if (thirds != 0)
            {
                float hull = (thirds / 3.0f) * explosion.explosion.hullDamage;
                damage_equipment(attached, attached.AttachedEquipArch().explosionResistance * hull, damage);
            }
        }

        CArchGrpTraverser groups = new();
        for (CArchGroup? group = eqobj.archGroupManager.Traverse(groups); group != null;
            group = eqobj.archGroupManager.Traverse(groups))
        {
            float radius = 0.0f;
            Vector center = default;
            group.GetRadius(ref radius);
            group.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
            if (thirds != 0)
            {
                float hull = (thirds / 3.0f) * explosion.explosion.hullDamage;
                damage_collision_group(group, group.ExplosionResistance() * hull, damage);
            }
        }
    }

    public void process_explosion_damage_energy(ExplosionDamageEvent explosion, DamageList damage)
    {
        CEqObj? eqobj = ceqobj();
        if (eqobj.get_max_power() < 0.0f || explosion.explosion.energyDamage == 0.0f)
        {
            return;
        }

        Vector center = default;
        float radius = eqobj.get_physical_radius_r(ref center);
        int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
        if (thirds != 0)
        {
            float resistance = eqobj.get_archetype().explosionResistance;
            damage_energy((thirds / 3.0f) * explosion.explosion.energyDamage * resistance, damage);
        }
    }

    public bool process_explosion_damage_shield(ExplosionDamageEvent explosion, DamageList damage)
    {
        bool shielded = false;
        CEqObj? eqobj = ceqobj();

        CEquipTraverser traverser = new((int)EQUIP_SHIELD);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
            equip = eqobj.equipManager.Traverse(traverser))
        {
            if (!equip.IsFunctioning())
            {
                continue;
            }
            shielded = true;

            CAttachedEquip shield = (CAttachedEquip)equip;
            float radius = 0.0f;
            Vector center = default;
            shield.GetRadius(ref radius);
            shield.GetCenterOfMass(ref center);
            int thirds = ExplosionThirds(explosion.explosion, explosion.position, center, radius);
            if (thirds != 0)
            {
                float total = (explosion.explosion.hullDamage * ShieldEquipConsts.HULL_DAMAGE_FACTOR +
                    explosion.explosion.energyDamage) * (thirds / 3.0f);
                damage_shield(shield, shield.AttachedEquipArch().explosionResistance * total, damage);
            }
        }
        return shielded;
    }

    public void destroy_cargo_pod(CEquip? pod, DamageEntry.SubObjFate fate, DamageList damage)
    {
        CECargo? cargo = ((CECargoPod)pod).GetContents();
        if (cargo != null)
        {
            if (fate == DamageEntry.SubObjFate.SOF_LOOT || fate == DamageEntry.SubObjFate.SOF_LOOT_SILENT)
            {
                uint inflictor = damage.get_inflictor_owner_player();
                if (CObjectCast<CSolar>(CBase_state.cobj) == null || LootAllowed(inflictor, CBase_state.cobj))
                {
                    EquipDesc item = new();
                    if (fate == DamageEntry.SubObjFate.SOF_LOOT)
                    {
                        EquipLootMessage message = new();
                        message.system = starSystem.get_id();
                        message.@object = get_id();
                        message.inflictor = damage.get_inflictor_id();
                        message.cause = (uint)damage.get_cause();
                        cargo.GetEquipDesc(message.item);
                        SendControllerMessage((int)CONTROLLER_MSG_EQUIPMENT_LOOT, message);
                        item.CopyFrom(message.item);
                    }
                    else
                    {
                        cargo.GetEquipDesc(item);
                    }

                    if (item.get_count() > 0 && item.get_status() > 0.0f)
                    {
                        LootLaunch loot = new();
                        if (make_equipment_loot(pod, loot))
                        {
                            loot.contentsHitPts = item.get_status() * loot.contents.hitPoints;
                            loot.units = (uint)item.get_count();
                            starSystem.create_loot(get_id(), damage.get_cause() == DC_TRACTOR ? LOOT_JETTISONED : LOOT_DROPPED, [loot], 1);
                            NoteLootVisit(CBase_state.cobj, damage.get_inflictor_owner_player());
                        }
                    }
                    else
                    {
                        fate = DamageEntry.SubObjFate.SOF_DEBRIS;
                    }
                }
                damage.add_damage_entry(cargo.GetID(), 0.0f, DamageEntry.SubObjFate.SOF_DESTROYED);
            }
            else if (fate == DamageEntry.SubObjFate.SOF_DEBRIS)
            {
                destroy_equipment(cargo, DamageEntry.SubObjFate.SOF_LOOT, damage);
            }
            else
            {
                damage.add_damage_entry(cargo.GetID(), 0.0f, DamageEntry.SubObjFate.SOF_DESTROYED);
            }
        }
        damage.add_damage_entry(pod.GetID(), 0.0f, fate);
    }

    public void destroy_equipment(CEquip? equip, DamageEntry.SubObjFate fate, DamageList damage)
    {
        if (equip.IsDestroyed())
        {
            return;
        }

        if (equip.GetType() == EQUIP_CARGO_POD)
        {
            destroy_cargo_pod(equip, fate, damage);
            return;
        }

        if (fate == DamageEntry.SubObjFate.SOF_LOOT || fate == DamageEntry.SubObjFate.SOF_LOOT_SILENT)
        {
            uint inflictor = damage.get_inflictor_owner_player();
            if (!equip.IsLootable() || equip.IsDisabled() || (CObjectCast<CSolar>(CBase_state.cobj) != null && !LootAllowed(inflictor, CBase_state.cobj)))
            {
                fate = DamageEntry.SubObjFate.SOF_DEBRIS;
            }
            else
            {
                EquipDesc item = new();
                if (fate == DamageEntry.SubObjFate.SOF_LOOT)
                {
                    EquipLootMessage message = new();
                    message.system = starSystem.get_id();
                    message.@object = get_id();
                    message.inflictor = damage.get_inflictor_id();
                    message.cause = (uint)damage.get_cause();
                    equip.GetEquipDesc(message.item);
                    SendControllerMessage((int)CONTROLLER_MSG_EQUIPMENT_LOOT, message);
                    item.CopyFrom(message.item);
                }
                else
                {
                    equip.GetEquipDesc(item);
                }

                if (item.get_count() > 0 && item.get_status() > 0.0f)
                {
                    CAttachedEquip? attached = CAttachedEquip.cast(equip);
                    if (attached != null)
                    {
                        LootLaunch loot = new();
                        if (make_equipment_loot(attached, loot))
                        {
                            loot.hitPts = loot.contentsHitPts = item.get_status() * loot.contents.hitPoints;
                            starSystem.create_loot(get_id(), damage.get_cause() == DC_TRACTOR ? LOOT_JETTISONED : LOOT_DROPPED, [loot], 1);
                        }
                    }
                    else
                    {
                        StdVector<LootLaunch> loot = new();
                        if (make_loot(item, loot) != 0)
                        {
                            starSystem.create_loot(get_id(), LOOT_DROPPED, loot.data(), (uint)loot.size());
                        }
                    }
                    NoteLootVisit(CBase_state.cobj, damage.get_inflictor_owner_player());
                }
                else
                {
                    fate = DamageEntry.SubObjFate.SOF_DEBRIS;
                }
            }
        }
        damage.add_damage_entry(equip.GetID(), 0.0f, fate);
    }

    public override bool damage_hull(float damage, DamageList damage_list)
    {
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);

            CEquip? armor = ceqobj().equipManager.FindFirst(EQUIP_ARMOR);
            if (armor != null)
            {
                damage /= ((CEArmor)armor).ArmorArch().hitPtsScale;
            }
        }
        return base.damage_hull(damage, damage_list);
    }

    public bool damage_equipment(CEquip? equip, float damage, DamageList damage_list)
    {
        if (damage == 0.0f || equip.IsDestroyed())
        {
            return false;
        }

        float hitPts = damage_list.get_hit_pts_left(equip.GetID());
        if (hitPts < 0.0f)
        {
            hitPts = equip.GetHitPoints();
        }

        float newHitPts = hitPts;
        if (damage > 0.0f)
        {
            if (CAttachedEquip.cast(equip) != null && csimple().GetOwnerPlayer() != 0)
            {
                damage = PlayerScaled(this, damage / PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE);
            }
            newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPts = 0.0f;
        }

        if (ignores_damage(damage_list))
        {
            float minRelative = 1.0f - get_max_hit_pts_loss();
            float maxHitPts = equip.GetMaxHitPoints();
            if ((maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f) < minRelative)
            {
                newHitPts = hitPts;
            }
            else if (newHitPts / maxHitPts < minRelative)
            {
                newHitPts = maxHitPts * minRelative;
            }
        }

        if (newHitPts == hitPts)
        {
            return false;
        }

        if (newHitPts > 0.0f)
        {
            damage_list.add_damage_entry(equip.GetID(), newHitPts, DamageEntry.SubObjFate.SOF_ALIVE);
            return false;
        }

        DamageEntry.SubObjFate fate = DamageEntry.SubObjFate.SOF_DEBRIS;
        if (!SinglePlayer() && ceqobj().recovers && CELauncher.cast(equip) != null)
        {
            fate = DamageEntry.SubObjFate.SOF_ALIVE;
        }
        destroy_equipment(equip, fate, damage_list);
        return true;
    }

    public bool damage_shield(CEquip? shield, float damage, DamageList damage_list)
    {
        if (damage == 0.0f || shield.IsDestroyed())
        {
            return false;
        }

        float hitPts = damage_list.get_hit_pts_left(shield.GetID());
        if (hitPts < 0.0f)
        {
            hitPts = shield.GetHitPoints();
        }

        float newHitPts = hitPts;
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);
            newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPts = 0.0f;
        }

        if (ignores_damage(damage_list))
        {
            float maxLoss = get_max_hit_pts_loss();
            if (maxLoss > 0.0f)
            {
                float maxHitPts = shield.GetMaxHitPoints();
                float newRelative = maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f;
                float relative = maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f;
                float minRelative = 1.0f - maxLoss;
                if (newRelative < minRelative)
                {
                    newHitPts = relative < minRelative ? hitPts : shield.GetMaxHitPoints() * minRelative;
                }
            }
            else
            {
                newHitPts = hitPts;
            }
        }

        bool crossed = false;
        if (newHitPts != hitPts)
        {
            damage_list.add_damage_entry(shield.GetID(), newHitPts, DamageEntry.SubObjFate.SOF_ALIVE);

            float maxHitPts = shield.GetMaxHitPoints();
            float newRelative = maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f;
            float threshold = ((CEShield)shield).offlineThreshold;
            if (shield.GetRelativeHealth() > threshold)
            {
                crossed = newRelative < threshold;
            }
            else
            {
                crossed = newRelative > threshold;
            }
        }
        return crossed;
    }

    public void destroy_collision_group(CArchGroup? group, DamageEntry.SubObjFate fate, DamageList damage, bool contents)
    {
        if (group.state == 2 || group.state == 3 || (group.GetHitPoints() <= 0.0f && group.fate == fate))
        {
            return;
        }

        if (group.DestroysParent())
        {
            damage.set_destroyed(true);
            return;
        }

        damage_linked_equipment(group, damage);
        if (contents)
        {
            destroy_group_contents(group, damage);
        }
        damage.add_damage_entry(group.GetID(), 0.0f, fate);
    }

    public bool damage_collision_group(CArchGroup? group, float damage, DamageList damage_list)
    {
        if (damage == 0.0f || group.state == 2 || group.state == 3 || group.GetHitPoints() <= 0.0f)
        {
            return false;
        }

        float hitPts = damage_list.get_hit_pts_left(group.GetID());
        if (hitPts < 0.0f)
        {
            hitPts = group.GetHitPoints();
        }

        float newHitPts = hitPts;
        if (damage > 0.0f)
        {
            float scaled = damage;
            CEquip? armor = ceqobj().equipManager.FindFirst(EQUIP_ARMOR);
            if (armor != null)
            {
                scaled = damage / ((CEArmor)armor).ArmorArch().hitPtsScale;
            }

            if (csimple().GetOwnerPlayer() != 0)
            {
                scaled = PlayerScaled(this, scaled / PLAYER_COLLISION_GROUP_HIT_PTS_SCALE);
            }
            newHitPts = hitPts - scaled > 0.0f ? hitPts - scaled : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPts = 0.0f;
        }

        if (ignores_damage(damage_list))
        {
            float minRelative = 1.0f - get_max_hit_pts_loss();
            float maxHitPts = group.GetMaxHitPoints();
            if ((maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f) < minRelative)
            {
                newHitPts = hitPts;
            }
            else if ((maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f) < minRelative)
            {
                newHitPts = maxHitPts * minRelative;
            }
        }

        bool destroyed = false;
        if (newHitPts != hitPts)
        {
            bool burning = is_fuse_burning() && damage_list.get_cause() < DC_NON_COMBAT;
            if (newHitPts <= 0.0f && !burning)
            {
                destroy_collision_group(group, DamageEntry.SubObjFate.SOF_DEBRIS, damage_list, true);
                destroyed = true;
            }
            else
            {
                damage_list.add_damage_entry(group.GetID(), newHitPts, DamageEntry.SubObjFate.SOF_ALIVE);
                destroyed = newHitPts <= 0.0f;
            }
        }

        return (group.IsRootHealthProxy() && damage_hull(damage, damage_list)) || destroyed;
    }

    public void damage_linked_equipment(CArchGroup? group, DamageList damage)
    {
        uint type = group.LinkedEquipmentType();
        if (type == 0)
        {
            return;
        }

        if (type == EQUIP_SHIELD)
        {
            SERVER_ERROR("Server/Space/EqObj.cpp", 1677, "%s", "Implement me!  Linked shield damage!");
            return;
        }

        CEqObj? eqobj = ceqobj();
        CEquipTraverser traverser = new((int)type);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
            equip = eqobj.equipManager.Traverse(traverser))
        {
            damage_equipment(equip, group.LinkedEquipmentDamage() * equip.GetMaxHitPoints(), damage);
        }
    }

    public void destroy_group_contents(CArchGroup? group, DamageList damage)
    {
        CEqObj? eqobj = ceqobj();

        CEquipTraverser traverser = new((int)EQUIP_GROUP_CONTENTS);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null;
            equip = eqobj.equipManager.Traverse(traverser))
        {
            if (group.IsInstInGroup(((CExternalEquip)equip).GetParentConnector(false)))
            {
                uint type = equip.GetType();
                if (type != EQUIP_LIGHT && type != EQUIP_ATTACHED_FX)
                {
                    destroy_equipment(equip, DamageEntry.SubObjFate.SOF_DESTROYED, damage);
                }
            }
        }

        CArchGrpTraverser groups = new();
        for (CArchGroup? other = eqobj.archGroupManager.Traverse(groups); other != null;
            other = eqobj.archGroupManager.Traverse(groups))
        {
            if (group.GetID() != other.GetID() && group.IsInstInGroup(other.GetRootIndex()))
            {
                destroy_collision_group(other, DamageEntry.SubObjFate.SOF_DESTROYED, damage, false);
            }
        }
    }

    public bool damage_energy(float damage, DamageList damage_list)
    {
        if (damage == 0.0f)
        {
            return false;
        }

        CEqObj? eqobj = ceqobj();
        if (eqobj.get_max_power() <= 0.0f)
        {
            return false;
        }

        float power = damage_list.get_hit_pts_left(SUBOBJ_ID_POWER);
        if (power < 0.0f)
        {
            power = eqobj.get_power();
        }

        float newPower = power;
        if (damage > 0.0f)
        {
            damage = PlayerScaled(this, damage);
            newPower = power - damage > 0.0f ? power - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newPower = 0.0f;
        }

        if (ignores_damage(damage_list))
        {
            float maxPower = eqobj.get_max_power();
            float minRelative = 1.0f - get_max_hit_pts_loss();
            float scale = 1.0f / maxPower;
            if (power * scale < minRelative)
            {
                newPower = power;
            }
            else if (newPower * scale < minRelative)
            {
                newPower = minRelative * maxPower;
            }
        }

        if (newPower == power)
        {
            return false;
        }
        damage_list.add_damage_entry(SUBOBJ_ID_POWER, newPower, DamageEntry.SubObjFate.SOF_ALIVE);
        return newPower <= 0.0f;
    }

    public override void limit_damage(DamageList damage, float relative_health)
    {
        base.limit_damage(damage, relative_health);

        CEquipTraverser traverser = new(-1, true);
        for (CEquip? equip = ceqobj().equipManager.Traverse(traverser); equip != null;
            equip = ceqobj().equipManager.Traverse(traverser))
        {
            if (equip.IsDestroyed())
            {
                damage.add_damage_entry(equip.GetID(), 0.0f, DamageEntry.SubObjFate.SOF_DISAPPEAR);
            }
            else if (equip.GetRelativeHealth() < relative_health)
            {
                damage.add_damage_entry(equip.GetID(), equip.GetHitPoints(), DamageEntry.SubObjFate.SOF_ALIVE);
            }
        }

        CArchGrpTraverser groups = new();
        for (CArchGroup? group = ceqobj().archGroupManager.Traverse(groups); group != null;
            group = ceqobj().archGroupManager.Traverse(groups))
        {
            if (group.GetRelativeHealth() < relative_health)
            {
                damage.add_damage_entry(group.GetID(), group.GetHitPoints(), DamageEntry.SubObjFate.SOF_ALIVE);
            }
        }
    }

    public override void apply_damage_list(DamageList damage)
    {
        if (in_damage_callback())
        {
            SERVER_ERROR("Server/Space/EqObj.cpp", 1808, "ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
                CBase_state.cobj.get_archetype().archID.get_string(), DamageList.DmgCauseToString(damage.get_cause()));
        }

        set_damage_callback(true);

        if (ceqobj().get_relative_health() > 0.0)
        {
            lastDamageTime = Timing.read();
        }

        if (!damage.damageEntries.empty())
        {
            foreach (ref var entry in damage.damageEntries)
            {
                if (entry.subObj == SUBOBJ_ID_ROOT)
                {
                    apply_hull_damage(damage, entry);
                }
                else if (entry.subObj == SUBOBJ_ID_POWER)
                {
                    apply_energy_damage(damage, entry);
                }
                else if (SubObjectID.IsArchGroupID(entry.subObj))
                {
                    apply_group_damage(damage, ref entry);
                }
                else if (SubObjectID.IsEquipID(entry.subObj))
                {
                    apply_equipment_damage(damage, entry);
                }
            }

            if (!SinglePlayer())
            {
                CEqObj? eqobj = ceqobj();
                eqobj.destroy_sub_objs(damage, false);
                eqobj.equipManager.CleanUp();
            }

            starSystem.damage_applied(this, damage);
        }

        if (damage.is_destroyed() && !ignores_damage(damage) && (!is_fuse_burning() || damage.get_cause() >= DC_NON_COMBAT) &&
            !is_dead() && !ceqobj().recovers)
        {
            object_destroyed(FUSE, damage.get_inflictor_id());
        }

        set_damage_callback(false);
    }

    public void apply_hull_damage(DamageList damage, in DamageEntry entry)
    {
        CEqObj? eqobj = ceqobj();

        DamageMessage message = new();
        message.system = starSystem.get_id();
        message.inflictor = damage.get_inflictor_id();
        message.@object = get_id();
        message.cause = (uint)damage.get_cause();
        message.damage = eqobj.get_hit_pts() - entry.health;
        message.relativeDamage = message.damage / eqobj.eqobjarch().hitPoints;
        message.relativeHealth = entry.health / eqobj.eqobjarch().hitPoints;
        SendDamage(eqobj, message);

        if (eqobj.get_hit_pts() != entry.health)
        {
            uint inflictor = damage.get_inflictor_id();
            float hit_pts = eqobj.get_hit_pts();
            Archetype.FuseIgnitionList fuseIgnitions = eqobj.eqobjarch().fuseIgnitions;
            BurnFuses(fuseIgnitions, hit_pts, entry.health,
                (fuse) => { light_fuse(inflictor, fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT, -1.0f); },
                (fuse) => { unlight_fuse(fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT); });
        }

        base.apply_damage_entry(entry);
    }

    public void apply_equipment_damage(DamageList damage, in DamageEntry entry)
    {
        CEqObj? eqobj = ceqobj();
        CEquip? equip = eqobj.equipManager.FindByID(entry.subObj);
        if (equip == null || equip.IsDestroyed())
        {
            return;
        }

        if (equip.GetRelativeHealth() > 0.0 && CELauncher.cast(equip) != null)
        {
            SrvLauncher? launcher = (SrvLauncher?)find_server_equip(entry.subObj);
            if (launcher != null)
            {
                launcher.lastDamage = Timing.read();
            }
        }

        DamageMessage message = new();
        message.system = starSystem.get_id();
        message.inflictor = damage.get_inflictor_id();
        message.@object = get_id();
        message.cause = (uint)damage.get_cause();
        message.equipType = equip.GetType();
        message.damage = equip.GetHitPoints() - entry.health;
        float maxHitPts = equip.GetMaxHitPoints();
        message.relativeDamage = maxHitPts != 0.0f ? message.damage / maxHitPts : 0.0f;
        message.relativeHealth = maxHitPts != 0.0f ? entry.health / maxHitPts : 0.0f;
        SendDamage(eqobj, message);

        if (damage.get_cause() == DC_SHIELD_BATTERY)
        {
            ((CEShield)equip).ShieldBatteryBoost(entry.health);
        }
        else if (equip.GetType() == EQUIP_CARGO && ((CECargo)equip).GetCount() > 1 && entry.health == 0.0f)
        {
            ((CECargo)equip).RemoveFromStack(1);
        }
        else
        {
            equip.SetHitPoints(entry.health);
        }
    }

    public void apply_group_damage(DamageList damage, ref DamageEntry entry)
    {
        CEqObj? eqobj = ceqobj();
        CArchGroup? group = eqobj.archGroupManager.FindByID(entry.subObj);
        if (entry.fate != DamageEntry.SubObjFate.SOF_ALIVE)
        {
            dockings.clear();
            if (entry.fate == DamageEntry.SubObjFate.SOF_LOOT)
            {
                SERVER_WARNING("Server/Space/EqObj.cpp", 1940, "%s", "Persistent CArchGroups not supported.");
            }
        }

        DamageMessage message = new();
        message.system = starSystem.get_id();
        message.inflictor = damage.get_inflictor_id();
        message.@object = get_id();
        message.groupType = group.GetCollisionGroupType();
        message.cause = (uint)damage.get_cause();
        message.damage = group.GetHitPoints() - entry.health;
        float maxHitPts = group.GetMaxHitPoints();
        message.relativeDamage = maxHitPts != 0.0f ? message.damage / maxHitPts : 0.0f;
        message.relativeHealth = maxHitPts != 0.0f ? entry.health / maxHitPts : 0.0f;
        SendDamage(eqobj, message);

        if (group.GetHitPoints() != entry.health)
        {
            uint inflictor = damage.get_inflictor_id();
            ushort id = group.GetID();
            float hit_pts = group.GetHitPoints();
            Archetype.FuseIgnitionList fuseIgnitions = group.FuseIgnitions();
            BurnFuses(fuseIgnitions, hit_pts, entry.health,
                (fuse) => { light_fuse(inflictor, fuse.fuse, id, fuse.fuseT, -1.0f); },
                (fuse) => { unlight_fuse(fuse.fuse, id, fuse.fuseT); });
        }

        if (is_fuse_burning() && damage.get_cause() < DC_NON_COMBAT)
        {
            entry.fate = DamageEntry.SubObjFate.SOF_ALIVE;
        }

        group.SetHitPoints(entry.health);
    }

    public void apply_energy_damage(DamageList damage, in DamageEntry entry)
    {
        CEqObj? eqobj = ceqobj();

        DamageMessage message = new();
        message.system = starSystem.get_id();
        message.inflictor = damage.get_inflictor_id();
        message.@object = get_id();
        message.equipType = EQUIP_POWER;
        message.cause = (uint)damage.get_cause();
        message.damage = eqobj.get_power() - entry.health;
        message.relativeDamage = message.damage / eqobj.get_max_power();
        message.relativeHealth = entry.health / eqobj.get_max_power();
        SendDamage(eqobj, message);

        eqobj.set_power(entry.health);
    }

    public int make_loot(EquipDesc item, StdVector<LootLaunch> loot)
    {
        Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
        if (equipment == null)
        {
            return 0;
        }

        LootLaunch launch = new();
        launch.contents = equipment;
        launch.contentsHitPts = item.get_status() * launch.contents.hitPoints;
        launch.crate = equipment.get_loot_appearance();
        launch.hitPts = launch.crate.hitPoints;
        launch.temporary = item.get_temporary();
        launch.orientation = get_orientation();
        launch.position = get_position();

        if (!item.is_internal())
        {
            CEquip? equip = ceqobj().equipManager.FindByID(item.get_id());
            CExternalEquip? external = null;
            if (equip != null)
            {
                external = equip.GetType() == EQUIP_CARGO ? (CExternalEquip?)((CECargo)equip).GetContainer() : CExternalEquip.cast(equip);
            }

            if (external != null)
            {
                external.GetCenterOfMass(ref launch.position);
            }
            else
            {
                HardpointPosition(get_index(), item.get_hardpoint(), ref launch.position, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
            }
        }

        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        int count = 0;
        int units = item.get_count();
        uint perLoot = equipment.unitsPerContainer;
        while (units > 0)
        {
            if (!item.get_temporary() && count >= MAX_LOOT_PER_ITEM)
            {
                break;
            }

            launch.id = ids.AllocateObjectID();
            launch.units = (uint)units <= perLoot ? (uint)units : perLoot;

            launch.velocity = get_velocity();
            double speed = Globals.RandomFraction();
            launch.velocity += random_on_unit_sphere() * (float)(speed + speed) * LOOT_LAUNCH_SPEED;

            Vector spinI = launch.orientation.GetI() * (float)(Globals.RandomFraction() * 0.8 - 0.4);
            launch.angularVelocity = launch.orientation.GetK() * (float)(Globals.RandomFraction() * 0.8 - 0.4) + spinI;

            loot.push_back(launch.Clone());
            count++;
            units -= (int)launch.units;
        }
        return count;
    }

    public bool make_equipment_loot(CEquip? equip, LootLaunch loot)
    {
        CAttachedEquip attached = (CAttachedEquip)equip;

        loot.id = CFLIDMaker.GetInstance().AllocateObjectID();
        loot.crate = equip.EquipArch();
        loot.hitPts = equip.GetHitPoints();
        if (equip.GetType() == EQUIP_CARGO_POD)
        {
            CECargo? cargo = CECargoPod.cast(equip).GetContents();
            loot.contents = cargo.EquipArch();
            loot.contentsHitPts = cargo.GetHitPoints();
            loot.units = cargo.GetCount();
        }
        else
        {
            loot.contentsHitPts = loot.hitPts;
            loot.contents = loot.crate;
            loot.units = 1;
        }

        attached.GetCenterOfMass(ref loot.position);
        int index = attached.GetRootIndex();
        loot.position = DALib.Engine.GetPosition(index);
        loot.orientation = DALib.Engine.GetOrientation(index);

        Vector linear = default;
        Vector impulse = default;
        Vector angular = default;
        ComputeExplosiveImpulses(index, ref linear, ref impulse, ref angular);
        impulse *= attached.AttachedEquipArch().childImpulse / attached.AttachedEquipArch().mass;
        impulse *= (float)(Globals.RandomFraction() * 0.5 + 0.75);

        attached.GetVelocity(ref loot.velocity);
        loot.velocity += impulse;

        float spinZ = Globals.RandomFraction();
        float spinY = Globals.RandomFraction();
        float spinX = Globals.RandomFraction();
        loot.angularVelocity = new Vector(spinX, spinY, spinZ);
        loot.angularVelocity *= (float)((Globals.RandomFraction() * 3.0 + 2.0) / loot.angularVelocity.Magnitude());
        loot.temporary = equip.IsTemporary();
        return true;
    }

    public virtual bool light_fuse(uint inflictor, in ID_String fuse, ushort sub_obj, float fuse_t, float lifetime)
    {
        bool lit = false;
        bool burning = false;

        foreach (var lighted in fuses)
        {
            if (lighted.Name().id == fuse.id)
            {
                lit = true;
                burning = lighted.IgniteAt(inflictor, sub_obj, fuse_t);
                lifetime = -1.0f;
                break;
            }
        }

        if (!lit)
        {
            StdMap<uint, ServerFuse?> known = ServerFuseDB.GetFuses();
            StdMap<uint, ServerFuse?>.Iterator found = known.find(fuse.id);
            ServerFuse? original = found != known.end() ? found.Value.second : null;
            if (original == null)
            {
                SERVER_WARNING("Server/Space/EqObj.cpp", 2141, "Fuse(%s) not found in FuseDB. Aborting.", fuse.get_string());
            }
            else
            {
                lit = true;
                burning = true;
                fuses.emplace_back(original.Clone());

                ServerFuse added = fuses.back();
                added.SetOwner(this);
                added.RandomizeActions();
                if (!dying && added.DestroysRoot())
                {
                    dying = true;

                    DeathFuseMessage message = new();
                    message.system = starSystem.get_id();
                    message.@object = get_id();
                    get_type(ref message.type);
                    message.time = 0.0f;
                    SendControllerMessage((int)CONTROLLER_MSG_DEATH_FUSE, message);

                    if (added.Lifetime() < message.time)
                    {
                        lifetime = message.time;
                        added.OverrideLifetime(message.time);
                    }
                }
                else if (lifetime != -1.0f)
                {
                    added.OverrideLifetime(lifetime);
                }

                added.IgniteAt(inflictor, sub_obj, fuse_t);
            }
        }

        if (starSystem != null && burning)
        {
            FLPACKET_BURNFUSE info = new();
            info.unknown00 = inflictor;
            info.unknown04 = get_id();
            info.unknown08 = fuse.id;
            info.unknown0C = sub_obj;
            info.unknown10 = fuse_t;
            info.unknown14 = lifetime;
            info.unknown18 = 1;
            starSystem.burn_fuse(info);
        }
        return lit;
    }

    public bool unlight_fuse(in ID_String fuse, ushort sub_obj, float fuse_t)
    {
        foreach (var lighted in fuses)
        {
            if (lighted.Name().id == fuse.id)
            {
                if (lighted.UnBurn(sub_obj, fuse_t) && starSystem != null)
                {
                    FLPACKET_BURNFUSE info = new();
                    info.unknown04 = get_id();
                    info.unknown08 = fuse.id;
                    info.unknown0C = sub_obj;
                    info.unknown10 = fuse_t;
                    info.unknown18 = 0;
                    starSystem.burn_fuse(info);
                }
                return true;
            }
        }
        return false;
    }

    public bool is_fuse_burning()
    {
        foreach (var fuse in fuses)
        {
            if (fuse.IsDeathFuse() && !fuse.IsSpent())
            {
                return true;
            }
        }
        return false;
    }

    public void decay_cargo(float delta)
    {
        CEqObj? eqobj = ceqobj();

        if (CObjectCast<CSolar>(eqobj) != null || !eqobj.equipManager.HasDecayingCargo())
        {
            return;
        }
        uint owner = csimple().GetOwnerPlayer();
        if (Players.is_valid(owner) && Players[owner].tradeOffer != null)
        {
            return;
        }

        DamageList damage = new();
        damage.set_cause(DC_DECAY);

        CEquipTraverser traverser = new((int)EQUIP_CARGO);
        for (CECargo? cargo = (CECargo?)eqobj.equipManager.Traverse(traverser); cargo != null;
            cargo = (CECargo?)eqobj.equipManager.Traverse(traverser))
        {
            if (cargo.GetCount() == 0)
            {
                continue;
            }

            float loss = cargo.GetDecayDamagePerSecond() * delta;
            if (loss > 0.0f)
            {
                float hitPts = cargo.GetHitPoints() - loss > 0.0f ? cargo.GetHitPoints() - loss : 0.0f;
                DamageEntry.SubObjFate fate = hitPts == 0.0f && cargo.GetCount() == 1 ? DamageEntry.SubObjFate.SOF_DESTROYED :
                    DamageEntry.SubObjFate.SOF_ALIVE;
                damage.add_damage_entry(cargo.GetID(), hitPts, fate);
            }
        }

        if (!damage.damageEntries.empty())
        {
            apply_damage_list(damage);
        }
    }
}

internal static partial class EqObj_cpp
{
    internal const float CARGO_DECAY_INTERVAL = 1.0f;
    internal const float LOOT_LAUNCH_SPEED = 15.0f;
    internal const int MAX_LOOT_PER_ITEM = 6;
    internal const double RECOVERY_TIME = 60.0;

    internal static bool LootAllowed(uint client, CObject? @object)
    {
        if (!Players.is_valid(client))
        {
            return true;
        }
        CSolar? solar = CObjectCast<CSolar>(@object);
        return Players[client].visit_allowed(solar.get_id(), solar.GetVisitValue());
    }

    internal static void NoteLootVisit(CObject? @object, uint client)
    {
        CSolar? solar = CObjectCast<CSolar>(@object);
        if (solar != null && Players.is_valid(client))
        {
            Players[client].add_visit(solar.get_id(), solar.GetVisitValue());
        }
    }

    internal static bool IsThrusting(CShip? ship)
    {
        return (int)ship.get_strafe_dir() != 0 || ship.any_thrusters_on();
    }

    internal static float PlayerScaled(EqObj? @object, float damage)
    {
        uint client = @object.csimple().GetOwnerPlayer();
        uint ship = @object.get_id();
        if (Players.is_valid_ship_owner(client, ship))
        {
            return Players[client].get_damage_scale() * damage;
        }
        return damage;
    }

    internal static void SendDamage(CEqObj? eqobj, DamageMessage message)
    {
        SendControllerMessage((int)CONTROLLER_MSG_DAMAGE, message);

        IBehaviorManager? behavior = eqobj.get_behavior_interface();
        if (behavior != null)
        {
            DamageNotice notice = new();
            notice.system = message.system;
            notice.inflictor = message.inflictor;
            notice.@object = message.@object;
            notice.equipType = message.equipType;
            notice.groupType = message.groupType;
            notice.cause = message.cause;
            notice.damage = message.damage;
            notice.relativeDamage = message.relativeDamage;
            notice.relativeHealth = message.relativeHealth;

            DamageEvent @event = new();
            @event.system = notice.system;
            @event.inflictor = notice.inflictor;
            @event.ship = notice.@object;
            @event.equipType = notice.equipType;
            @event.groupType = notice.groupType;
            @event.type = (int)notice.cause;
            @event.amount = notice.damage;

            BehaviorEvent notify = new();
            notify.type = BEHAVIOR_MSG_DAMAGE;
            notify.data = @event;
            behavior.receive(notify);
        }
    }

    internal static void BurnFuses(Archetype.FuseIgnitionList fuses, float hit_pts, float new_hit_pts, global::System.Action<Archetype.FuseIgnition> light, global::System.Action<Archetype.FuseIgnition> unlight)
    {
        foreach (var fuse in fuses)
        {
            if (hit_pts > new_hit_pts)
            {
                if (hit_pts > fuse.hitPts && fuse.hitPts >= new_hit_pts)
                {
                    light(fuse);
                }
            }
            else if (fuse.hitPts < new_hit_pts && hit_pts <= fuse.hitPts)
            {
                unlight(fuse);
            }
        }
    }
}
