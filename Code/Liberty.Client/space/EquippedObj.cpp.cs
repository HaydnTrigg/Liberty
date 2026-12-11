
using System.Collections.Generic;
namespace Liberty.Client;
using static Liberty.Client.EquippedObj_cpp;

public partial class EquippedObj
{
    public EquippedObj(uint kind) : base(kind)
    {
        cloaked = false;
    }

    protected override void Destruct()
    {
        release_equipment();

        CEqObj? eqobj = GetCEqObj(this);
        LoadFuses(eqobj!.eqobjarch()!.fuseIgnitions, false);

        CArchGrpTraverser traverser = new();
        CArchGroupManager groups = eqobj.archGroupManager;
        for (CArchGroup? group = groups.Traverse(traverser); group != null; group = groups.Traverse(traverser))
        {
            LoadFuses(group.FuseIgnitions(), false);
        }

        foreach (ClientFuse fuse in fuses)
        {
            fuse.Delete();
        }
        base.Destruct();
    }

    public void release_equipment()
    {
        foreach (ClientEquip client in equipment)
        {
            client.Delete();
        }
        equipment.Clear();
    }

    public ClientEquip? get_client_equip(ushort sub_obj)
    {
        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(sub_obj);
        if (equip == null)
        {
            return null;
        }
        foreach (ClientEquip? client in equipment)
        {
            if (client!.equip == equip)
            {
                return client;
            }
        }
        return null;
    }

    public void create_client_equip(uint id)
    {
        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID((ushort)id);
        ClientEquip? client = null;
        switch (equip!.GetType())
        {
            case EquipType.ENGINE:
                client = new CliEngine(equip, this);
                break;
            case EquipType.LIGHT:
                client = new CliRunningLight(equip, this);
                break;
            case EquipType.GUN:
                client = new CliGun(equip, this);
                break;
            case EquipType.MINE_DROPPER:
                client = new CliMineDropper(equip, this);
                break;
            case EquipType.COUNTERMEASURE_DROPPER:
                client = new CliCounterMeasureDropper(equip, this);
                break;
            case EquipType.TRACTOR:
                client = new CliTractor(equip, this);
                break;
            case EquipType.THRUSTER:
                client = new CliThruster(equip, this);
                break;
            case EquipType.SHIELD:
                client = new CliShield(equip, this);
                break;
            case EquipType.SHIELD_GENERATOR:
                client = new CliShieldGenerator(equip, this);
                break;
            case EquipType.ATTACHED_FX:
                client = new CliAttachedFX(equip, this);
                break;
            case EquipType.INTERNAL_FX:
                client = new CliInternalFX(equip, this);
                break;
            case EquipType.TRADE_LANE_EQUIP:
                client = new CliTradeLaneEquip(equip, this);
                break;
            case EquipType.CLOAKING_DEVICE:
                client = new CliCloakingDevice(equip, this);
                break;
            case EquipType.REPAIR_DROID:
                client = new CliRepairDroid(equip, this);
                break;
            default:
                return;
        }
        equipment.Add(client);
    }

    public override ObjectLod get_lod(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod? forced)
    {
        if (GetCEqObj(this)!.cloakPercentage >= 1.0f)
        {
            return new ObjectLod(1, -1);
        }
        return base.get_lod(camera, forced);
    }

    public override void pre_draw()
    {
        base.pre_draw();
    }

    public override ObjectLod draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        float cloak = GetCEqObj(this)!.cloakPercentage;
        if (cloak > 0.0f)
        {
            float opacity = (float)(1.0 - cloak);
            cloaked = true;
            Appearance_SetValue(get_index(), new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(global::System.BitConverter.SingleToUInt32Bits(opacity), null));
            CEqObj? eqobj = CEqObj.cast(CBase_state.cobj);
            if (eqobj != null)
            {
                Archetype.EqObj? arch = (Archetype.EqObj?)eqobj.archetype;
                if (arch != null && !arch.nomad)
                {
                    Appearance_GetMaterial((int)global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Cloak, ref appearance);
                }
            }
        }
        else if (cloaked)
        {
            cloaked = false;
            int index = get_index();
            if (index != -1)
            {
                Appearance_Restore(index);
            }
        }
        return base.draw(camera, lod, appearance);
    }

    public override void apply_damage(DamageList? damage)
    {
        CEqObj? eqobj = GetCEqObj(this);
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            foreach (DamageEntry entry in damage!.damageEntries)
            {
                if (entry.subObj == SUBOBJ_ID_ROOT)
                {
                    eqobj!.set_hit_pts(entry.health);
                }
                else if (entry.subObj == SUBOBJ_ID_POWER)
                {
                    eqobj!.set_power(entry.health);
                }
                else if (SubObjectID.IsEquipID(entry.subObj))
                {
                    CEquip? equip = eqobj!.equipManager.FindByID(entry.subObj);
                    if (equip != null)
                    {
                        if (damage.cause == DC_SHIELD_BATTERY)
                        {
                            ((CEShield)equip).ShieldBatteryBoost(entry.health);
                        }
                        else if (equip.GetType() == EquipType.CARGO && ((CECargo)equip).GetCount() > 1 &&
                            entry.health == 0.0f)
                        {
                            ((CECargo)equip).RemoveFromStack(1);
                        }
                        else
                        {
                            equip.SetHitPoints(entry.health);
                        }
                    }
                }
                else
                {
                    eqobj!.set_sub_obj_hit_pts(entry.subObj, entry.health);
                }
            }
        }

        eqobj!.destroy_sub_objs(damage!, true);
        eqobj.equipManager.CleanUp();
    }

    public override void explode(Vector? position)
    {
        CEqObj? eqobj = GetCEqObj(this);

        CEquipTraverser traverser = new();
        while (eqobj!.equipManager.Traverse(traverser) is CEquip equip)
        {
            if (CAttachedEquip.cast(equip) != null && equip.GetType() != EquipType.SHIELD)
            {
                ((CAttachedEquip)equip).SetFate(DamageEntry.SubObjFate.SOF_DEBRIS);
            }
            equip.Destroy();
        }

        CArchGrpTraverser groups = new();
        while (eqobj.archGroupManager.Traverse(groups) is CArchGroup group)
        {
            if (!group.IsDestroyed())
            {
                group.Kill(DamageEntry.SubObjFate.SOF_DESTROYED);
            }
        }
        eqobj.archGroupManager.DestroyDeadGroups();

        base.explode(position);
    }

    public void make_debris(CObject? part, in ID_String debris_type, ID_String? explosion)
    {
        DebrisArch? arch = Debris_FindArch(debris_type.id);
        if (arch == null)
        {
            GameLog.Warning(
                $"Lancer/space/EquippedObj.cpp(360) : *** WARNING: ID(0x{get_id():X}) Exploding: Couldn't find debris_type[{debris_type.get_string()}] with archetype[{part!.get_archetype()!.archID.get_string()}], using default.");
            arch = Debris_DefaultArch();
        }

        GameObject? debris = Debris_Create(part, arch);
        effects.transfer(part!.index, debris);

        if (explosion is ID_String name && !name.IsEmpty())
        {
            Archetype.Explosion? explosionArch = Archetype.GetExplosion(name);
            if (explosionArch != null)
            {
                debris!.actions.add(Explosion_CreateAction(explosionArch, debris, get_position()));
            }
            else
            {
                GameLog.Warning(
                    $"Lancer/space/EquippedObj.cpp(377) : *** WARNING: Couldn't find separation_explosion[{name.get_string()}], skipping.");
            }
        }
    }

    public override void on_created()
    {
        release_equipment();

        CEqObj? eqobj = GetCEqObj(this);

        CEquipTraverser traverser = new();
        while (eqobj!.equipManager.Traverse(traverser) is CEquip equip)
        {
            create_client_equip(equip.GetID());
        }

        Archetype.EqObj? arch = (Archetype.EqObj?)eqobj.archetype;
        foreach (Archetype.FuseIgnition ignition in arch!.fuseIgnitions)
        {
            if (eqobj.get_hit_pts() <= ignition.hitPts)
            {
                light_fuse(0, ignition.fuse, SUBOBJ_ID_ROOT, ignition.fuseT, -1.0f);
            }
            ClientFuse? fuse = FindFuse(ignition.fuse);
            if (fuse != null)
            {
                fuse.Load();
            }
        }

        CArchGrpTraverser groups = new();
        CArchGroupManager manager = eqobj.archGroupManager;
        for (CArchGroup? group = manager.Traverse(groups); group != null; group = manager.Traverse(groups))
        {
            foreach (Archetype.FuseIgnition ignition in group.FuseIgnitions())
            {
                if (group.GetHitPoints() <= ignition.hitPts)
                {
                    light_fuse(0, ignition.fuse, group.group!.id, ignition.fuseT, -1.0f);
                }
                ClientFuse? fuse = FindFuse(ignition.fuse);
                if (fuse != null)
                {
                    fuse.Load();
                }
            }
        }

        base.on_created();
    }

    public override void update(float dt)
    {
        base.update(dt);

        for (int i = 0; i < equipment.Count;)
        {
            ClientEquip client = equipment[i];
            if (client.update(dt))
            {
                i++;
            }
            else
            {
                client.Delete();
                equipment.RemoveAt(i);
            }
        }

        foreach (ClientFuse fuse in fuses)
        {
            fuse.Burn(dt);
        }
    }

    public override void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other)
    {
        if (SubObjectID.IsShieldEquipID(sub_obj))
        {
            ClientEquip? shield = get_client_equip(sub_obj);
            if (shield != null && shield.equip!.GetType() == EquipType.SHIELD)
            {
                ((CliShield)shield).hit(info, other);
                return;
            }
        }
        base.hit_by_object(info, sub_obj, other);
    }

    public override void hit_by_munition(CollisionInfo info, ushort sub_obj, GameObject? munition)
    {
        if (SubObjectID.IsShieldEquipID(sub_obj))
        {
            ClientEquip? shield = get_client_equip(sub_obj);
            if (shield != null && shield.equip!.GetType() == EquipType.SHIELD)
            {
                ((CliShield)shield).hit_by_munition(info, munition);
                return;
            }
        }
        base.hit_by_munition(info, sub_obj, munition);
    }

    public virtual bool light_fuse(uint inflictor, in ID_String fuse, ushort sub_obj, float fuse_t, float lifetime)
    {
        foreach (ClientFuse burning in fuses)
        {
            if (burning.Name().id == fuse.id)
            {
                burning.IgniteAt(inflictor, sub_obj, fuse_t);
                return true;
            }
        }

        ClientFuse? proto = FindFuse(fuse);
        if (proto == null)
        {
            GameLog.Warning($"Lancer/space/EquippedObj.cpp(507) : *** WARNING: Fuse({fuse.get_string()}) not found in FuseDB. Aborting.");
            return false;
        }

        ClientFuse lit = proto.Clone();
        fuses.Add(lit);
        lit.SetOwner(this);
        lit.RandomizeActions();
        if (lifetime != -1.0f)
        {
            lit.OverrideLifetime(lifetime);
        }
        lit.IgniteAt(inflictor, sub_obj, fuse_t);
        return true;
    }

    public virtual void unlight_fuse(in ID_String fuse, ushort sub_obj, float fuse_t)
    {
        foreach (ClientFuse burning in fuses)
        {
            if (burning.Name().id == fuse.id)
            {
                burning.UnBurn(sub_obj, fuse_t);
                return;
            }
        }
    }

    public virtual bool is_fuse_burning()
    {
        foreach (ClientFuse fuse in fuses)
        {
            if (fuse.IsDeathFuse() && !fuse.IsSpent())
            {
                return true;
            }
        }
        return false;
    }

    public virtual bool key_command(ShipKeyCommand command)
    {
        bool fired = false;
        switch (command.@event)
        {
            case USER_USE_ITEM:
            {
                Vector target = new Vector(command.position.X, command.position.Y, command.position.Z);
                if (command.target == 0)
                {
                    fire_weapons(default, 0, target, (int)clientID);
                }
                else
                {
                    ushort gun = (ushort)command.target;
                    fire_weapons(new global::System.ReadOnlySpan<ushort>(in gun), 1, target, (int)clientID);
                }
                fired = true;
                break;
            }

            case USER_ACTIVATE_ITEM:
            {
                CEquipManager manager = GetCEqObj(this)!.equipManager;
                CEquip? equip = manager.FindByID((ushort)command.target);
                if (equip == null || equip.IsDestroyed())
                {
                    break;
                }

                switch (command.subTarget)
                {
                    case ACTIVATE_OFF:
                        toggle_item(equip.GetID(), false, (int)clientID);
                        break;

                    case ACTIVATE_ON:
                        toggle_item(equip.GetID(), true, (int)clientID);
                        break;

                    case ACTIVATE_TOGGLE:
                        toggle_item(equip.GetID(), !equip.IsActive(), (int)clientID);
                        break;

                    case ACTIVATE_ALONE:
                    {
                        CEquipTraverser traverser = new(equip.GetType());
                        while (manager.Traverse(traverser) is CEquip other)
                        {
                            if (other != equip)
                            {
                                if (other.IsActive())
                                {
                                    toggle_item(other.GetID(), false, (int)clientID);
                                }
                            }
                            else if (!other.IsActive())
                            {
                                toggle_item(other.GetID(), true, (int)clientID);
                            }
                        }
                        break;
                    }

                    case ACTIVATE_ALL_ALIKE:
                    {
                        bool active = equip.IsActive();
                        CEquipTraverser traverser = new(equip.GetType());
                        while (manager.Traverse(traverser) is CEquip other)
                        {
                            if (other.IsActive() != active)
                            {
                                toggle_item(other.GetID(), active, (int)clientID);
                            }
                        }
                        break;
                    }

                    default:
                        break;
                }
                break;
            }

            default:
                break;
        }
        return fired;
    }

    public virtual void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DEBRIS:
            {
                CAttachedEquip equip = (CAttachedEquip)data!;
                CObject? part = equip.RetrieveDebrisObject();
                Archetype.AttachedEquipment? arch = equip.AttachedEquipArch();
                make_debris(part, arch!.debrisType, is_fused() ? null : arch.separationExplosion);
                break;
            }

            case INotify.Event.EQUIP_DETACHED:
                effects.transfer(((CAttachedEquip)data!).GetRootIndex(), null);
                break;

            case INotify.Event.ARCH_GROUP_DETACHED:
            {
                CArchGroup group = (CArchGroup)data!;
                CObject? part = group.RetreiveDestroyedObj();
                make_debris(part, group.DebrisTypeName(), is_fused() ? null : group.ExplosionTypeName());
                break;
            }

            case INotify.Event.ARCH_GROUP_VANISHED:
                effects.transfer(((CArchGroup)data!).GetRootIndex(), null);
                break;

            default:
                break;
        }
    }

    public override bool is_dying()
    {
        return is_fuse_burning();
    }

    public override void fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, int client)
    {
        CliLauncher?[] fired = new CliLauncher?[MAX_VOLLEY];
        uint firedCount = 0;

        if (IsLocal(client))
        {
            XFireWeaponInfo info = new();
            info.@object = get_id();
            if (target is Vector aim)
            {
                info.target = aim;
            }

            global::System.Action<CliLauncher?, CELauncher?, ushort> fire = (CliLauncher? launcher, CELauncher? cel, ushort id) =>
            {
                bool ok;
                if (target is Vector at && !cel!.ProjectileArch()!.forceGunOri)
                {
                    ok = launcher!.fire(at);
                    if (ok)
                    {
                        info.hpIds.Add(id);
                    }
                }
                else
                {
                    ok = launcher!.fire_ahead();
                }

                if (ok && firedCount < MAX_VOLLEY)
                {
                    fired[firedCount++] = launcher;
                }
            };

            if (count > 0)
            {
                for (uint i = 0; i < count; i++)
                {
                    CliLauncher? launcher = (CliLauncher?)get_client_equip(guns[(int)i]);
                    if (launcher != null && launcher.equip != null)
                    {
                        fire(launcher, CELauncher.cast(launcher.equip), guns[(int)i]);
                    }
                }
            }
            else
            {
                foreach (ClientEquip? equip in equipment)
                {
                    CELauncher? cel = CELauncher.cast(equip!.equip);
                    if (cel != null && cel.IsActive())
                    {
                        fire((CliLauncher)equip, cel, cel.GetID());
                    }
                }
            }

            if (info.hpIds.Count != 0)
            {
                Globals.g_pServer!.FireWeapon(clientID, info);
            }
        }
        else
        {
            bool transformed = false;
            Vector point = target.Value;
            Vector position = point;
            for (uint i = 0; i < count; i++)
            {
                CliLauncher? launcher = (CliLauncher?)get_client_equip(guns[(int)i]);
                if (launcher == null || launcher.equip == null)
                {
                    continue;
                }
                CEquip gunEquip = launcher.equip;

                if (!global::Liberty.Game.Common.Globals.SinglePlayer())
                {
                    ((EquippedObj)launcher.owner!).apply_remote_gun_target(gunEquip.GetID());
                    if (!transformed)
                    {
                        CEGun? gun = CEGun.cast(gunEquip);
                        if (gun != null && gun.MunitionArch()!.seeker == Archetype.Munition.SeekerType.None)
                        {
                            CSimple? gunTarget = null;
                            ushort gunSubTarget = 0;
                            gun.GetTarget(ref gunTarget, ref gunSubTarget);
                            if (gunTarget != null)
                            {
                                Transform transform = gunTarget.get_transform();
                                position = transform.RotateTranslate(point);
                            }
                            transformed = true;
                        }
                    }
                }
                launcher.fired(transformed ? position : point);

                if (firedCount < MAX_VOLLEY)
                {
                    fired[firedCount++] = launcher;
                }
            }
        }

        for (uint i = 0; i < firedCount; i++)
        {
            CliLauncher? launcher = fired[i];
            if (launcher == null)
            {
                continue;
            }

            CELauncher? cel = launcher.launcher();
            int projectiles = (int)cel!.GetProjectilesPerFire();
            int launchers = 1;
            Vector position = cel.GetBarrelPosWS(0);
            ID_String sound = launcher.one_shot_sound();
            for (uint j = i + 1; j < firedCount; j++)
            {
                CliLauncher? other = fired[j];
                if (other != null && sound.id == other.one_shot_sound().id)
                {
                    CELauncher? otherLauncher = other.launcher();
                    projectiles += (int)otherLauncher!.GetProjectilesPerFire();
                    position += otherLauncher.GetBarrelPosWS(0);
                    launchers++;
                    fired[j] = null;
                }
            }
            position *= 1.0f / (float)launchers;
            launcher.play_one_shot(position, projectiles);
        }
    }

    public override int tractor_single(ushort tractor, IObjRW? @object, int client)
    {
        bool local = IsLocal(client);
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return -5;
        }
        if (@object == null)
        {
            return -4;
        }

        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(tractor);
        if (equip == null)
        {
            return -2;
        }

        int result = -5;
        TractorFailureCode failure =
            ((CETractor)equip).AddTarget(CLoot.cast(@object.cobject()));
        if (failure == TractorFailureCode.TRACTOR_OK)
        {
            result = 0;
            if (local)
            {
                XTractorObjects info = new();
                info.ship = get_id();
                info.tractor = tractor;
                info.objects.Add(@object.get_id());
                Globals.g_pServer!.TractorObjects(clientID, info);
            }
        }
        return result;
    }

    public override void tractor_objects(ushort tractor, List<IObjRW> objects, int client)
    {
        bool local = IsLocal(client);
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return;
        }

        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(tractor);
        if (equip == null)
        {
            return;
        }

        int count = 0;
        foreach (IObjRW @object in objects)
        {
            TractorFailureCode failure =
                ((CETractor)equip).AddTarget(CLoot.cast(@object.cobject()));
            if (failure == TractorFailureCode.TRACTOR_OK)
            {
                count++;
            }
        }
        if (count == 0)
        {
            return;
        }

        if (local)
        {
            XTractorObjects info = new();
            info.ship = get_id();
            info.tractor = tractor;
            foreach (IObjRW? @object in objects)
            {
                info.objects.Add(@object!.get_id());
            }
            Globals.g_pServer!.TractorObjects(clientID, info);
        }
    }

    public override void set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client)
    {
        bool local = IsLocal(client);
        bool set = false;
        if (!global::Liberty.Game.Common.Globals.SinglePlayer() || local)
        {
            CEquip? equip = CEqObj.cast(CBase_state.cobj)!.equipManager.FindByID(gun);
            if (equip != null && !equip.IsDestroyed())
            {
                CEGun? cegun = CEGun.cast(equip);
                if (cegun != null)
                {
                    set = cegun.SetTarget(target != null ? CSimple.cast(target.cobject()) : null,
                        sub_obj);
                }
            }
        }

        if (set && local)
        {
            XSetTarget info = new();
            info.ship = get_id();
            info.slot = gun;
            info.target = target != null ? target.get_id() : 0;
            info.subObjID = sub_obj;
            Globals.g_pServer!.SetTarget(clientID, info);
        }
    }

    public override void toggle_item(ushort id, bool on, int client)
    {
        bool local = IsLocal(client);
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return;
        }

        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(id);
        if (equip == null || equip.IsDestroyed())
        {
            return;
        }
        if (!on && equip.GetType() == EquipType.ENGINE)
        {
            CShip? ship = CShip.cast(CBase_state.cobj);
            if (ship!.get_strafe_dir() != 0 || ship.any_thrusters_on())
            {
                return;
            }
        }
        if (equip.IsActive() == on)
        {
            return;
        }

        equip.Activate(on);
        if (local)
        {
            XActivateEquip info = new();
            info.ship = get_id();
            info.id = id;
            info.activate = on;
            Globals.g_pServer!.ActivateEquip(clientID, info);
        }
    }

    public override int use_item(ushort id, uint count, int client)
    {
        if (!IsLocal(client))
        {
            return -5;
        }

        CEqObj? eqobj = GetCEqObj(this);
        CECargo? cargo = CECargo.cast(eqobj!.equipManager.FindByID(id));
        if (cargo == null)
        {
            GameLog.Warning("Lancer/space/EquippedObj.cpp(1007) : *** WARNING: EqObj::use_item() couldn't find target item on Client request.");
            return -2;
        }

        uint used = cargo.GetCount() < count ? cargo.GetCount() : count;

        bool use = false;
        switch (cargo.EquipArch()!.get_class_type())
        {
            case Archetype.AClassType.REPAIR_KIT:
                use = eqobj.get_relative_health() < 1.0f;
                break;

            case Archetype.AClassType.SHIELD_BATTERY:
            {
                CEquipTraverser traverser = new(EquipType.SHIELD);
                while (eqobj.equipManager.Traverse(traverser) is CEquip shield)
                {
                    if (shield.GetRelativeHealth() < 1.0f && shield.GetMaxHitPoints() > 0.0f)
                    {
                        use = true;
                        break;
                    }
                }
                break;
            }

            default:
                break;
        }

        if (use)
        {
            SSPUseItem info = default;
            info.ship = get_id();
            info.id = id;
            info.count = (ushort)used;
            Globals.g_pServer!.SPRequestUseItem(info, clientID);
        }
        return 0;
    }

    public override int scan_cargo(IObjRW? scanner, EquipDescVector cargo)
    {
        int result = base.scan_cargo(scanner, cargo);
        if (Space_IsPlayerShip(get_id()))
        {
            Globals.g_pServer!.SPScanCargo(get_id(), scanner!.get_id());
        }
        return result;
    }

    public override void set_remote_gun_target(ushort gun, uint target, ushort sub_target)
    {
        targets[gun] = new EquippedObj.GunTarget { target = target, subObj = sub_target };
    }

    public void apply_remote_gun_target(ushort gun)
    {
        if (!targets.TryGetValue(gun, out EquippedObj.GunTarget entry) || entry.target == 0)
        {
            return;
        }
        GameObject? @object = ObjDB_FindByID(entry.target, (int)OBJDB_ANY);
        if (@object == null)
        {
            return;
        }

        if (gun == SUBOBJ_ID_NONE)
        {
            IObjRW? current = null;
            ushort subObj = SUBOBJ_ID_NONE;
            get_target(ref current);
            get_subtarget(ref subObj);
            if (current != null && current.get_id() == @object.get_id() && subObj == entry.subObj)
            {
                return;
            }
        }
        else
        {
            CEquip? equip = CEqObj.cast(CBase_state.cobj)!.equipManager.FindByID(gun);
            if (equip == null)
            {
                return;
            }
            CEGun? cegun = CEGun.cast(equip);
            if (cegun == null)
            {
                return;
            }
            CSimple? current = null;
            ushort subObj = SUBOBJ_ID_NONE;
            cegun.GetTarget(ref current, ref subObj);
            if (current != null && current.get_id() == @object.get_id() && subObj == entry.subObj)
            {
                return;
            }
        }
        set_gun_target(gun, @object, entry.subObj, 0);
    }
}

public static partial class Globals
{
    public static void Appearance_SetValue(int instance, global::Liberty.Rendering.Materials.Appearance.AppearanceValue value)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            appearance.SetValue(instance, value);
        }
    }

    public static bool Appearance_GetMaterial(int type, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            return (material = appearance.GetMaterial((global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial)type)) != null;
        }
        return false;
    }
}

internal static partial class EquippedObj_cpp
{
    internal const uint MAX_VOLLEY = 10;

    internal static CEqObj? GetCEqObj(EquippedObj? @object)
    {
        return CEqObj.cast(@object);
    }

    internal static ClientFuse? FindFuse(in ID_String name)
    {
        return ClientFuseDB.GetFuses().GetValueOrDefault(name.id);
    }

    internal static void LoadFuses(Archetype.FuseIgnitionList ignitions, bool load)
    {
        foreach (Archetype.FuseIgnition ignition in ignitions)
        {
            ClientFuse? fuse = FindFuse(ignition.fuse);
            if (fuse != null)
            {
                if (load)
                {
                    fuse.Load();
                }
                else
                {
                    fuse.UnLoad();
                }
            }
        }
    }

    internal static bool IsLocal(int client)
    {
        return client == -1 || client == (int)Space_GetClientID();
    }
}
