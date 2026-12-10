
namespace Liberty.Client;
using static Liberty.Client.EquippedObj_cpp;

public partial class EquippedObj
{
    public EquippedObj(uint kind) : base(kind)
    {
        unknownB0 = false;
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
        for (StdList<ClientEquip?>.Iterator it = equipment.begin(); it != equipment.end(); ++it)
        {
            it.Value?.Delete();
            it.Value = null;
        }
        equipment.clear();
    }

    public ClientEquip? get_client_equip(ushort sub_obj)
    {
        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(sub_obj);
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
            case CEquip.ENGINE_TYPE:
                client = new CliEngine(equip, this);
                break;
            case CEquip.LIGHT_TYPE:
                client = new CliRunningLight(equip, this);
                break;
            case CEquip.GUN_TYPE:
                client = new CliGun(equip, this);
                break;
            case CEquip.MINE_DROPPER_TYPE:
                client = new CliMineDropper(equip, this);
                break;
            case CEquip.COUNTERMEASURE_DROPPER_TYPE:
                client = new CliCounterMeasureDropper(equip, this);
                break;
            case CEquip.TRACTOR_TYPE:
                client = new CliTractor(equip, this);
                break;
            case CEquip.THRUSTER_TYPE:
                client = new CliThruster(equip, this);
                break;
            case CEquip.SHIELD_TYPE:
                client = new CliShield(equip, this);
                break;
            case CEquip.SHIELD_GENERATOR_TYPE:
                client = new CliShieldGenerator(equip, this);
                break;
            case CEquip.ATTACHED_FX_TYPE:
                client = new CliAttachedFX(equip, this);
                break;
            case CEquip.INTERNAL_FX_TYPE:
                client = new CliInternalFX(equip, this);
                break;
            case CEquip.TRADE_LANE_EQUIP_TYPE:
                client = new CliTradeLaneEquip(equip, this);
                break;
            case CEquip.CLOAKING_DEVICE_TYPE:
                client = new CliCloakingDevice(equip, this);
                break;
            case CEquip.REPAIR_DROID_TYPE:
                client = new CliRepairDroid(equip, this);
                break;
            default:
                return;
        }
        equipment.push_back(client);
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

    public override ObjectLod draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, in Transform modifier, global::Liberty.Rendering.Materials.IMaterial? appearance)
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
        return base.draw(camera, lod, in modifier, appearance);
    }

    public override void apply_damage(DamageList? damage)
    {
        CEqObj? eqobj = GetCEqObj(this);
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            foreach (ref DamageEntry entry in damage!.damageEntries)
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
                        else if (equip.GetType() == CEquip.CARGO_TYPE && ((CECargo)equip).GetCount() > 1 &&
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

    public override void explode(in Vector position)
    {
        CEqObj? eqobj = GetCEqObj(this);

        CEquipTraverser traverser = new();
        while (eqobj!.equipManager.Traverse(traverser) is CEquip equip)
        {
            if (CAttachedEquip.cast(equip) != null && equip.GetType() != CEquip.SHIELD_TYPE)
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

        base.explode(in position);
    }

    public void make_debris(CObject? part, in ID_String debris_type, in ID_String explosion)
    {
        DebrisArch? arch = Debris_FindArch(debris_type.id);
        if (arch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                "%s(%d) : *** WARNING: ID(0x%X) Exploding: Couldn't find debris_type[%s] with archetype[%s], using default.",
                "Lancer/space/EquippedObj.cpp", 360, get_id(), debris_type.get_string(), part!.get_archetype()!.archID.get_string());
            arch = Debris_DefaultArch();
        }

        GameObject? debris = Debris_Create(part, arch);
        effects.transfer(part!.index, debris);

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in explosion) && !explosion.IsEmpty())
        {
            Archetype.Explosion? explosionArch = Archetype.GetExplosion(explosion);
            if (explosionArch != null)
            {
                debris!.actions.add(Explosion_CreateAction(explosionArch, debris, get_position()));
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                    "%s(%d) : *** WARNING: Couldn't find separation_explosion[%s], skipping.", "Lancer/space/EquippedObj.cpp", 377,
                    explosion.get_string());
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

        for (StdList<ClientEquip?>.Iterator it = equipment.begin(); it != equipment.end();)
        {
            if (it.Value!.update(dt))
            {
                ++it;
            }
            else
            {
                it.Value!.Delete();
                it = equipment.erase(it);
            }
        }

        foreach (ClientFuse fuse in fuses)
        {
            fuse.Burn(dt);
        }
    }

    public override void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        if (SubObjectID.IsShieldEquipID(sub_obj))
        {
            ClientEquip? shield = get_client_equip(sub_obj);
            if (shield != null && shield.equip!.GetType() == CEquip.SHIELD_TYPE)
            {
                ((CliShield)shield).hit(info, other, other_sub_obj);
                return;
            }
        }
        base.hit_by_object(info, sub_obj, other, other_sub_obj);
    }

    public override void hit_by_munition(CollisionInfo info, ushort sub_obj, GameObject? munition)
    {
        if (SubObjectID.IsShieldEquipID(sub_obj))
        {
            ClientEquip? shield = get_client_equip(sub_obj);
            if (shield != null && shield.equip!.GetType() == CEquip.SHIELD_TYPE)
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Fuse(%s) not found in FuseDB. Aborting.",
                "Lancer/space/EquippedObj.cpp", 507, fuse.get_string());
            return false;
        }

        fuses.push_back(proto.Clone());
        ClientFuse lit = fuses.back();
        lit.SetOwner(this);
        lit.RandomizeActions();
        if (lifetime != -1.0f)
        {
            lit.OverrideLifetime(lifetime);
        }
        lit.IgniteAt(inflictor, sub_obj, fuse_t);
        return true;
    }

    public virtual bool unlight_fuse(in ID_String fuse, ushort sub_obj, float fuse_t)
    {
        foreach (ClientFuse burning in fuses)
        {
            if (burning.Name().id == fuse.id)
            {
                burning.UnBurn(sub_obj, fuse_t);
                return true;
            }
        }
        return false;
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
                        CEquipTraverser traverser = new((int)equip.GetType());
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
                        CEquipTraverser traverser = new((int)equip.GetType());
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
                ref readonly ID_String explosion = ref global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>();
                if (!is_fused())
                {
                    explosion = ref arch!.separationExplosion;
                }
                make_debris(part, arch!.debrisType, in explosion);
                break;
            }

            case INotify.Event.EQUIP_DETACHED:
                effects.transfer(((CAttachedEquip)data!).GetRootIndex(), null);
                break;

            case INotify.Event.ARCH_GROUP_DETACHED:
            {
                CArchGroup group = (CArchGroup)data!;
                CObject? part = group.RetreiveDestroyedObj();
                ref readonly ID_String explosion = ref global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>();
                if (!is_fused())
                {
                    explosion = ref group.ExplosionTypeName();
                }
                make_debris(part, group.DebrisTypeName(), in explosion);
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

    public override int fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, in Vector target, int client)
    {
        CliLauncher?[] fired = new CliLauncher?[MAX_VOLLEY];
        uint firedCount = 0;

        if (IsLocal(client))
        {
            XFireWeaponInfo info = new();
            info.@object = get_id();
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in target))
            {
                info.target = target;
            }

            bool hasTarget = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in target);
            Vector targetValue = hasTarget ? target : default;

            global::System.Action<CliLauncher?, CELauncher?, ushort> fire = (CliLauncher? launcher, CELauncher? cel, ushort id) =>
            {
                bool ok;
                if (hasTarget && !cel!.ProjectileArch()!.forceGunOri)
                {
                    ok = launcher!.fire(targetValue);
                    if (ok)
                    {
                        info.hpIds.push_back(id);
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

            if (!info.hpIds.empty())
            {
                Globals.g_pServer!.FireWeapon(clientID, info);
            }
        }
        else
        {
            bool transformed = false;
            Vector position = target;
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
                                position = transform.RotateTranslate(target);
                            }
                            transformed = true;
                        }
                    }
                }
                launcher.fired(transformed ? position : target);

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
        return 0;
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
                info.unknown04 = tractor;
                info.objects.push_back(@object.get_id());
                Globals.g_pServer!.TractorObjects(clientID, info);
            }
        }
        return result;
    }

    public override int tractor_objects(ushort tractor, StdVector<IObjRW?> objects, int client)
    {
        bool local = IsLocal(client);
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return -5;
        }

        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(tractor);
        if (equip == null)
        {
            return -2;
        }

        int count = 0;
        foreach (IObjRW? @object in objects)
        {
            TractorFailureCode failure =
                ((CETractor)equip).AddTarget(CLoot.cast(@object!.cobject()));
            if (failure == TractorFailureCode.TRACTOR_OK)
            {
                count++;
            }
        }
        if (count == 0)
        {
            return -4;
        }

        if (local)
        {
            XTractorObjects info = new();
            info.ship = get_id();
            info.unknown04 = tractor;
            foreach (IObjRW? @object in objects)
            {
                info.objects.push_back(@object!.get_id());
            }
            Globals.g_pServer!.TractorObjects(clientID, info);
        }
        return 0;
    }

    public override int set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client)
    {
        int result = 0;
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
                else
                {
                    result = -3;
                }
            }
            else
            {
                result = -2;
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
        return result;
    }

    public override int toggle_item(ushort id, bool on, int client)
    {
        bool local = IsLocal(client);
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return 0;
        }

        CEquip? equip = GetCEqObj(this)!.equipManager.FindByID(id);
        if (equip == null || equip.IsDestroyed())
        {
            return 0;
        }
        if (!on && equip.GetType() == CEquip.ENGINE_TYPE)
        {
            CShip? ship = CShip.cast(CBase_state.cobj);
            if (ship!.get_strafe_dir() != 0 || ship.any_thrusters_on())
            {
                return 0;
            }
        }
        if (equip.IsActive() == on)
        {
            return 0;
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
        return 0;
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/EquippedObj.cpp", 1007,
                "EqObj::use_item() couldn't find target item on Client request.");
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
                CEquipTraverser traverser = new((int)CEquip.SHIELD_TYPE);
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
            info.unknown00 = get_id();
            info.unknown04 = id;
            info.unknown06 = (ushort)used;
            Globals.g_pServer!.SPRequestUseItem(info, clientID);
        }
        return 0;
    }

    public override int scan_cargo(IObjRW? scanner, EquipDescVector cargo)
    {
        int result = base.scan_cargo(scanner, cargo);
        if (Space_IsPlayerShip(get_id()))
        {
            Globals.g_pServer!.SPScanCargo(get_id(), scanner!.get_id(), clientID);
        }
        return result;
    }

    public override void set_remote_gun_target(ushort gun, uint target, ushort sub_target)
    {
        ref EquippedObj.GunTarget entry = ref targets[gun];
        entry.target = target;
        entry.subObj = sub_target;
    }

    public void apply_remote_gun_target(ushort gun)
    {
        ref readonly EquippedObj.GunTarget entry = ref targets[gun];
        if (entry.target == 0)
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
    public static bool Appearance_SetValue(int instance, global::Liberty.Rendering.Materials.Appearance.AppearanceValue value)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
        if (appearance != null)
        {
            return appearance.SetValue(instance, value);
        }
        return false;
    }

    public static bool Appearance_GetMaterial(int type, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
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
        StdMap<uint, ClientFuse?> fuses = ClientFuseDB.GetFuses();
        StdMap<uint, ClientFuse?>.Iterator found = fuses.find(name.id);
        return found != fuses.end() ? found.Value.second : null;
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
