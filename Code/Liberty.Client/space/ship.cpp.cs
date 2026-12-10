
namespace Liberty.Client;
using static Liberty.Client.ship_cpp;

public partial class Ship
{
    public CShip? get_cship()
    {
        return CShip.cast(this);
    }

    public Archetype.Ship? get_shiparch()
    {
        return CShip.cast(this)!.shiparch();
    }

    public Ship() : base((uint)OBJDB_SHIP)
    {
        jettisonTimer = 0.0f;
        openBays = 0;
        requestCallback = null;
        thrusterSound = null;
        pilotArch = null;
        fireFailedSound = null;
        fireFailedSource = null;
        fireFailedTimer = 0.0f;
        hullWarned = false;
        arrivalSet = false;
        jumpEffect = null;
        hullHit = false;
        shieldHit = false;
        tradeRequested = false;
        landing = false;

        jumpState = 0;
        zoneTimer = CRuntime.rand() * (1.0f / 32768);
    }

    protected override void Destruct()
    {
        pilot.release();
        if (pilotArch != null)
        {
            pilotArch.Release();
            pilotArch = null;
        }
        if (fireFailedSound != null)
        {
            fireFailedSound.Release();
        }
        if (fireFailedSource != null)
        {
            fireFailedSource.stop();
            fireFailedSource.Release();
            fireFailedSource = null;
        }
        if (thrusterSound != null)
        {
            thrusterSound.stop();
            thrusterSound.Release();
            thrusterSound = null;
        }
        jumpEffect?.Delete();
        jumpEffect = null;

        if (CBase_state.cobj != null)
        {
            if (!global::Liberty.Game.Common.Globals.SinglePlayer() || owner_player() == Space_GetClientID())
            {
                CEqObj.cast(CBase_state.cobj)!.disconnect(clientObjDB);
            }
            CEqObj.cast(CBase_state.cobj)!.disconnect((INotify)this);
        }

        laneState.Delete();
        pilot.Delete();
        burnEffect.Delete();
        base.Destruct();
    }

    public void jump_out(GameObject? gate)
    {
        jumpEffect?.Delete();
        jumpEffect = new JumpEffect(this, (Solar?)gate);

        uint type = 0;
        if (gate != null)
        {
            gate.get_type(ref type);
        }
        set_jump_state(1);
        actions.add(new JumpOut(this, jumpEffect.get_jump_out_time(), type));
    }

    public void arrive_through_gate(in Vector position, in Matrix3 orientation)
    {
        arrivalSet = true;
        if (this == Space_GetPlayer())
        {
            jumpEffect!.arrivalPosition = position;
            jumpEffect.arrivalOrientation = orientation;
            Space_SetCameraCut();
            return;
        }

        jumpEffect?.Delete();
        jumpEffect = new JumpEffect(this);
        jumpEffect.arrivalPosition = position;
        jumpEffect.arrivalOrientation = orientation;
        set_jump_state(4);
    }

    public void leave_through(GameObject? gate)
    {
        uint system = CSolar.cast(gate)!.get_dest_system();
        Space_SetPendingSystem(system, false);
    }

    public void arrive_from_airlock(in Vector position, in Matrix3 orientation)
    {
        CShip.cast(this)!.airlock_in(position, orientation);
    }

    public void set_jump_state(int state)
    {
        switch (state)
        {
            case 0:
                jumpEffect?.Delete();
                jumpEffect = null;
                if (jumpState == 5 && this == Space_GetPlayer())
                {
                    CShip.cast(this)!.set_control_exclusion(0);
                    neuroNetDialogOpen = false;
                }
                break;

            case 1:
                if (jumpEffect != null)
                {
                    jumpEffect.jump_out();
                }
                if (this == Space_GetPlayer())
                {
                    Space_SetCamera("player");
                    CShip? cship = CShip.cast(this);
                    if (cship!.is_control_excluded(CEqObj.EXCLUDE_ALL))
                    {
                        cship.set_control_exclusion(0);
                    }
                    cship.set_control_exclusion(CEqObj.EXCLUDE_ALL);
                    neuroNetDialogOpen = true;
                }
                CShip.cast(this)!.set_target(null);
                break;

            case 2:
            {
                if (jumpEffect != null)
                {
                    jumpEffect.tunnel_out();
                }
                IAction? action = actions.find("JumpOut");
                if (action != null)
                {
                    actions.remove(action);
                }
                if (this != Space_GetPlayer())
                {
                    set_vanished(true);
                    if (global::Liberty.Game.Common.Globals.SinglePlayer())
                    {
                        CShip? cship = CShip.cast(this);
                        cship!.launchClear = true;
                        cship.AddRef();
                        if (cship.Release() != 1)
                        {
                            cship.SetOwnerPlayer(0);
                            cship.set_control_exclusion(0);
                        }
                    }
                }
                break;
            }

            case 3:
                if (jumpEffect != null)
                {
                    jumpEffect.in_tunnel();
                    Space_SetPendingSystem(jumpEffect.destSystem, false);
                }
                break;

            case 4:
                if (jumpEffect != null)
                {
                    if (get_id() == playerShip)
                    {
                        CShip.cast(this)!.jump_in(this, jumpEffect.arrivalPosition, jumpEffect.arrivalOrientation,
                            jumpEffect.jumpInTime);
                        jumpEffect.tunnel_in();
                    }
                    else
                    {
                        CShip.cast(this)!.beam_object(jumpEffect.arrivalPosition, jumpEffect.arrivalOrientation, false);
                    }
                }
                CShip.cast(this)!.set_target(null);
                arrivalSet = false;
                break;

            case 5:
                jumpEffect!.jump_done();
                if (get_id() == playerShip)
                {
                    ArrivalText_ShowSystem();
                }
                break;

            default:
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/ship.cpp", 639,
                    "invalid jump state set in ship");
                break;
        }

        if (jumpEffect != null)
        {
            jumpEffect.time = 0.0f;
        }
        jumpState = state;
    }

    public void land(GameObject? target, uint @base)
    {
        landing = true;
        if (target != null)
        {
            actions.add(new Action_Land(this, CSolar.cast(target)));
            set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
            if (this == Space_GetPlayer())
            {
                if (!Space_IsDockingView())
                {
                    Transform camera = Transform.Identity;
                    if (FindDockCamera(target, "HPDockCam", 0, ref camera))
                    {
                        Space_ReleaseStatusKeys();
                        Space_SetDockingCamera(camera);
                    }
                }
                Space_FadeOutDockingCamera(LAND_TIME);
            }
        }
        else if (this == Space_GetPlayer())
        {
            if (@base == 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/ship.cpp", 681,
                    "Cannot land on BASE_ID_NONE");
            }
            Space_SetPendingBase(@base);
            FadeToBlack_SetAlpha(1.0f);
        }
        else
        {
            set_vanished(true);
        }
    }

    public void launch(GameObject? from, uint dock)
    {
        if (get_id() != playerShip)
        {
            return;
        }

        CShip.cast(this)!.launch(this, CEqObj.cast(from), (int)dock);
        StarSys_SetCollisionDelay(7.0);
        if (this == Space_GetPlayer())
        {
            Transform camera = Transform.Identity;
            bool found = FindDockCamera(from, "HPLaunchCam", dock, ref camera) || FindDockCamera(from, "HPDockCam", dock, ref camera);
            Space_ReleaseStatusKeys();
            if (found)
            {
                Space_SetDockingCamera(camera);
            }
            else
            {
                Space_SetCamera("player");
            }
        }
    }

    public void play_jettison_sound()
    {
        if (SND_CARGO_JETTISONED.IsEmpty())
        {
            return;
        }
        PlayAtBay(this, SoundArch_Find(SND_CARGO_JETTISONED));
    }

    public void load_pilot(in ID_String name)
    {
        if (name.IsEmpty())
        {
            return;
        }

        int part = 0;
        global::Liberty.Engine.Scene.HardpointInfo seat = default;
        if (!FindHardpoint_PS(get_index(), "HpPilot", ref part, ref seat))
        {
            return;
        }

        pilotArch = Archetype.GetSimple(name.id);
        if (pilotArch == null)
        {
            return;
        }
        pilotArch.load();
        ((Archetype_Client.CliRoot)pilotArch.cliObj!).load(false);

        int instance = pilotArch.create_instance(null);
        if (instance == -1)
        {
            return;
        }
        pilot.instance = instance;

        global::Liberty.Engine.Scene.HardpointInfo connect = default;
        FindHardpoint_PS(instance, "HpConnect", ref part, ref connect);
        pilotTransform = new Transform(seat.Orientation, seat.Point - connect.Point);
    }

    public override void on_created()
    {
        base.on_created();
        hullHit = false;
        shieldHit = false;
        set_jump_state(0);

        CShip? cship = CShip.cast(this);
        load_pilot(((Archetype_Client.CliShip)cship!.archetype!.cliObj!).pilotMesh);

        if (cship.ownerPlayer == clientID)
        {
            cship.create_behavior_interface(this, Pub.StateGraph.get_state_graph("Player", (Pub.StateGraph.Type)0));
        }
        if (!cship.is_launching() && !cship.is_jumping())
        {
            cship.enable_collisions_r(true);
        }
    }

    private static int update_noCollisions;
    private static bool update_noCollisions_guard;

    public override void update(float dt)
    {
        if (is_vanished())
        {
            return;
        }

        CShip? cship = CShip.cast(this);
        if (this == Space_GetPlayer())
        {
            if (!update_noCollisions_guard)
            {
                update_noCollisions = GetConfigOption((int)CONFIG_DISABLE_COLLIDE);
                update_noCollisions_guard = true;
            }
            if (update_noCollisions != GetConfigOption((int)CONFIG_DISABLE_COLLIDE))
            {
                update_noCollisions = GetConfigOption((int)CONFIG_DISABLE_COLLIDE);
                cship!.enable_collisions_r(update_noCollisions == 0);
            }
        }

        if (owner_player() == Space_GetClientID())
        {
            cship!.update(dt, CObject.UPDATE_DEFAULT);
        }
        else if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            cship!.update(dt, CObject.UPDATE_DUMB);
        }
        base.update(dt);

        if (jettisonTimer != 0.0f)
        {
            jettisonTimer -= dt;
            if (jettisonTimer <= 0.0f)
            {
                while (openBays > 0)
                {
                    CShip.cast(this)!.close_bay();
                    openBays--;
                }
                jettisonTimer = 0.0f;
            }
        }

        if (jumpState != 0 && jumpEffect != null)
        {
            float step = dt;
            if (dt > 0.1f)
            {
                step = 0.1f;
            }
            jumpEffect.time += step;
            if (jumpFadeOutReady && jumpState == 2 && jumpEffect.jumpOutTunnelTime - jumpEffect.time <= JUMP_FADE_OUT_TIME)
            {
                jumpFadeOutReady = false;
                FadeToBlack_FadeOutTo(new Vector(1.0f, 1.0f, 1.0f), JUMP_FADE_OUT_TIME);
            }

            switch (jumpState)
            {
                case 1:
                    if (jumpEffect.jumpOutTime < jumpEffect.time)
                    {
                        set_jump_state(2);
                    }
                    break;
                case 2:
                    if (jumpEffect.jumpOutTunnelTime < jumpEffect.time)
                    {
                        jumpFadeOutReady = true;
                        set_jump_state(3);
                        FadeToBlack_FadeInFrom(new Vector(1.0f, 1.0f, 1.0f), JUMP_FADE_IN_TIME, true);
                    }
                    break;
                case 3:
                    if (jumpEffect.jumpInTunnelTime < jumpEffect.time && arrivalSet)
                    {
                        set_jump_state(4);
                    }
                    break;
                case 4:
                    if (jumpEffect.jumpInTime < jumpEffect.time)
                    {
                        set_jump_state(5);
                    }
                    break;
                case 5:
                    if (jumpEffect.time > 1.0f)
                    {
                        set_jump_state(0);
                    }
                    break;
            }
            if (jumpEffect != null)
            {
                jumpEffect.update(step);
            }
        }

        bool colliding = PhySys.GetCollisionState(CBase_state.cobj);
        if (!burnEffect.alive())
        {
            if (colliding && cship!.atmosphereSolar != null && !landing)
            {
                basicEffectFactory.create(new ID_String("atmosphere_burn"), this, get_index(), Transform.Identity, burnEffect);
                if (this == Space_GetPlayer())
                {
                    if ((cship.atmosphereSolar.type & OBJ_SUN) != 0)
                    {
                        Say(DANGER);
                        Say(ENTERING_SUN_CORONA);
                    }
                    else if ((cship.atmosphereSolar.type & OBJ_PLANET) != 0)
                    {
                        Say(DANGER);
                        Say(ENTERING_ATMOSPHERE);
                    }
                }
            }
        }
        else if (!colliding || cship!.atmosphereSolar == null || landing)
        {
            effects.remove(burnEffect);
        }

        if (thrusterSound == null && cship!.equipManager.FindFirst(CEquip.THRUSTER_TYPE) != null)
        {
            thrusterSound = new CliThrusterSound(this);
        }
        if (thrusterSound != null)
        {
            thrusterSound.update(dt);
        }

        if (fireFailedTimer > 0.0f)
        {
            fireFailedTimer -= dt;
        }
    }

    public override void update_zone(float dt)
    {
        zoneTimer += dt;
        if (jumpState == 2 || jumpState == 3)
        {
            zone = null;
            zoneImmersion = 0.0f;
            return;
        }

        float interval = 1.0f;
        if (this == Space_GetPlayer())
        {
            if (zoneImmersion > 0.0f && zoneImmersion < 1.0f)
            {
                interval = 0.1f;
            }
            else
            {
                interval = 0.5f;
            }
        }
        if (zoneTimer > interval)
        {
            zone = StarSys_FindZone(get_position(), ref zoneImmersion, zone);
            while (zoneTimer > interval)
            {
                zoneTimer -= interval;
            }
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.BAY_DOORS:
            {
                Archetype_Client.CliShip? cli = (Archetype_Client.CliShip?)CShipOf(this)!.shiparch()!.cliObj;
                ID_String sound = (bool)data! ? cli!.bayDoorsOpenSnd : cli!.bayDoorsCloseSnd;
                PlayAtBay(this, SoundArch_Find(sound));
                break;
            }

            case INotify.Event.CARGO_DECAYED:
                if (this == Space_GetPlayer())
                {
                    Say(CARGO_EXPIRED);
                }
                break;

            case INotify.Event.EQUIP_DECAYED:
                if (this == Space_GetPlayer())
                {
                    Say(WEAPON_EXPIRED);
                }
                break;

            case INotify.Event.ARCH_GROUP_DAMAGED:
                if (this == Space_GetPlayer())
                {
                    CArchGroup? group = (CArchGroup?)data;
                    if (group != null && (group.GetCollisionGroupType() & ENGINE_GROUP_TYPES) != 0 && group.GetRelativeHealth() < 0.05)
                    {
                        Say(ENGINE_CRITICAL);
                    }
                }
                break;

            default:
                break;
        }
        base.notify(@event, data);
    }

    public override bool light_fuse(uint inflictor, in ID_String fuse, ushort sub_obj, float fuse_t, float lifetime)
    {
        bool lit = base.light_fuse(inflictor, fuse, sub_obj, fuse_t, lifetime);
        if (lit && fuse.id == DEATH_COMM_FUSE.id)
        {
            CShip? cship = CShip.cast(this);
            foreach (Watcher<IObjRW> follower in cship!.formationFollowers)
            {
                TellDying(follower, get_id());
            }
            foreach (Watcher<IObjRW> follower in cship.followers)
            {
                TellDying(follower, get_id());
            }

            GameObject? player = Space_GetPlayer();
            CShip? playerCShip = CShip.cast(player);
            if (playerCShip != null)
            {
                IObjRW? target = playerCShip.get_target();
                if (target != null && target.get_id() == get_id())
                {
                    player!.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
                }
            }
        }
        return lit;
    }

    public virtual void fire_failed()
    {
        if (fireFailedTimer > 0.0f)
        {
            return;
        }

        if (fireFailedSound == null)
        {
            fireFailedSound = SoundArch_Find(FIRE_FAILED_SOUND);
            if (fireFailedSound != null)
            {
                fireFailedSound.AddRef();
            }
        }
        if (fireFailedSound != null)
        {
            if (fireFailedSource == null)
            {
                Sound_Play(fireFailedSound, null, ref fireFailedSource, false);
            }
            else if (fireFailedSource.IsOn())
            {
                fireFailedSource.set_offset(0);
            }
            else
            {
                fireFailedSource.play(fireFailedSound, 0);
            }
        }
        fireFailedTimer = FIRE_FAILED_DELAY;
    }

    public override void explode(in Vector position)
    {
        burnEffect.stop();
        base.explode(position);
    }

    public override void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        base.hit_by_object(info, sub_obj, other, other_sub_obj);
        if (this == Space_GetPlayer() && damageIndicator != null)
        {
            damageIndicator.add_collision(info.position);
        }
    }

    public override void hit_by_munition(CollisionInfo info, ushort sub_obj, GameObject? munition)
    {
        base.hit_by_munition(info, sub_obj, munition);
        if (!SubObjectID.IsShieldEquipID(sub_obj))
        {
            hullHit = true;
        }
        else
        {
            shieldHit = true;
        }
        if (this == Space_GetPlayer() && damageIndicator != null)
        {
            damageIndicator.add_munition_hit(info.position, munition!.get_velocity());
        }
    }

    public override void apply_damage(DamageList? damage)
    {
        if (damage!.get_cause() == DC_CRUISE_DISRUPTOR && this == Space_GetPlayer())
        {
            toggle_cruise(false, true, (int)clientID);
            IBehaviorManager? behavior = CShipOf(this)!.get_behavior_interface();
            if (behavior != null)
            {
                behavior.update_current_behavior_cruise(false);
            }
        }

        base.apply_damage(damage);

        if (this == Space_GetPlayer())
        {
            if (CShipOf(this)!.get_relative_health() >= HULL_BREACH_HEALTH)
            {
                hullWarned = false;
            }
            else if (!hullWarned && !damage.destroyed)
            {
                hullWarned = true;
                Say(HULL_BREACH_IMMINENT);
            }
        }
        StarSys_OnShipDamaged(this, damage);
    }

    public override ObjectLod draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, in Transform modifier, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        if (Space_IsInside() && Space_GetPlayer() == this)
        {
            return new ObjectLod((ushort)global::Liberty.Engine.Cameras.Visibility.Unknown, -1);
        }

        if (GetConfigOption((int)CONFIG_SHIPS) > 0 && lod.visibility >= (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible &&
            lod.level < 1 && pilot.is_valid())
        {
            if (CEqObj.cast(this)!.cloakPercentage > 0.0f)
            {
                Appearance_GetMaterial((int)global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Cloak, ref appearance);
                global::Liberty.Rendering.Materials.Appearance.AppearanceValue value = default;
                Appearance_GetValue(get_index(), ref value);
                Appearance_SetValue(pilot.instance, value);
            }
            set_lights(camera);
            pilot.set_transform(get_transform() * pilotTransform);
            ClientDALib.Renderer!.RenderInstance(camera!, pilot.instance, 1.0f, 8, null, appearance);
        }
        Appearance_SetGlare(0);
        StdList<StarEffects.Star?>? stars = StarEffects_GetStars();
        if (stars != null && !stars.empty())
        {
            StarEffects.Star? star = stars.front();
            if (star != null)
            {
                Vector direction = get_position() - star.get_center();
                direction.Normalize();
                Appearance_SetGlareDirection(direction, new Vector(1.0f, 1.0f, 1.0f));
            }
        }
        return base.draw(camera, lod.Clone(), modifier, appearance);
    }

    public override void set_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!((jumpState == 2 || jumpState == 3) && this == Space_GetPlayer()))
        {
            base.set_lights(camera);
            return;
        }

        EngineLight.disable_all();
        if (jumpEffect == null)
        {
            return;
        }
        global::Liberty.Client.RGB? ambient = jumpEffect.get_ambient();
        if (ambient != null)
        {
            EngineLight.set_ambient(ambient.Value);
        }
        if (jumpEffect.tunnel != null)
        {
            Vector position = get_position();
            EngineLight? light = jumpEffect.tunnel.light;
            if (light != null)
            {
                light.set_position(position);
                EngineLight.update_all(new global::System.Span<EngineLight?>(ref light), 1, camera, position);
            }
        }
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CSHIP_OBJECT, arch);
        CShip.cast(this)!.open(arch);
        CShip.cast(this)!.connect(this);
    }

    public override bool find_cobject(uint id)
    {
        CBase_state.cobj = CObject.Find(id, CObject.Class.CSHIP_OBJECT);
        ((CBase)this).advise(true);
        CShip.cast(this)?.connect(this);
        return CBase_state.cobj != null;
    }

    public void fire_all_forward()
    {
        Vector direction = -get_orientation().GetK();
        direction.Normalize();
        Vector lead = default;
        if (CShip.cast(this)!.get_tgt_lead_fire_pos(ref lead))
        {
            direction *= (lead - get_position()).Magnitude();
        }
        else
        {
            direction *= 1.0e10f;
        }
        Vector target = get_position() + direction;
        fire_weapons(default, 0, target, (int)clientID);
    }

    public IObjRW? find_nearest_enemy(uint client)
    {
        IObjRW? nearest = null;
        float nearestDistance = 1.0e9f;
        IObjRW? best = null;
        float bestDistance = 1.0e9f;

        CShip? ship = CShip.cast(cobject());
        CEScanner? scanner = (CEScanner?)ship!.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        if (scanner == null)
        {
            return null;
        }

        ScanList list = scanner.scanList;
        for (int i = 0; i < list.count; i++)
        {
            IObjRW? @object = list.list[i].get();
            if (@object == null || !ship.is_enemy(@object) || @object.is_dying())
            {
                continue;
            }
            bool listed = false;
            CSimple? simple = CSimple.cast(@object.cobject());
            if (simple != null)
            {
                GameObject? client2 = ObjDB_FindByID(@object.get_id(), (int)OBJDB_ANY);
                if (client2 != null)
                {
                    listed = ((Simple)client2).listed;
                }
                if ((simple.type & OBJ_SHIPS) == 0 && !listed)
                {
                    continue;
                }
            }
            float distance = (@object.get_position() - get_position()).Magnitude();
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = @object;
            }
            if (listed && distance < bestDistance)
            {
                bestDistance = distance;
                best = @object;
            }
        }
        return best != null ? best : nearest;
    }

    public void target_object(IObjRW? target, ushort sub_target)
    {
        set_target(target, sub_target, (int)clientID);
        CEquipTraverser traverser = new((int)CEquip.GUN_TYPE);
        CEquip? gun;
        while ((gun = CShip.cast(this)!.equipManager.Traverse(traverser)) != null)
        {
            base.set_gun_target(gun.GetID(), target, sub_target, (int)clientID);
        }
    }

    public bool tractor_object(IObjRW? @object)
    {
        CEquip? tractor = CShip.cast(this)!.equipManager.FindFirst(CEquip.TRACTOR_TYPE);
        if (tractor == null)
        {
            return false;
        }
        if (@object != null && !tractor.IsActive())
        {
            if (CLoot.cast(@object.cobject()) != null)
            {
                tractor_single(tractor.GetID(), @object, (int)clientID);
            }
        }
        else
        {
            toggle_item(tractor.GetID(), false, (int)clientID);
        }
        return true;
    }

    public bool tractor_all(StdVector<IObjRW?> objects)
    {
        CEquip? tractor = CShip.cast(this)!.equipManager.FindFirst(CEquip.TRACTOR_TYPE);
        if (tractor == null)
        {
            return false;
        }
        tractor_objects(tractor.GetID(), objects, (int)clientID);
        return true;
    }

    public override bool key_command(ShipKeyCommand command)
    {
        if (Timing_IsGameSuspended())
        {
            return true;
        }

        ShipKeyCommand copy = command.Clone();
        prepare_key_command(copy);
        if (base.key_command(copy))
        {
            return true;
        }

        switch (copy.@event)
        {
            case USER_FIRE_FORWARD:
                fire_all_forward();
                break;

            case USER_SET_TARGET:
            {
                GameObject? target = ObjDB_FindByID(copy.target, (int)OBJDB_ANY);
                if (target != null)
                {
                    target_object(target, (ushort)copy.subTarget);
                }
                break;
            }
        }
        return true;
    }

    public void prepare_key_command(ShipKeyCommand? command)
    {
        CShip? cship = CShip.cast(this);
        if (cship == null)
        {
            return;
        }

        CEquipTraverser traverser = new((int)CEquip.ATTACHED_TYPES);
        switch (command!.@event)
        {
            case USER_PREV_ITEM:
                command.@event = USER_ACTIVATE_ITEM;
                command.target = NextLauncher(() => cship.equipManager.ReverseTraverse(traverser));
                command.subTarget = ACTIVATE_ALONE;
                break;

            case USER_NEXT_ITEM:
                command.@event = USER_ACTIVATE_ITEM;
                command.target = NextLauncher(() => cship.equipManager.Traverse(traverser));
                command.subTarget = ACTIVATE_ALONE;
                break;
        }
    }

    public override int set_throttle(float throttle)
    {
        CShipOf(this)!.set_throttle(throttle);
        return 0;
    }

    public override int set_axis_throttle(in Vector throttle)
    {
        CShipOf(this)!.steering.SetAxisThrottle(throttle);
        return 0;
    }

    public override int set_nudge_vec(in Vector nudge)
    {
        CShipOf(this)!.set_nudge_vec(nudge);
        return 0;
    }

    public override int set_strafe_dir(StrafeDir direction)
    {
        if (CShipOf(this)!.get_strafe_dir() != direction)
        {
            CEquipTraverser traverser = new((int)CEquip.ENGINE_TYPE);
            while (CShipOf(this)!.equipManager.Traverse(traverser) is CEquip engine)
            {
                if (!engine.IsActive())
                {
                    toggle_item(engine.GetID(), true, (int)Space_GetClientID());
                }
            }
            CShipOf(this)!.set_strafe_dir(direction);
        }
        return 0;
    }

    public override int jettison_cargo(ushort id, uint count, uint client)
    {
        if (client == unchecked((uint)-1) || client == Space_GetClientID())
        {
            XJettisonCargo info = new();
            info.ship = get_id();
            info.slot = id;
            info.count = count;
            Globals.g_pServer!.JettisonCargo(clientID, info);
            return 0;
        }

        CECargo? cargo = CECargo.cast(CShipOf(this)!.equipManager.FindByID(id));
        if (cargo != null)
        {
            cargo.RemoveFromStack(count);
            float open = CShipOf(this)!.open_bay();
            openBays++;
            jettisonTimer += open + CShip.JETTISON_CLEARANCE_TIME;
        }
        return 0;
    }

    public override int set_target(IObjRW? target, ushort sub_obj, int client)
    {
        bool local = client == -1 || client == (int)Space_GetClientID();
        CShip? ship = CShipOf(this);
        if (local)
        {
            if (target != null)
            {
                KeyMap_SendEvent(USER_TARGET_CHANGED, false);
            }
            if (ship!.get_target() != target)
            {
                sub_obj = SUBOBJ_ID_NONE;
            }
        }

        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return 0;
        }

        if (ship!.get_target() != target || ship.get_sub_target() != sub_obj)
        {
            ship.set_target(target);
            ship.set_sub_target(sub_obj);
            if (local)
            {
                XSetTarget info = new();
                info.ship = get_id();
                info.slot = SUBOBJ_ID_NONE;
                info.target = target != null ? target.get_id() : 0;
                info.subObjID = sub_obj;
                Globals.g_pServer!.SetTarget(clientID, info);
            }
        }
        return 0;
    }

    public override int toggle_cruise(bool on, bool disrupted, int client)
    {
        bool local = client == -1 || client == (int)Space_GetClientID();
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return -5;
        }

        bool found = false;
        bool changed = false;
        CEquipTraverser traverser = new((int)CEquip.ENGINE_TYPE);
        while (CEEngine.cast(CShipOf(this)!.equipManager.Traverse(traverser)) is CEEngine engine)
        {
            found = true;

            if (engine.cruiseEngaged != on)
            {
                changed = true;
                if (on && local)
                {
                    toggle_thrusters(false, (int)Space_GetClientID());
                }

                engine.EngageCruise(on, disrupted);
            }
        }

        if (!found)
        {
            return -2;
        }

        if (changed && local)
        {
            XActivateCruise info = new();
            info.ship = get_id();
            info.activate = on;
            info.unknown05 = disrupted;
            Globals.g_pServer!.ActivateCruise(clientID, info);
        }

        return 0;
    }

    public override int toggle_thrusters(bool on, int client)
    {
        bool local = client == -1 || client == (int)Space_GetClientID();
        if (global::Liberty.Game.Common.Globals.SinglePlayer() && !local)
        {
            return -5;
        }

        bool found = false;
        CEquipTraverser traverser = new((int)CEquip.ENGINE_TYPE);
        while (CEEngine.cast(CShipOf(this)!.equipManager.Traverse(traverser)) is CEEngine engine)
        {
            found = true;
            if (local && on && engine.cruiseEngaged)
            {
                return -5;
            }
        }
        if (!found)
        {
            return -5;
        }
        if (local && on)
        {
            traverser = new CEquipTraverser((int)CEquip.ENGINE_TYPE);
            while (CShipOf(this)!.equipManager.Traverse(traverser) is CEquip engine)
            {
                if (!engine.IsActive())
                {
                    toggle_item(engine.GetID(), true, client);
                }
            }
        }

        bool changed = false;
        traverser = new CEquipTraverser((int)CEquip.THRUSTER_TYPE);
        CEquip? thruster;
        while ((thruster = CShipOf(this)!.equipManager.Traverse(traverser)) != null)
        {
            if (thruster.IsActive() != on)
            {
                changed = true;
                thruster.Activate(on);
            }
        }

        if (changed && local)
        {
            XActivateThrusters info = new();
            info.ship = get_id();
            info.activate = on;
            Globals.g_pServer!.ActivateThrusters(clientID, info);
        }

        return 0;
    }

    public void request_returned(uint type, int response, int param)
    {
        if (requestCallback == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/ship.cpp", 1664,
                "stale request detected");
            return;
        }

        if (!requestCallback.response(type, (uint)response, (uint)param))
        {
            requestCallback = null;
        }

        if (this != Space_GetPlayer())
        {
            return;
        }

        uint line = 0;
        if (type == REQUEST_LANE)
        {
            switch (response)
            {
                case 4:
                    line = DOCK_GRANTED;
                    break;
                case 0:
                case 1:
                case 2:
                case 5:
                    line = CANNOT_DOCK;
                    break;
            }
        }
        else if (type == REQUEST_DOCK)
        {
            switch (response)
            {
                case 0:
                    line = DOCK_DENIED_HOSTILE;
                    break;
                case 1:
                    line = DOCK_DENIED_LOCKED;
                    break;
                case 2:
                case 5:
                    line = CANNOT_DOCK;
                    break;
                case 3:
                    line = WAITING_TO_DOCK;
                    break;
                case 4:
                    line = DOCK_GRANTED;
                    break;
            }
        }
        if (line != 0)
        {
            Say(line);
        }
    }

    public override int request_event(uint type, uint target, uint param, uint unknown, IObjAffect.RequestCB? callback)
    {
        requestCallback = callback;
        Globals.g_pServer!.RequestEvent((int)type, get_id(), target, param, unknown, clientID);
        return 0;
    }

    public override int request_cancel(uint type, uint target, uint unknown)
    {
        requestCallback = null;
        Globals.g_pServer!.RequestCancel((int)type, get_id(), target, unknown, clientID);
        return 0;
    }

    public override int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant, float position)
    {
        if (exit == null)
        {
            return -4;
        }
        if (CShipOf(this)!.go_tradelane(entrance, exit, this, instant, position) != 0)
        {
            return -5;
        }

        XGoTradelane info = new();
        info.ship = get_id();
        info.ring1 = entrance!.get_id();
        info.ring2 = exit.get_id();
        info.instant = instant;
        Globals.g_pServer!.GoTradelane(clientID, info);
        GameObject? ring1 = ObjDB_FindByID(entrance.get_id(), (int)OBJDB_SOLAR);
        GameObject? ring2 = ObjDB_FindByID(exit.get_id(), (int)OBJDB_SOLAR);
        Tradelane_StartTravel(ring1, ring2, this, false);
        return 0;
    }

    public override int stop_tradelane()
    {
        CShipOf(this)!.stop_tradelane();
        IBehaviorManager? behavior = CShipOf(this)!.get_behavior_interface();
        if (behavior != null)
        {
            TradelaneEvent data = new();
            data.ship = get_id();
            data.ring1 = CShipOf(this)!.get_tradelane_entrance_ring();

            BehaviorEvent message = new();
            message.type = BEHAVIOR_EVENT_TRADELANE;
            message.data = data;
            behavior.receive(message);
        }

        uint ring2 = CShipOf(this)!.get_tradelane_exit_ring();
        uint ring1 = CShipOf(this)!.get_tradelane_entrance_ring();
        Globals.g_pServer!.StopTradelane(clientID, get_id(), ring1, ring2);
        Tradelane_StopTravel(this);
        return 0;
    }

    public override FORMATION_RTYPE set_formation_offset(in Vector offset)
    {
        CShipOf(this)!.formationOffset = offset;
        return (FORMATION_RTYPE)0;
    }

    public override FORMATION_RTYPE set_formation_leader(IObjRW? leader)
    {
        CShipOf(this)!.formationLeader.set(leader);
        return (FORMATION_RTYPE)0;
    }

    public override FORMATION_RTYPE add_formation_follower(IObjRW? follower)
    {
        return CShipOf(this)!.add_formation_follower(follower);
    }

    public override FORMATION_RTYPE remove_formation_follower(IObjRW? follower)
    {
        return CShipOf(this)!.remove_formation_follower(follower);
    }

    public override int instant_dock(uint @base)
    {
        Globals.g_pServer!.LaunchComplete(@base, get_id());
        return 0;
    }

    public override int send_message(uint system)
    {
        Globals.g_pServer!.JumpInComplete(system, get_id());
        return 0;
    }

    public override int request_dock_cancel(uint reason, uint unknown)
    {
        if (Space_GetPlayer() != this)
        {
            return 0;
        }

        uint line = 0;
        switch (reason)
        {
            case 0:
                line = DOCK_TOO_FAR;
                break;
            case 1:
                line = TRADE_LANE_DISRUPTED;
                break;
            case 5:
                line = FORMATION_LOST;
                break;
        }
        if (line != 0)
        {
            Say(line);
        }
        return 0;
    }
}

public static partial class Globals
{
    public static bool Ship_GetDockCamera(GameObject? @object, uint dock, ref Transform camera)
    {
        return FindDockCamera(@object, "HPDockCam", dock, ref camera);
    }

    public static uint Ship_GetObjectName(CSimple? simple)
    {
        if (simple == null)
        {
            return 0;
        }
        if (CShip.cast(simple) != null)
        {
            return simple.archetype!.idsName;
        }
        return simple.get_name();
    }

    public static uint Ship_GetPilotName(CSimple? simple, WString name)
    {
        name.assign("");
        CShip? ship = CShip.cast(simple);
        if (ship != null)
        {
            name.assign(ship.get_pilot_name());
        }
        return name.str != null ? (uint)name.str.Length : 0;
    }
}

internal static partial class ship_cpp
{
    internal static readonly uint CARGO_EXPIRED = CreateID("cargo_expired");
    internal static readonly uint WEAPON_EXPIRED = CreateID("weapon_expired");
    internal static readonly uint HULL_BREACH_IMMINENT = CreateID("hull_breach_imminent");
    internal static readonly uint ENGINE_CRITICAL = CreateID("engine_critical");
    internal static readonly uint DANGER = CreateID("danger");
    internal static readonly uint ENTERING_SUN_CORONA = CreateID("entering_sun_corona");
    internal static readonly uint ENTERING_ATMOSPHERE = CreateID("entering_atmosphere");
    internal static readonly uint TRADE_LANE_DISRUPTED = CreateID("nnvoice_trade_lane_disrupted");
    internal static readonly uint DOCK_GRANTED = CreateID("dock_granted");
    internal static readonly uint DOCK_DENIED_HOSTILE = CreateID("dock_denied_hostile");
    internal static readonly uint DOCK_DENIED_LOCKED = CreateID("dock_denied_locked");
    internal static readonly uint CANNOT_DOCK = CreateID("cannot_dock");
    internal static readonly uint WAITING_TO_DOCK = CreateID("waiting_to_dock");
    internal static readonly uint DOCK_TOO_FAR = CreateID("nnv_dock_too_far");
    internal static readonly uint FORMATION_LOST = CreateID("nnv_formation_lost");
    internal const float LAND_TIME = 3.0f;
    internal const float HULL_BREACH_HEALTH = 0.2f;
    internal const float JUMP_FADE_OUT_TIME = 1.5f;
    internal const float JUMP_FADE_IN_TIME = 1.5f;
    internal static bool jumpFadeOutReady = true;
    internal const uint ENGINE_GROUP_TYPES = 0x3F00;
    internal const int BEHAVIOR_EVENT_DYING = 7;
    internal const uint REQUEST_DOCK = 0;
    internal const uint REQUEST_LANE = 2;

    internal static void Say(uint line)
    {
        Messaging_Say(line, false);
    }

    internal static CShip? CShipOf(Ship? ship)
    {
        return CShip.cast(ship);
    }

    internal static void FindBay(Ship? ship, ref global::Liberty.Engine.Scene.HardpointInfo bay)
    {
        int part = 0;
        CacheString hardpoint = CShipOf(ship)!.shiparch()!.hpBaySurface;
        if (hardpoint.value.Length == 0 || !FindHardpoint_PS(ship!.get_index(), hardpoint, ref part, ref bay))
        {
            bay.Point = new Vector(0.0f, 0.0f, 0.0f);
            bay.Orientation = Matrix3.Identity;
        }
    }

    internal static void PlayAtBay(Ship? ship, Archetype_Client.ISound? sound)
    {
        global::Liberty.Engine.Scene.HardpointInfo bay = default;
        FindBay(ship, ref bay);
        EffectArch arch = new();
        arch.snd_effect = sound;
        Transform transform = new(bay.Orientation, bay.Point);
        basicEffectFactory.create(arch, ship, ship!.get_index(), transform, null);
        arch.Delete();
    }

    internal static bool Appearance_GetValue(int instance, ref global::Liberty.Rendering.Materials.Appearance.AppearanceValue value)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
        if (appearance != null)
        {
            return appearance.GetValue(instance, out value);
        }
        return false;
    }

    internal static void Appearance_SetGlareDirection(in Vector direction, in Vector up)
    {
    }

    internal static void Appearance_SetGlare(uint value)
    {
    }

    internal static bool FindDockCamera(GameObject? @object, string? kind, uint dock, ref Transform camera)
    {
        string name = Text.Fit(CFormat.Sprintf("%s%c", kind, 'A' + dock), 64 - 1);
        return @object!.get_hardpoint(name, ref camera.Translation, ref camera.Orientation) == 0;
    }

    internal static float Lerp(float from, float to, float t)
    {
        return (to - from) * t + from;
    }

    internal static void TellDying(Watcher<IObjRW> watcher, uint ship)
    {
        IObjRW? @object = watcher.get();
        if (@object == null || !Space_IsPlayerShip(@object.get_id()))
        {
            return;
        }
        IBehaviorManager? behavior = CShip.cast(@object.cobject())!.get_behavior_interface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.type = BEHAVIOR_EVENT_DYING;
            message.data = ship;
            behavior.receive(message);
        }
    }

    public partial class Action_Land : IAction, PhySys.Controller
    {
        public override string? get_id()
        {
            return "Land";
        }

        public GameObject? ship;
        public uint dockTarget;
        public float elapsed = 0.0f;
        public float speed = 0.0f;
        public bool instant = false;
        public Matrix3 orientation;

        public PhySys.Controller_State Controller_state { get; } = new();
    }

    public partial class JumpOut : IAction, PhySys.Controller
    {
        public override string? get_id()
        {
            return "JumpOut";
        }

        public uint gateType;
        public float elapsed = 0.0f;
        public float duration;
        public GameObject? ship;
        public Quaternion startOrient;
        public Vector startPos;
        public Quaternion endOrient;
        public Vector endPos;
        public bool done = false;

        public PhySys.Controller_State Controller_state { get; } = new();
    }

    internal static ushort NextLauncher(global::System.Func<CEquip?> step)
    {
        CEquip? active;
        for (active = step(); active != null; active = step())
        {
            if (CELauncher.cast(active) != null && active.IsActive())
            {
                break;
            }
        }
        CEquip? next = step();
        if (next == null)
        {
            next = step();
        }
        if (next == active || next == null)
        {
            return SUBOBJ_ID_NONE;
        }
        return next.GetID();
    }

    public partial class Action_Land
    {
        public Action_Land(GameObject? ship, CEqObj? target)
        {
            this.ship = ship;
            dockTarget = 0;
            if (ship == null)
            {
                return;
            }

            CShip? cship = CShip.cast(ship);
            PhySys.Controller.Register(this, cship);
            cship!.enable_collisions_r(false);
            if (cship.is_control_excluded(CEqObj.EXCLUDE_ALL))
            {
                cship.set_control_exclusion(0);
            }
            cship.set_control_exclusion(CEqObj.EXCLUDE_ALL);

            dockTarget = target!.dockTarget;
            Vector position = default;
            target.launch_pos(ref position, ref orientation, 0);
            orientation.SetI(-orientation.GetI());
            orientation.SetK(-orientation.GetK());

            speed = ship.get_velocity().Magnitude();
            instant = !((Archetype.EqObj)target.archetype!).dockingCamera;
            cship.set_throttle(0.0f);
        }

        protected override void Destruct()
        {
            Controller_state.Delete();
            base.Destruct();
        }

        public override bool update(float dt)
        {
            elapsed += dt;
            if (ship != null && (instant || elapsed >= LAND_TIME))
            {
                if (ship == Space_GetPlayer())
                {
                    Space_SetPendingBase(dockTarget);
                }
                else
                {
                    ship.set_vanished(true);
                }
            }
            return true;
        }

        public virtual void simulate(float delta)
        {
            if (ship == null || instant || elapsed >= LAND_TIME)
            {
                return;
            }

            CObject? cobj = ship.cobject();
            float velocity = elapsed * 50.0f + speed;
            if (velocity > 100.0f)
            {
                velocity = 100.0f;
            }
            Vector step = -orientation.GetK() * velocity * delta;
            Vector position = ship.get_position() + step;
            cobj!.beam_object(position, cobj.get_orientation(), false);
        }
    }

    public partial class JumpOut
    {
        public JumpOut(GameObject? ship, float duration, uint gateType)
        {
            this.gateType = gateType;
            this.duration = duration;
            this.ship = ship;
            if (ship == null)
            {
                return;
            }
            CEqObj? eqobj = CEqObj.cast(ship);
            if (eqobj == null)
            {
                return;
            }

            eqobj.enable_collisions_r(false);
            ship.set_throttle(1.0f);
            ship.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));

            Transform start = ship.get_transform();
            Transform end = start;
            JumpEffect? effect = ((Ship)ship).jumpEffect;
            if (effect != null)
            {
                end = effect.transform;
            }
            startOrient = new Quaternion(start.Orientation);
            endOrient = new Quaternion(end.Orientation);
            startPos = start.Translation;
            endPos = end.Translation;
            PhySys.Controller.Register(this, eqobj);
        }

        protected override void Destruct()
        {
            Controller_state.Delete();
            base.Destruct();
        }

        public override bool update(float dt)
        {
            if (!done)
            {
                ((PhySys.Controller)this).wakeup();
            }
            return !done;
        }

        public virtual void simulate(float delta)
        {
            elapsed += delta;
            if (elapsed > duration)
            {
                done = true;
                return;
            }

            float t = elapsed / duration;
            t = t * t;
            if (t > 1.0f)
            {
                t = 1.0f;
            }

            Quaternion orient;
            if ((gateType & OBJ_JUMP_HOLE) != 0)
            {
                orient = startOrient;
            }
            else
            {
                orient = Quaternion.Slerp(startOrient, endOrient, t);
            }

            Vector position = default;
            position.X = Lerp(startPos.X, endPos.X, t);
            position.Y = Lerp(startPos.Y, endPos.Y, t);
            position.Z = Lerp(startPos.Z, endPos.Z, t);

            CShip? cship = CShip.cast(ship);
            if (cship != null)
            {
                Matrix3 orientation = new(orient);
                cship.beam_object(position, orientation, false);
            }
        }
    }
}
