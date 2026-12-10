
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CShip_cpp;

public static partial class LaunchActionVars
{
    public const float launch_speed = 80.0f;
    public const float launch_decel = 150.0f;
    public const float launch_offset = 150.0f;
}

public partial class JumpIn : IAction, PhySys.Controller
{
    public JumpIn(IObjRW? @object, in Vector position, in Matrix3 orientation, float jump_duration)
    {
        ship.set(@object);
        done = false;
        CShip? cship = ship_of(ship.get());
        destination.Translation = position;
        destination.Orientation = orientation;
        distance = jump_duration * 2000.0f;
        duration = jump_duration;
        time = 0.0f;
        speed = JUMP_IN_SPEED;
        unknown60 = 10.0f;
        cship.enable_collisions_r(false);
        cship.set_throttle(0.0f);
        cship.beam_object(position, orientation, false);
        PhySys.Controller.Register(this, cship);
    }

    protected override void Destruct()
    {
        if (ship.get() != null)
        {
            CObject? @object = cobject_of(ship.get());
            if (@object != null)
            {
                @object.enable_collisions_r(true);
            }
        }
        PhySys.Controller.UnRegister(this);
        ship.Delete();
        Controller_state.Delete();
        base.Destruct();
    }

    public override string? get_id()
    {
        return "JumpIn";
    }

    public override bool update(float arg0)
    {
        if (!done)
        {
            ((PhySys.Controller)this).wakeup();
        }
        return !done;
    }

    public Watcher<IObjRW> ship = new();
    public float time;
    public float duration;
    public float distance;
    public Transform destination = Transform.Identity;
    public float speed;
    public float unknown60;
    public bool done;

    public PhySys.Controller_State Controller_state { get; } = new();
}

public partial class Launch : IAction, PhySys.Controller, Pub.AI.DirectiveCallback
{
    protected override void Destruct()
    {
        if (ship.get() != null)
        {
            IBehaviorManager? behavior = GetBehaviorManager(ship.get());
            if (behavior != null)
            {
                behavior.remove_directive_callback(this);
            }
        }
        ship.Delete();
        Controller_state.Delete();
        base.Destruct();
    }

    public override string? get_id()
    {
        return "Launch";
    }

    public Watcher<IObjRW> ship = new();
    public CEqObj? @base;
    public uint baseType;
    public int dock;
    public float time;
    public Vector position;
    public Vector direction;
    public bool instant;
    public bool done;
    public Matrix3 orientation;
    public float coastSpeed;

    public PhySys.Controller_State Controller_state { get; } = new();
}

public partial class JumpIn
{
    public virtual void simulate(float delta)
    {
        if (ship.get() == null)
        {
            done = true;
            return;
        }

        CShip? cship = ship_of(ship.get());
        time += delta;
        if (time >= duration)
        {
            done = true;
            cship.beam_object(destination.Translation, destination.Orientation, false);
            cship.set_throttle(0.0f);
            IObjDB? database = cship.get_object_database();
            if (database != null)
            {
                Universe.ISystem? system = database.get_system();
                if (system != null)
                {
                    ship.get().send_message(system.get_id());
                }
            }
        }
        else
        {
            float left = (duration - time) / duration;
            left *= left;
            if (left > 1.0f)
            {
                left = 1.0f;
            }
            else if (left < 0.0f)
            {
                left = 0.0f;
            }
            left *= distance;
            cship.beam_object(destination.Orientation.GetK() * left + destination.Translation, destination.Orientation, false);
        }
    }
}

public partial class Launch
{
    public Launch(IObjRW? @object, CEqObj? from, int index)
    {
        ship.set(@object);
        @base = from;
        baseType = 0;
        dock = index;
        time = 0.0f;
        position = new Vector(0.0f, 0.0f, 0.0f);
        direction = new Vector(0.0f, 0.0f, 0.0f);
        instant = false;
        done = false;
        coastSpeed = 0.0f;
        orientation = Matrix3.Identity;
        baseType = @base.get_type();
        if ((baseType & OBJ_DOCKING_RING) != 0)
        {
            dock = 1;
        }
    }

    public void start()
    {
        CObject? @object = cobject_of(ship.get());
        if ((baseType & OBJ_DOCKING_RING) != 0)
        {
            @object.enable_collisions_r(false);
            CEqObj.cast(@object).set_control_exclusion(LAUNCH_EXCLUSION_RING);
            ship.get().set_throttle(0.0f);
            @base.launch_pos(ref position, ref orientation, dock);
            position += -orientation.GetK() * LaunchActionVars.launch_offset;
            Vector mount = default;
            HardpointPosition(@object.get_index(), "hpmount", ref mount, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
            position += @object.get_position() - mount;
            direction = orientation.GetK();
            coastSpeed = LaunchActionVars.launch_speed * LaunchActionVars.launch_coast_time;
            PhySys.Controller.Register(this, @object);
            instant = !@base.eqobjarch().dockingCamera;
        }
        else if ((baseType & LAUNCH_DIRECTIVE_TYPES) != 0)
        {
            Pub.AI.DirectiveLaunchOp op = new Pub.AI.DirectiveLaunchOp();
            op.target = @base.get_id();
            op.index = dock;
            op.terminal = 1;
            IBehaviorManager? behavior = GetBehaviorManager(ship.get());
            if (behavior != null)
            {
                behavior.set_directive_callback(this);
                CEqObj.cast(@object).set_control_exclusion(LAUNCH_EXCLUSION_DIRECTIVE);
                IDirectiveInfo info = new IDirectiveInfo();
                info.kind = 1;
                info.fireWeapons = op.fireWeapons;
                info.behavior = LAUNCH_BEHAVIOR;
                behavior.set_current_directive(info, op);
            }
        }
    }

    public virtual void directive_event(uint arg0, uint arg1)
    {
        if (ship.get() != null)
        {
            CEqObj.cast(cobject_of(ship.get())).set_control_exclusion(0);
            ship.get().instant_dock(@base.get_id());
            done = true;
        }
    }

    public override bool update(float arg0)
    {
        if (ship.get() == null)
        {
            done = true;
        }
        else if ((baseType & OBJ_DOCKING_RING) != 0)
        {
            if (!instant)
            {
                done = LaunchActionVars.launch_decel_time + LaunchActionVars.launch_coast_time <= time;
                if (done)
                {
                    ship.get().set_throttle(1.0f);
                    CObject? @object = cobject_of(ship.get());
                    PhySys.AddToVelocity(@object, @object.get_orientation().GetK() * -LaunchActionVars.launch_speed);
                }
            }
            if (done)
            {
                CObject? @object = cobject_of(ship.get());
                if (!SinglePlayer() && ship.get().is_player())
                {
                    Matrix3 turned = ship.get().get_orientation();
                    turned.YRotateRight((float)(CRuntime.rand() / 32768.0f * (MathConstants.Pi / 4.0) - MathConstants.Pi / 8.0));
                    turned.XRotateRight((float)(CRuntime.rand() / 32768.0f * (MathConstants.Pi / 4.0) - MathConstants.Pi / 8.0));
                    @object.beam_object(ship.get().get_center_of_mass(), turned, false);
                }
                @object.enable_collisions_r(true);
                CEqObj.cast(@object).set_control_exclusion(0);
                ship.get().instant_dock(@base.get_id());
                ship.get().set_throttle(1.0f);
                IBehaviorManager? behavior = GetBehaviorManager(ship.get());
                if (behavior != null)
                {
                    behavior.update_current_behavior_throttle(1.0f);
                }
            }
            else
            {
                ((PhySys.Controller)this).wakeup();
            }
        }
        return !done;
    }

    public virtual void simulate(float delta)
    {
        if ((baseType & OBJ_DOCKING_RING) != 0)
        {
            time += delta;
        }
        if (ship.get() == null)
        {
            return;
        }
        CObject? @object = cobject_of(ship.get());
        if (instant)
        {
            @object.beam_object(position, orientation, false);
            done = true;
            return;
        }
        float speed;
        if (time < LaunchActionVars.launch_decel_time)
        {
            float left = LaunchActionVars.launch_decel_time - time;
            float fraction = left / LaunchActionVars.launch_decel_time;
            speed = LaunchActionVars.launch_decel * fraction * fraction + LaunchActionVars.launch_speed * left + coastSpeed;
        }
        else
        {
            speed = (LaunchActionVars.launch_coast_time + LaunchActionVars.launch_decel_time - time) /
                LaunchActionVars.launch_coast_time * coastSpeed;
        }
        @object.beam_object(position + direction * speed, orientation, false);
    }
}

public partial class CShip
{
    public CShip() : base(CObject.Class.CSHIP_OBJECT)
    {
        groupID = 0;
        formationSpeed = 0;
        launchClear = false;
        atmosphereSolar = null;
        groupName = 0;
        subTarget = SUBOBJ_ID_NONE;
        throttle = 0.0f;
        thrustPower = 0.0f;
        maxThrustPower = 0.0f;
        bayOpenCount = 0;
        bayState = BAY_CLOSED;
        tradelaneSpeed = 0.0f;
        usingTradelane = false;
        player = false;
        angularDragFactor = 1.0f;
        gunStatsDirty = true;
        formationOffset = default;
        followOffset = default;
        steering.SetOwner(this);
        nudgeEngine.SetOwner(this);
        strafeEngine.SetOwner(this);
        formationFollowers.reserve(16);
        followers.reserve(16);
        targetedBy.reserve(16);
    }

    protected override void Destruct()
    {
        actions.free();
        flush_animations();
        actions.Delete();
        strafeEngine.Delete();
        nudgeEngine.Delete();
        steering.Delete();
        bayAnimation.Destruct();
        target.Delete();
        foreach (var watcher in targetedBy)
        {
            watcher.Delete();
        }
        foreach (var watcher in followers)
        {
            watcher.Delete();
        }
        followLeader.Delete();
        foreach (var watcher in formationFollowers)
        {
            watcher.Delete();
        }
        formationLeader.Delete();
        Controller_state.Delete();
        base.Destruct();
    }

    protected override CEquip? alloc_equip(ushort id, Archetype.Equipment? arch, bool temporary)
    {
        switch (arch.get_class_type())
        {
            case Archetype.AClassType.ENGINE:
                return new CEEngine(this, id, (Archetype.Engine?)arch, temporary);
            case Archetype.AClassType.THRUSTER:
                return new CEThruster(this, id, (Archetype.Thruster?)arch, temporary);
            case Archetype.AClassType.TRACTOR:
                return new CETractor(this, id, (Archetype.Tractor?)arch, temporary);
            default:
                return base.alloc_equip(id, arch, temporary);
        }
    }

    public override void disable_controllers()
    {
        base.disable_controllers();
        ((CPhysControllerEquip)steering).DisableController();
        ((CPhysControllerEquip)nudgeEngine).DisableController();
        ((CPhysControllerEquip)strafeEngine).DisableController();
        PhySys.Controller.UnRegister(this);
    }

    public override void enable_controllers()
    {
        base.enable_controllers();
        steering.EnableController();
        nudgeEngine.EnableController();
        strafeEngine.EnableController();
        PhySys.Controller.Register(this, this);
    }

    public override void flush_animations()
    {
        AnimDB.Rem(bayAnimation.handle);
        if (bayAnimation.handle != -1)
        {
            DALib.Anim.ScriptStop(bayAnimation.handle);
            DALib.Anim.ReleaseScriptInstance(bayAnimation.handle);
            bayAnimation.handle = -1;
        }
        base.flush_animations();
    }

    public override int update(float delta, uint flags)
    {
        if ((flags & CObject.NO_ACTIONS) == 0)
        {
            actions.update(delta);
        }
        update_zones(delta, flags);
        base.update(delta, flags);
        if ((flags & CObject.NO_DYNAMICS) == 0)
        {
            PhySys.Wakeup(this);
            float linear = get_linear_drag() / get_mass();
            Vector angular = get_angular_drag();
            Vector inertia = PhySys.GetMomentOfInertia(this);
            Vector damping = new Vector(angular.X / inertia.X, angular.Y / inertia.Y, angular.Z / inertia.Z);
            PhySys.SetDamping(this, linear, damping);
        }

        if (bayState == BAY_OPENING)
        {
            float duration = DALib.Anim.GetDuration(bayAnimation.handle);
            if (DALib.Anim.GetCurrentTime(bayAnimation.handle) >= duration)
            {
                bayState = BAY_OPEN;
            }
        }
        else if (bayState == BAY_CLOSING)
        {
            if (DALib.Anim.GetCurrentTime(bayAnimation.handle) <= 0.0f)
            {
                bayState = BAY_CLOSED;
            }
        }

        atmosphereSolar = null;
        if (objectDB != null && PhySys.GetCollisionState(this))
        {
            ISpatialPartition? spatial = objectDB.get_spatial(ATMOSPHERE_OBJECT_TYPES);
            if (spatial != null)
            {
                ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
                if (spatial.query(new Geometry.Sphere(get_position(), ATMOSPHERE_SEARCH_RADIUS), found) > 0)
                {
                    for (uint i = 0; i < found.count; i++)
                    {
                        CSolar? solar = CSolar.cast(cobject_of((IObjRW?)found[i]));
                        if (solar != null && solar.get_atmosphere_immersion(get_position()) > 0.0f)
                        {
                            atmosphereSolar = solar;
                            break;
                        }
                    }
                }
            }
        }

        if (target.get() != null && !target.get().is_targetable())
        {
            set_target(null);
            subTarget = SUBOBJ_ID_NONE;
        }
        return 0;
    }

    public void VerifyTarget()
    {
        if (target.get() == null)
        {
            subTarget = SUBOBJ_ID_NONE;
        }
        else if (subTarget != SUBOBJ_ID_NONE && !IsDescendant(target.get().get_index(), get_renderable_subtarget()))
        {
            subTarget = SUBOBJ_ID_NONE;
        }
    }

    public bool get_tgt_lead_fire_pos(IObjInspect? target_object, ref Vector position)
    {
        if (target_object == null)
        {
            return false;
        }
        bool led = false;
        ref readonly ShipGunStats stats = ref get_gun_stats();
        float range_sq = 0.0f;
        if (stats.guns > 0)
        {
            Vector target_velocity = target_object.get_velocity();
            Vector target_position = default;
            if (target_object.get_sub_obj_center_of_mass(subTarget, ref target_position) != 0)
            {
                target_position = target_object.get_center_of_mass();
            }
            Vector relative_position = target_position - get_position();
            Vector relative_velocity = target_velocity - get_velocity();
            float time = 0.0f;
            if (CEGun.ComputeTimeToTgt(relative_position, relative_velocity, stats.gunMean, ref time))
            {
                position = target_position + relative_velocity * time;
                led = true;
            }
            range_sq = stats.gunRange * stats.gunRange;
        }
        else if (stats.missiles > 0)
        {
            range_sq = stats.missileRange * stats.missileRange;
        }
        if (!led)
        {
            position = target_object.get_position();
        }
        return (position - get_position()).MagnitudeSquared() < range_sq;
    }

    public bool get_tgt_lead_fire_pos(ref Vector position)
    {
        return get_tgt_lead_fire_pos(target.get(), ref position);
    }

    public bool get_farthest_active_gun_range(ref float range)
    {
        ref readonly ShipGunStats stats = ref get_gun_stats();
        if (stats.guns != 0)
        {
            range = stats.gunRange;
            return true;
        }
        if (stats.missiles != 0)
        {
            range = stats.missileRange;
            return true;
        }
        range = 0.0f;
        return false;
    }

    public ref readonly ShipGunStats get_gun_stats()
    {
        if (!gunStatsDirty)
        {
            return ref gunStats;
        }
        CShip self = this;
        self.gunStatsDirty = false;
        self.gunStats.clear();

        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.GUN_TYPE);
        CEGun? gun;
        while ((gun = (CEGun?)equipManager.Traverse(traverser)) != null)
        {
            if (!gun.IsFunctioning() || (!player && gun.GunArch().autoTurret))
            {
                continue;
            }
            float range = gun.GetMunitionRange();
            if (gun.MunitionArch().is_guided())
            {
                self.gunStats.missiles++;
                if (range > gunStats.missileRange)
                {
                    self.gunStats.missileRange = range;
                }
            }
            else
            {
                self.gunStats.guns++;
                if (range > gunStats.gunRange)
                {
                    self.gunStats.gunRange = range;
                }
                self.gunStats.gunMean += gun.GunArch().muzzleVelocity;
            }
        }
        if (gunStats.guns != 0)
        {
            self.gunStats.gunMean /= gunStats.guns;
        }
        else
        {
            self.gunStats.gunMean = 0.0f;
        }
        return ref gunStats;
    }

    public bool any_thrusters_on()
    {
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.THRUSTER_TYPE);
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            if (equip.IsActive())
            {
                return true;
            }
        }
        return false;
    }

    public void set_throttle(float new_throttle)
    {
        throttle = new_throttle;

        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.ENGINE_TYPE);
        CEEngine? engine;
        while ((engine = CEEngine.cast(equipManager.Traverse(traverser))) != null)
        {
            if (!engine.IsActive())
            {
                engine.Activate(true);
            }
        }
    }

    public override uint get_name()
    {
        return archetype.idsName;
    }

    public Vector get_nudge_vec()
    {
        return nudgeEngine.GetNudgeVec();
    }

    public void set_nudge_vec(in Vector nudge)
    {
        nudgeEngine.SetNudgeVec(nudge);
    }

    public StrafeDir get_strafe_dir()
    {
        return strafeEngine.GetStrafe();
    }

    public void set_strafe_dir(StrafeDir direction)
    {
        strafeEngine.SetStrafe(direction);
    }

    public bool is_cruise_active()
    {
        CEEngine? engine = CEEngine.cast(equipManager.FindFirst(CEquip.ENGINE_TYPE));
        return engine != null && engine.IsCruiseEngaged();
    }

    public bool is_using_tradelane()
    {
        return usingTradelane;
    }

    public void use_tradelane(bool on)
    {
        usingTradelane = on;
    }

    public void set_tradelane_speed(float speed)
    {
        tradelaneSpeed = speed;
    }

    public float get_tradelane_speed()
    {
        return usingTradelane ? tradelaneSpeed : 0.0f;
    }

    public void stop_tradelane()
    {
        LaneAction? lane = (LaneAction?)actions.find("LaneAction");
        if (lane != null)
        {
            usingTradelane = false;
            lane.finish(true);
        }
    }

    public uint get_tradelane_entrance_ring()
    {
        LaneAction? lane = (LaneAction?)actions.find("LaneAction");
        return lane != null ? lane.get_entrance_ring() : 0;
    }

    public uint get_tradelane_exit_ring()
    {
        LaneAction? lane = (LaneAction?)actions.find("LaneAction");
        return lane != null ? lane.get_exit_ring() : 0;
    }

    public void request_exit_tradelane()
    {
        LaneAction? lane = (LaneAction?)actions.find("LaneAction");
        if (lane == null)
        {
            return;
        }
        lane.request_exit();
        foreach (var follower in followers)
        {
            if (follower.get() == null)
            {
                continue;
            }
            IBehaviorManager? behavior = GetBehaviorManager(follower.get());
            if (behavior != null)
            {
                TradelaneEvent lane_event = new TradelaneEvent();
                lane_event.instant = false;
                lane_event.position = 0.0f;
                lane_event.unknown08 = 0;
                lane_event.ship = id;
                lane_event.target = 0;
                lane_event.nextRing = 0;
                lane_event.exitLane = true;
                lane_event.enter = false;
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Common/CShip.cpp", 808, "request_exit_tradelane");
                BehaviorEvent @event = new BehaviorEvent();
                @event.type = TRADELANE_EVENT;
                @event.data = lane_event;
                behavior.receive(@event);
            }
        }
    }

    public int go_tradelane(IObjInspect? entrance, IObjInspect? exit, IObjRW? self, bool instant, float position)
    {
        usingTradelane = true;
        actions.add(new LaneAction(entrance, exit, self, instant, position));
        return 0;
    }

    public bool is_launching()
    {
        return actions.find("Launch") != null;
    }

    public bool is_jumping()
    {
        return actions.find("JumpIn") != null;
    }

    public IObjRW? next_target(bool previous)
    {
        CEScanner? scanner = scanner_of(equipManager);
        if (scanner == null)
        {
            return null;
        }
        ScanList list = scanner.scanList;
        int count = list.count;
        if (count < 1)
        {
            return null;
        }

        int current = -1;
        if (target.get() != null)
        {
            for (int i = 0; i < count; i++)
            {
                if (target.get() == list.list[i].get())
                {
                    current = i;
                    break;
                }
            }
        }

        int index = current;
        int step = previous ? -1 : 1;
        for (int tries = 0; tries < count; tries++)
        {
            index += step;
            if (index < 0)
            {
                index = count - 1;
            }
            else if (index >= count)
            {
                index = 0;
            }
            if (index != current && list.list[index].get() != null)
            {
                uint type = CSimple.cast(cobject_of(list.list[index].get())).type;
                if (type != OBJ_NONE && type != UNTARGETABLE_TYPE)
                {
                    return list.list[index].get();
                }
            }
        }
        return null;
    }

    public bool is_enemy(IObjInspect? @object)
    {
        CEqObj? eqobj = CEqObj.cast(@object.cobject());
        if (eqobj == null)
        {
            return false;
        }
        float attitude = default;
        return Reputation.Vibe.AttitudeTowards(eqobj.get_vibe(), get_vibe(), ref attitude) == 0 &&
            attitude <= Reputation.HOSTILE_REPUTATION;
    }

    public IObjRW? next_enemy()
    {
        IObjRW? best = null;
        float best_distance = 1.0e9f;
        float current_distance = -1.0f;
        if (target.get() != null && is_enemy(target.get()))
        {
            current_distance = (target.get().get_position() - get_position()).Magnitude();
        }

        CEScanner? scanner = scanner_of(equipManager);
        if (scanner == null)
        {
            return null;
        }
        ScanList list = scanner.scanList;
        for (int i = 0; i < list.count; i++)
        {
            IObjRW? @object = list.list[i].get();
            if (@object != null && is_enemy(@object) && !@object.is_dying())
            {
                float distance = (@object.get_position() - get_position()).Magnitude();
                if (distance < best_distance && distance > current_distance)
                {
                    best_distance = distance;
                    best = @object;
                }
            }
        }

        if (best == null)
        {
            float nearest = 1.0e9f;
            for (int i = 0; i < list.count; i++)
            {
                IObjRW? @object = list.list[i].get();
                if (@object != null && is_enemy(@object) && !@object.is_dying())
                {
                    float distance = (@object.get_position() - get_position()).Magnitude();
                    if (distance < nearest)
                    {
                        nearest = distance;
                        best = @object;
                    }
                }
            }
        }
        return best;
    }

    public IObjRW? previous_enemy()
    {
        IObjRW? best = null;
        float best_distance = -1.0f;
        float current_distance = 1.0e9f;
        if (target.get() != null && is_enemy(target.get()))
        {
            current_distance = (target.get().get_position() - get_position()).Magnitude();
        }

        CEScanner? scanner = scanner_of(equipManager);
        if (scanner == null)
        {
            return null;
        }
        ScanList list = scanner.scanList;
        for (int i = 0; i < list.count; i++)
        {
            IObjRW? @object = list.list[i].get();
            if (@object != null && is_enemy(@object) && !@object.is_dying())
            {
                float distance = (@object.get_position() - get_position()).Magnitude();
                if (distance > best_distance && distance < current_distance)
                {
                    best_distance = distance;
                    best = @object;
                }
            }
        }

        if (best == null)
        {
            float farthest = -1.0f;
            for (int i = 0; i < list.count; i++)
            {
                IObjRW? @object = list.list[i].get();
                if (@object != null && is_enemy(@object) && !@object.is_dying())
                {
                    float distance = (@object.get_position() - get_position()).Magnitude();
                    if (distance > farthest)
                    {
                        farthest = distance;
                        best = @object;
                    }
                }
            }
        }
        return best;
    }

    public void set_sub_target(ushort sub_obj)
    {
        subTarget = sub_obj;
    }

    public ushort get_sub_target()
    {
        return subTarget;
    }

    public int get_renderable_subtarget()
    {
        if (target.get() == null || subTarget == SUBOBJ_ID_NONE)
        {
            return -1;
        }
        CEqObj? @object = CEqObj.cast(cobject_of(target.get()));
        return @object != null ? @object.sub_obj_id_to_inst(subTarget) : -1;
    }

    public IObjRW? get_target()
    {
        return target.get();
    }

    public void set_target(IObjRW? new_target)
    {
        if (target.get() == new_target)
        {
            return;
        }
        if (target.get() != null)
        {
            CShip? ship = ship_of(target.get());
            if (ship != null)
            {
                ship.notify_set_target(this, false);
            }
        }
        if (new_target != null)
        {
            CShip? ship = ship_of(new_target);
            if (ship != null)
            {
                ship.notify_set_target(this, true);
            }
        }
        target.set(new_target);
    }

    public int get_targeted_enemy_count()
    {
        int count = 0;
        foreach (var enemy in targetedBy)
        {
            if (enemy.get() != null)
            {
                count++;
            }
        }
        return count;
    }

    public void notify_set_target(CShip? ship, bool targeting)
    {
        uint ship_id = ship.id;
        if ((ship.type & TARGETING_SHIP_TYPES) == 0)
        {
            return;
        }
        if (targeting)
        {
            foreach (var watcher in targetedBy)
            {
                if (watcher.get() == null)
                {
                    watcher.CopyFrom(ship);
                    return;
                }
            }
            targetedBy.push_back(new Watcher<CShip>(ship));
        }
        else
        {
            foreach (var watcher in targetedBy)
            {
                if (watcher.get() != null && watcher.get().id == ship_id)
                {
                    watcher.CopyFrom((CShip?)null);
                }
            }
        }
    }

    public uint get_group_name()
    {
        if (groupName == 0)
        {
            uint affiliation = default;
            if (Reputation.Vibe.GetAffiliation(get_vibe(), ref affiliation, false) == 0)
            {
                return Reputation.get_name(affiliation);
            }
        }
        return groupName;
    }

    public virtual void init(CShip.CreateParms parms)
    {
        base.init(parms);
        groupName = parms.groupName;
        usingTradelane = parms.usingTradelane;

        Universe.IBase? ibase = Universe.get_base(@base);
        if (ibase != null)
        {
            ibase.set_system(objectDB.get_system().get_id());
        }
        enable_controllers();

        Archetype.Ship? arch = shiparch();
        if (arch.bayDoorAnim.value.Length != 0)
        {
            bayAnimation.handle = DALib.Anim.CreateScriptInstance(arch.get_script_index(), get_index(), arch.bayDoorAnim.value);
        }

        CEquipTraverser guns = new CEquipTraverser((int)CEquip.GUN_TYPE);
        CEGun? gun;
        while ((gun = CEGun.cast(equipManager.Traverse(guns))) != null)
        {
            if (!gun.ProjectileArch().requiresAmmo)
            {
                gun.Activate(true);
            }
        }

        CEquipTraverser powers = new CEquipTraverser((int)CEquip.POWER_TYPE);
        CEquip? plant;
        while ((plant = equipManager.Traverse(powers)) != null)
        {
            maxThrustPower += plant.IsDestroyed() ? 0.0f : ((Archetype.Power?)plant.EquipArch()).thrustCapacity;
        }
        thrustPower = maxThrustPower;
        steering.Activate(true);
        nudgeEngine.Activate(true);
        @base = parms.@base;
        init_docking_points(parms.@base);
        Reputation.Vibe.SetRank(vibe, parms.rank);
        player = ownerPlayer != 0;
    }

    public override void init_physics(in Vector velocity, in Vector angular_velocity)
    {
        PhySys.CreateParms parms = new PhySys.CreateParms();
        parms.collisionGroup = CRuntime._itoa((int)id, 24);
        parms.unmoveable = false;
        parms.mass = shiparch().mass;
        parms.animTechnique = 2;
        parms.system = objectDB.get_system().get_id();
        parms.collisionState = false;
        if (shiparch().hasRotationInertia)
        {
            parms.hasInertia = true;
            parms.momentOfInertia = shiparch().rotationInertia;
        }
        PhySys.BuildIVP_Real(this, parms);
        if (physical != null)
        {
            PhySys.AddToVelocity(this, velocity);
            PhySys.AddToAngularVelocityOS(this, get_orientation().Transpose() * angular_velocity);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: CShip::init_physics(): Failed to create ivp_real for %s. Expect a crash.",
                "Common/CShip.cpp", 1189, shiparch().archName.value);
        }
    }

    public void launch(IObjRW? self, CEqObj? from, int index)
    {
        Launch action = new Launch(self, from, index);
        actions.add(action);
        action.start();
    }

    public float open_bay()
    {
        if (bayOpenCount++ != 0)
        {
            return DALib.Anim.GetDuration(bayAnimation.handle) - DALib.Anim.GetCurrentTime(bayAnimation.handle);
        }
        float result = 0.0f;
        if (bayState == BAY_CLOSING || bayState == BAY_CLOSED)
        {
            if (bayAnimation.handle != -1)
            {
                bayState = BAY_OPENING;
                DALib.Anim.ScriptStart(bayAnimation.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward);
                AnimDB.Add(bayAnimation.handle);
                float time = DALib.Anim.GetCurrentTime(bayAnimation.handle);
                result = DALib.Anim.GetDuration(bayAnimation.handle) - time;
                if (notifier != null)
                {
                    bool open = true;
                    notify(INotify.Event.BAY_DOORS, open);
                }
                CEquipTraverser traverser = new CEquipTraverser((int)CEquip.SHIELD_TYPE);
                CEquip? shield;
                while ((shield = equipManager.Traverse(traverser)) != null)
                {
                    shield.Activate(false);
                }
            }
            else
            {
                bayState = BAY_OPEN;
            }
        }
        return result;
    }

    public float close_bay()
    {
        if (--bayOpenCount != 0)
        {
            return DALib.Anim.GetCurrentTime(bayAnimation.handle);
        }
        float result = 0.0f;
        if (bayState == BAY_OPENING || bayState == BAY_OPEN)
        {
            if (bayAnimation.handle != -1)
            {
                bayState = BAY_CLOSING;
                DALib.Anim.ScriptStart(bayAnimation.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards);
                AnimDB.Add(bayAnimation.handle);
                result = DALib.Anim.GetCurrentTime(bayAnimation.handle);
                if (notifier != null)
                {
                    bool open = false;
                    notify(INotify.Event.BAY_DOORS, open);
                }
                CEquipTraverser traverser = new CEquipTraverser((int)CEquip.SHIELD_TYPE);
                CEquip? shield;
                while ((shield = equipManager.Traverse(traverser)) != null)
                {
                    shield.Activate(true);
                }
            }
            else
            {
                bayState = BAY_CLOSED;
            }
        }
        return result;
    }

    public void jump_in(IObjRW? self, in Vector position, in Matrix3 orientation, float delay)
    {
        actions.add(new JumpIn(self, position, orientation, delay));
    }

    public void airlock_in(in Vector position, in Matrix3 orientation)
    {
        set_throttle(1.0f);
        beam_object(position, orientation, false);
    }

    public float get_cargo_hold_remaining()
    {
        float used = 0.0f;
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.INTERNAL_TYPES);
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            if (equip.GetType() == CEquip.CARGO_TYPE)
            {
                used += ((CECargo)equip).GetCount() * equip.EquipArch().volume;
            }
            else
            {
                used += equip.EquipArch().volume;
            }
        }
        float hold = shiparch().holdSize;
        return used <= hold ? hold - used : 0.0f;
    }

    public int get_repair_kit_capacity_remaining()
    {
        return capacity_remaining(equipManager, shiparch().nanobotLimit, Archetype.AClassType.REPAIR_KIT);
    }

    public int get_shield_battery_capacity_remaining()
    {
        return capacity_remaining(equipManager, shiparch().shieldBatteryLimit, Archetype.AClassType.SHIELD_BATTERY);
    }

    public int get_ammo_capacity_remaining(Archetype.Equipment? equipment)
    {
        return get_ammo_capacity_remaining(equipment.get_id());
    }

    public int get_ammo_capacity_remaining(uint arch_id)
    {
        int limit = MAX_PLAYER_AMMO;
        if (arch_id == 0)
        {
            return -1;
        }
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.CARGO_TYPE);
        CEquip? equip;
        while ((equip = equipManager.Traverse(traverser)) != null)
        {
            if (equip.EquipArch().archID.id == arch_id)
            {
                Archetype.AClassType type = equip.EquipArch().get_class_type();
                if (type != Archetype.AClassType.MUNITION && type != Archetype.AClassType.MINE && type != Archetype.AClassType.COUNTER_MEASURE)
                {
                    return -1;
                }
                int count = (int)((CECargo)equip).GetCount();
                return count <= limit ? limit - count : 0;
            }
        }
        return limit;
    }

    public int get_space_for_cargo_type(Archetype.Equipment? equipment)
    {
        int space = 0x7FFFFFFF;
        float volume = equipment.volume;
        if (volume > 0.0f)
        {
            space = FloatToInt(global::System.MathF.Floor(get_cargo_hold_remaining() / volume));
        }
        switch (equipment.get_class_type())
        {
            case Archetype.AClassType.REPAIR_KIT:
                space = global::System.Math.Min(space, get_repair_kit_capacity_remaining());
                break;
            case Archetype.AClassType.SHIELD_BATTERY:
                space = global::System.Math.Min(space, get_shield_battery_capacity_remaining());
                break;
            case Archetype.AClassType.MUNITION:
            case Archetype.AClassType.MINE:
            case Archetype.AClassType.COUNTER_MEASURE:
                space = global::System.Math.Min(space, get_ammo_capacity_remaining(equipment));
                break;
            default:
                break;
        }
        return space;
    }

    public string? get_pilot_name()
    {
        string? name = null;
        FmtStr first = new FmtStr();
        FmtStr last = new FmtStr();
        Reputation.Vibe.GetName(vibe, first, last, ref name);
        return name;
    }

    public float get_linear_drag()
    {
        float drag = shiparch().linearDrag;
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.ENGINE_TYPE);
        CEEngine? engine;
        while ((engine = CEEngine.cast(equipManager.Traverse(traverser))) != null)
        {
            if (engine.IsActive())
            {
                drag += engine.IsCruiseEngaged() ? engine.GetCruiseDrag() : engine.GetLinearDrag();
            }
        }

        if (currentDamageZone != null)
        {
            drag *= currentDamageZone.get_drag_modifier();
        }

        return drag;
    }

    public Vector get_angular_drag()
    {
        return shiparch().angularDrag * angularDragFactor;
    }

    public float get_time_to_accelerate(float throttle_value, float v0, float v1, IObject.ThrustEquipType type)
    {
        if (v0 < 0.0f)
        {
            v0 = 0.0f;
        }
        if (v1 < 0.0f)
        {
            v1 = 0.0f;
        }
        if (throttle_value > 1.0f)
        {
            throttle_value = 1.0f;
        }
        else if (throttle_value < -1.0f)
        {
            throttle_value = -1.0f;
        }
        if (v0 == 0.0f && throttle_value == 0.0f)
        {
            return 0.0f;
        }
        float mass = get_mass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            collect_force_components(throttle_value, type, ref thrust, ref drag);
            return get_time_to_accelerate(thrust / mass, mass, drag, v0, v1);
        }
        return 0.0f;
    }

    public float get_distance_travelled(float throttle_value, float v0, float time, IObject.ThrustEquipType type)
    {
        if (time < 0.0f)
        {
            return 0.0f;
        }
        if (v0 < 0.0f)
        {
            v0 = 0.0f;
        }
        if (throttle_value > 1.0f)
        {
            throttle_value = 1.0f;
        }
        else if (throttle_value < -1.0f)
        {
            throttle_value = -1.0f;
        }
        float mass = get_mass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            collect_force_components(throttle_value, type, ref thrust, ref drag);
            return get_distance_travelled(thrust / mass, mass, drag, v0, time);
        }
        return 0.0f;
    }

    public float get_initial_speed_to_coast_distance(float distance, bool engine)
    {
        if (distance <= 0.0f)
        {
            return 0.0f;
        }
        float mass = get_mass();
        if (mass > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            collect_force_components(0.0f, engine ? IObject.ThrustEquipType.ThrustEquipType_Normal : (IObject.ThrustEquipType)0, ref thrust, ref drag);
            return get_initial_speed_to_coast_distance(distance, mass, drag);
        }
        return 0.0f;
    }

    public float get_projected_throttle(float speed, IObject.ThrustEquipType type)
    {
        float direction = speed > 0.0f ? 1.0f : -1.0f;
        float thrust = 0.0f;
        float drag = 0.0f;
        collect_force_components(direction, type, ref thrust, ref drag);
        if (drag < 0.0f || global::System.Math.Abs(thrust) <= 0.01f)
        {
            return 0.0f;
        }
        float result = global::System.Math.Abs(speed) * drag / thrust;
        return result > 1.0f ? 1.0f : result;
    }

    public float get_speed(float throttle_value, IObject.ThrustEquipType type)
    {
        if (throttle_value > 1.0f)
        {
            throttle_value = 1.0f;
        }
        else if (throttle_value < -1.0f)
        {
            throttle_value = -1.0f;
        }
        if (get_mass() > 0.01)
        {
            float thrust = 0.0f;
            float drag = 0.0f;
            collect_force_components(throttle_value, type, ref thrust, ref drag);
            if (drag > 0.001f)
            {
                return thrust / drag;
            }
        }
        return 0.0f;
    }

    public float get_time_to_accelerate_angularly(float throttle_x, float throttle_y, float v0, float v1)
    {
        Vector inertia = get_moment_of_inertia();
        float torque_x = default;
        float drag_x = default;
        collect_angular_force_components(0, throttle_x, ref torque_x, ref drag_x);
        float accel_x = torque_x / inertia.X;
        float torque_y = default;
        float drag_y = default;
        collect_angular_force_components(1, throttle_y, ref torque_y, ref drag_y);
        float accel_y = torque_y / inertia.Y;
        float moment = global::System.MathF.Sqrt(inertia.X * inertia.X + inertia.Y * inertia.Y);
        return get_time_to_accelerate(global::System.MathF.Sqrt(accel_x * accel_x + accel_y * accel_y), moment, drag_y, v0, v1);
    }

    public float get_time_to_accelerate_angularly(float throttle_z, float v0, float v1)
    {
        Vector inertia = get_moment_of_inertia();
        float torque = default;
        float drag = default;
        collect_angular_force_components(2, throttle_z, ref torque, ref drag);
        return get_time_to_accelerate(torque / inertia.Z, inertia.Z, drag, v0, v1);
    }

    public float get_angular_distance_travelled(float throttle_x, float throttle_y, float v0, float time)
    {
        Vector inertia = get_moment_of_inertia();
        float torque_x = default;
        float drag_x = default;
        collect_angular_force_components(0, throttle_x, ref torque_x, ref drag_x);
        float accel_x = torque_x / inertia.X;
        float torque_y = default;
        float drag_y = default;
        collect_angular_force_components(1, throttle_y, ref torque_y, ref drag_y);
        float accel_y = torque_y / inertia.Y;
        float accel = global::System.MathF.Sqrt(accel_x * accel_x + accel_y * accel_y);
        float moment = global::System.MathF.Sqrt(inertia.X * inertia.X + inertia.Y * inertia.Y);
        return get_distance_travelled(accel, moment, drag_y, v0, time);
    }

    public float get_angular_distance_travelled(float throttle_z, float v0, float time)
    {
        Vector inertia = get_moment_of_inertia();
        float torque = default;
        float drag = default;
        collect_angular_force_components(2, throttle_z, ref torque, ref drag);
        return get_distance_travelled(torque / inertia.Z, inertia.Z, drag, v0, time);
    }

    public float get_projected_axis_throttle_XY(float speed)
    {
        Vector inertia = get_moment_of_inertia();
        float torque_x = default;
        float drag_x = default;
        collect_angular_force_components(0, 1.0f, ref torque_x, ref drag_x);
        float accel_x = torque_x / inertia.X;
        float torque_y = default;
        float drag_y = default;
        collect_angular_force_components(1, 1.0f, ref torque_y, ref drag_y);
        float accel_y = torque_y / inertia.Y;
        float accel = global::System.MathF.Sqrt(accel_x * accel_x + accel_y * accel_y);
        if (global::System.Math.Abs(accel) > 0.01f)
        {
            return drag_y * speed / (inertia.Y * accel);
        }
        return 0.0f;
    }

    public float get_projected_axis_throttle_Z(float speed)
    {
        Vector inertia = get_moment_of_inertia();
        float torque = default;
        float drag = default;
        collect_angular_force_components(2, 1.0f, ref torque, ref drag);
        float accel = torque / inertia.Z;
        if (global::System.Math.Abs(accel) > 0.01f)
        {
            return drag * speed / (inertia.Z * accel);
        }
        return 0.0f;
    }

    public float get_angular_speed_XY(float throttle_x, float throttle_y)
    {
        float torque_x = default;
        float drag_x = default;
        collect_angular_force_components(0, throttle_x, ref torque_x, ref drag_x);
        float speed_x = torque_x / drag_x;
        float torque_y = default;
        float drag_y = default;
        collect_angular_force_components(1, throttle_y, ref torque_y, ref drag_y);
        float speed_y = torque_y / drag_y;
        return global::System.MathF.Sqrt(speed_x * speed_x + speed_y * speed_y);
    }

    public float get_angular_speed_Z(float throttle_z)
    {
        float torque = default;
        float drag = default;
        collect_angular_force_components(2, throttle_z, ref torque, ref drag);
        return torque / drag;
    }

    private float get_time_to_accelerate(float accel, float mass, float drag, float v0, float v1)
    {
        if (v0 * v1 < 0.0f || v0 < 0.0f || v1 < 0.0f)
        {
            return 0.0f;
        }
        accel *= mass;
        if (drag == 0.0f)
        {
            return mass / accel * (v1 - v0);
        }
        accel /= drag;
        if (accel > 0.0f)
        {
            float limit = accel * 0.99f;
            if (v1 > limit)
            {
                v1 = limit;
            }
        }
        else if (v1 < 0.01)
        {
            v1 = 0.01f;
        }
        v0 -= accel;
        if (v0 == 0.0f)
        {
            return 0.0f;
        }
        float ratio = (v1 - accel) / v0;
        if (ratio > 0.0f)
        {
            return -(global::System.MathF.Log(ratio) * mass / drag);
        }
        return 0.0f;
    }

    private float get_distance_travelled(float accel, float mass, float drag, float v0, float time)
    {
        if (time < 0.0f || drag < 0.01f)
        {
            return 0.0f;
        }
        if (v0 < 0.0f)
        {
            v0 = 0.0f;
        }
        if (time > MAX_MOTION_TIME)
        {
            time = MAX_MOTION_TIME;
        }
        float terminal = mass * accel / drag;
        return (float)((1.0 - global::System.MathF.Exp(-1.0f / mass * drag * time)) * ((v0 - terminal) * mass) / drag + terminal * time);
    }

    private float get_initial_speed_to_coast_distance(float distance, float mass, float drag)
    {
        if (distance <= 0.0f || drag < 0.01f || mass < 0.0f)
        {
            return 0.0f;
        }
        return distance / mass * drag;
    }

    private void collect_force_components(float throttle_value, IObject.ThrustEquipType type, ref float thrust, ref float drag)
    {
        thrust = 0.0f;
        drag = 0.0f;

        bool hasEngine = false;
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.ENGINE_TYPE);
        CEEngine? engine;
        while ((engine = CEEngine.cast(equipManager.Traverse(traverser))) != null)
        {
            switch (type)
            {
                case IObject.ThrustEquipType.ThrustEquipType_Normal:
                case IObject.ThrustEquipType.ThrustEquipType_Thruster:
                    thrust += engine.GetThrust(throttle_value);
                    drag += engine.GetLinearDrag();
                    break;
                case IObject.ThrustEquipType.ThrustEquipType_Cruise:
                    if (!hasEngine)
                    {
                        thrust += engine.GetCruiseThrust(throttle_value);
                    }
                    drag += engine.GetCruiseDrag();
                    break;
                case IObject.ThrustEquipType.ThrustEquipType_Nudge:
                    drag += engine.GetLinearDrag();
                    break;
                default:
                    break;
            }
            hasEngine = true;
        }

        if (type == IObject.ThrustEquipType.ThrustEquipType_Thruster)
        {
            traverser = new CEquipTraverser((int)CEquip.THRUSTER_TYPE);
            CEThruster? thruster;
            while ((thruster = CEThruster.cast(equipManager.Traverse(traverser))) != null)
            {
                thrust += thruster.GetThrust();
            }
        }
        else if (type == IObject.ThrustEquipType.ThrustEquipType_Nudge)
        {
            thrust += throttle_value * shiparch().nudgeForce;
        }

        drag += shiparch().linearDrag;
        float total = drag;
        if (currentDamageZone != null)
        {
            drag += currentDamageZone.get_drag_modifier() * zoneDamageScale * total;
        }
    }

    private void collect_angular_force_components(uint axis, float throttle_value, ref float torque, ref float drag)
    {
        torque = steering.GetAxisSteeringTorque(axis, throttle_value);
        Vector angular = get_angular_drag();
        if (axis == 0)
        {
            drag = angular.X;
        }
        else if (axis == 1)
        {
            drag = angular.Y;
        }
        else if (axis == 2)
        {
            drag = angular.Z;
        }
    }

    private void recalculate_formation_speed()
    {
        float speed = NO_FORMATION_SPEED;
        foreach (var follower in formationFollowers)
        {
            if (follower.get() != null)
            {
                speed = global::System.Math.Min(speed, follower.get().get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Normal));
            }
        }
        formationSpeed = speed;
    }

    public FORMATION_RTYPE add_formation_follower(IObjRW? follower)
    {
        if (formationLeader.get() == null || formationLeader.get().get_id() != id)
        {
            return (FORMATION_RTYPE)(-2);
        }
        bool present = false;
        Watcher<IObjRW>? slot = follower != null ? follower_slot(formationFollowers, follower, ref present) : null;
        if (slot == null)
        {
            formationFollowers.push_back(new Watcher<IObjRW>(follower));
        }
        else if (!present)
        {
            slot.CopyFrom(follower);
        }
        recalculate_formation_speed();
        return (FORMATION_RTYPE)0;
    }

    public FORMATION_RTYPE remove_formation_follower(IObjRW? follower)
    {
        FORMATION_RTYPE result = remove_follower(formationFollowers, follower);
        if ((int)result == 0)
        {
            recalculate_formation_speed();
        }
        return result;
    }

    public int get_formation_follower_count()
    {
        int count = 0;
        foreach (var follower in formationFollowers)
        {
            if (follower.get() != null)
            {
                count++;
            }
        }
        return count;
    }

    public int get_formation_followers(global::System.Span<IObjRW?> @out, uint room)
    {
        uint count = 0;
        foreach (var follower in formationFollowers)
        {
            if (follower.get() != null)
            {
                if (count < room)
                {
                    @out[(int)count] = follower.get();
                }
                count++;
            }
        }
        return (int)count;
    }

    public bool leaving_system_update(ref uint object_id)
    {
        bool found = false;
        foreach (var follower in formationFollowers)
        {
            if (follower.get() != null && follower.get().get_id() == object_id)
            {
                found = true;
                follower.CopyFrom((IObjRW?)null);
            }
        }
        foreach (var follower in followers)
        {
            if (follower.get() != null && follower.get().get_id() == object_id)
            {
                follower.CopyFrom((IObjRW?)null);
                found = true;
            }
        }
        foreach (var enemy in targetedBy)
        {
            if (enemy.get() != null && enemy.get().id == object_id)
            {
                enemy.CopyFrom((CShip?)null);
                found = true;
            }
        }
        return found;
    }

    public bool check_formation_follower_status(float range)
    {
        ref readonly Transform transform_ref = ref get_transform();
        foreach (var follower in formationFollowers)
        {
            if (follower.get() == null)
            {
                continue;
            }
            Vector offset = default;
            offset = default;
            follower.get().get_formation_offset(ref offset);
            Vector place = transform_ref * offset;
            float distance_sq = (follower.get().get_position() - place).MagnitudeSquared();
            if (fast_inv_sqrt(distance_sq) * distance_sq > range)
            {
                return false;
            }
        }
        return true;
    }

    public FORMATION_RTYPE add_follow_follower(IObjRW? follower)
    {
        if (follower.get_id() == id)
        {
            return (FORMATION_RTYPE)(-1);
        }
        bool present = false;
        Watcher<IObjRW>? slot = follower_slot(followers, follower, ref present);
        if (slot == null)
        {
            followers.push_back(new Watcher<IObjRW>(follower));
        }
        else if (!present)
        {
            slot.CopyFrom(follower);
        }
        return (FORMATION_RTYPE)0;
    }

    public FORMATION_RTYPE remove_follow_follower(IObjRW? follower)
    {
        return remove_follower(followers, follower);
    }

    public void set_follow_leader(IObjRW? leader)
    {
        followLeader.set(leader);
    }

    public void set_follow_offset(in Vector offset)
    {
        followOffset = offset;
    }

    public IObjRW? get_follow_leader()
    {
        return followLeader.get();
    }

    public ref readonly Vector get_follow_offset()
    {
        return ref followOffset;
    }

    public bool generate_follow_offset(IObjInspect? leader, ref Transform offset)
    {
        if (leader == null)
        {
            return false;
        }
        int index = 1;
        foreach (var follower in followers)
        {
            if (follower.get() != null && follower.get().get_id() == leader.get_id())
            {
                float rank = (float)((index - 1) / 4 + 1);
                Vector place = new Vector(50.0f * rank, 0.0f * rank, rank * 20.0f);
                Matrix3 turn = default;
                turn.SetZRotation((float)((index - 1) % 4 * MathConstants.Pi * 0.5));
                offset.Translation = turn * place;
                Vector center = default;
                get_physical_radius_r(ref center);
                Matrix3 orientation = get_orientation();
                offset.Translation = orientation * offset.Translation + center;
                offset.Orientation = orientation;
                return true;
            }
            index++;
        }
        return false;
    }

    public int get_status(ref string arg0, int arg1)
    {
        return 0;
    }
}

internal static partial class CShip_cpp
{
    internal const float MAX_MOTION_TIME = 1000.0f;
    internal const float JUMP_IN_SPEED = 1500.0f;
    internal const uint LAUNCH_DIRECTIVE_TYPES = 2097408;
    internal const uint UNTARGETABLE_TYPE = 536870912;
    internal const uint TARGETING_SHIP_TYPES = 196608;
    internal const uint ATMOSPHERE_OBJECT_TYPES = 65023;
    internal const float ATMOSPHERE_SEARCH_RADIUS = 14000.0f;
    internal const uint LAUNCH_EXCLUSION_RING = 7;
    internal const uint LAUNCH_EXCLUSION_DIRECTIVE = 6;
    internal const int LAUNCH_BEHAVIOR = 8;
    internal const int TRADELANE_EVENT = 4;
    internal const float NO_FORMATION_SPEED = 1.0e8f;

    internal static CShip? ship_of(IObjRW? @object)
    {
        return CShip.cast(@object.cobject());
    }

    internal static CObject? cobject_of(IObjRW? @object)
    {
        return @object.cobject();
    }

    internal static CEScanner? scanner_of(CEquipManager equipment)
    {
        return (CEScanner?)equipment.FindFirst(CEquip.SCANNER_TYPE);
    }

    internal static int capacity_remaining(CEquipManager equipment, int limit, Archetype.AClassType type)
    {
        if (limit == -1)
        {
            return limit;
        }
        CEquipTraverser traverser = new CEquipTraverser((int)CEquip.CARGO_TYPE);
        CEquip? equip;
        while ((equip = equipment.Traverse(traverser)) != null)
        {
            if (equip.EquipArch().get_class_type() == type)
            {
                int count = (int)((CECargo)equip).GetCount();
                return count <= limit ? limit - count : 0;
            }
        }
        return limit;
    }

    internal static Watcher<IObjRW>? follower_slot(StdVector<Watcher<IObjRW>> watchers, IObjRW? follower, ref bool present)
    {
        present = false;
        foreach (var watcher in watchers)
        {
            if (watcher.get() == null)
            {
                return watcher;
            }
            if (watcher.get().get_id() == follower.get_id())
            {
                present = true;
                return watcher;
            }
        }
        return null;
    }

    internal static FORMATION_RTYPE remove_follower(StdVector<Watcher<IObjRW>> watchers, IObjRW? follower)
    {
        if (follower != null)
        {
            foreach (var watcher in watchers)
            {
                if (watcher.get() != null && watcher.get().get_id() == follower.get_id())
                {
                    watcher.CopyFrom((IObjRW?)null);
                    return (FORMATION_RTYPE)0;
                }
            }
        }
        return (FORMATION_RTYPE)(-3);
    }
}
