using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.Ship_cpp;

public partial class Ship
{
    public Ship()
    {
        jumpGate = 0;
        jumpTimer = 0.0f;
        requestPending = false;
        requestCallback = null;
        jettisonTimer = 0.0f;
        openBays = 0;
        launchInvulnerable = false;
        pendingZoneDamage = 0.0f;
        zoneTime = 0.0f;
    }

    protected override void Destruct()
    {
        RemoveJumpedShip(this);
        base.kill();
        base.Destruct();
    }

    public override void instantiate_cobject(Archetype.Root? archetype)
    {
        CBase_state.cobj = CObject.Alloc(CObject.Class.CSHIP_OBJECT);
        archetype.create_instance(CBase_state.cobj);
        EngineHost.Engine.UpdateInstance(CBase_state.cobj.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        CBase_state.cobj.open(archetype);
    }

    public override void set_cobject(uint id)
    {
        CBase_state.cobj = CObject.Find(id, CObject.Class.CSHIP_OBJECT);
    }

    public void init_equip_ids(SubObjectID.EquipIdMaker maker)
    {
        init_equipment();
        equipIdMaker.CopyFrom(maker);
    }

    public void set_launch_invulnerable()
    {
        if (launchInvulnerable)
        {
            return;
        }
        launchInvulnerable = true;

        Invulnerability invulnerability = default;
        invulnerability.id = INVULNERABLE_LAUNCH;
        invulnerability.invulnerable = true;
        invulnerability.playerProof = true;
        invulnerability.maxHitPtsLoss = 0.0f;
        set_invulnerability(invulnerability);
    }

    public void update_zone_damage(float delta)
    {
        if (is_invulnerable())
        {
            return;
        }

        CShip? ship = cship();
        if (ship.currentDamageZone != null)
        {
            float damage = ship.currentDamageZone.get_damage();
            if (damage > 0.0f)
            {
                pendingZoneDamage += damage * ship.zoneDamageScale * delta;
            }
        }

        zoneTime += delta;
        if (pendingZoneDamage != 0.0f && zoneTime > ZONE_DAMAGE_DELAY)
        {
            float fraction = pendingZoneDamage / ship.get_total_max_hit_pts();
            if (fraction > ZONE_DAMAGE_MINIMUM)
            {
                DamageList damage = new();
                damage.set_cause(DC_SUICIDE);
                damage_relative(fraction, damage);
                apply_damage_list(damage);
                pendingZoneDamage = 0.0f;
            }
        }
    }

    public void damage_relative(float fraction, DamageList damage)
    {
        CShip? ship = cship();
        if (fraction > 1.0f)
        {
            damage_hull(ceqobj().get_hit_pts(), damage);
            damage.set_destroyed(true);
            return;
        }

        damage_hull(ship.get_max_hit_pts() * fraction, damage);

        if (!damage.is_destroyed())
        {
            CEquipTraverser traverser = new((EquipType.ATTACHED & ~EquipType.SHIELD));
            for (CEquip? equip = ship.equipManager.Traverse(traverser); equip != null; equip = ship.equipManager.Traverse(traverser))
            {
                damage_equipment(equip, equip.GetMaxHitPoints() * fraction, damage);
            }
        }

        if (!damage.is_destroyed())
        {
            CArchGrpTraverser traverser = new();
            for (CArchGroup? group = ship.archGroupManager.Traverse(traverser); group != null;
                group = ship.archGroupManager.Traverse(traverser))
            {
                damage_collision_group(group, group.GetMaxHitPoints() * fraction, damage);
            }
        }
    }

    public override bool update(float delta)
    {
        if (!base.update(delta))
        {
            return false;
        }

        if (jumpGate == 0)
        {
            if (csimple().GetOwnerPlayer() == 0)
            {
                CBase_state.cobj.update(delta, UpdateFlags.NO_SCANNER);
            }
            else if (!SinglePlayer())
            {
                CBase_state.cobj.update(delta, UpdateFlags.DUMB);
            }

            update_jettison(delta);
            update_zone_damage(delta);
            return true;
        }

        if (SinglePlayer())
        {
            if (cship().launchClear)
            {
                AddJumpedShip(this);
                jumpGate = 0;
            }
        }
        else if (!cship().player)
        {
            jumpTimer -= delta;
            if (jumpTimer <= 0.0f)
            {
                CBase_state.cobj.enable_collisions_r(true);
                AddJumpedShip(this);
                jumpTimer = 0.0f;
                jumpGate = 0;
            }
        }
        return true;
    }

    public void update_jettison(float delta)
    {
        if (jettisoned.Count == 0)
        {
            if (jettisonTimer != 0.0f)
            {
                jettisonTimer -= delta;
                if (jettisonTimer <= 0.0f)
                {
                    for (; openBays > 0; openBays--)
                    {
                        cship().close_bay();
                    }
                    jettisonTimer = 0.0f;
                }
            }
            return;
        }

        if (jettisonTimer != 0.0f)
        {
            jettisonTimer -= delta;
            if (jettisonTimer <= 0.0f)
            {
                jettisonTimer = 0.0f;
            }
        }

        if (jettisonTimer != 0.0f || (int)cship().bayState != 2)
        {
            return;
        }

        EquipDesc item = jettisoned[0];

        LootLaunch loot = new();
        loot.id = CFLIDMaker.GetInstance().AllocateObjectID();
        loot.contents = Archetype.GetEquipment(item.get_arch_id());
        loot.contentsHitPts = item.get_status() * loot.contents.hitPoints;
        loot.crate = loot.contents.get_loot_appearance();
        if (loot.crate.get_id() != loot.contents.get_id())
        {
            loot.hitPts = loot.crate.hitPoints;
        }
        else
        {
            loot.hitPts = loot.contentsHitPts;
        }

        int count = item.get_count();
        loot.units = (uint)count;
        get_jettison_launch(ref loot.position, ref loot.orientation, ref loot.velocity);

        Vector spinI = loot.orientation.GetI() * (float)(Globals.RandomFraction() * 0.8 - 0.4);
        loot.angularVelocity = loot.orientation.GetK() * (float)(Globals.RandomFraction() * 0.8 - 0.4) + spinI;

        starSystem.create_loot(get_id(), LOOT_JETTISONED, [loot], 1);
        item.set_count((int)((uint)count - loot.units));
        if (item.get_count() == 0)
        {
            openBays++;
            jettisoned.RemoveAt(0);
        }
        jettisonTimer = CShip.JETTISON_CLEARANCE_TIME;
    }

    public void get_jettison_launch(ref Vector position, ref Matrix3 orientation, ref Vector velocity)
    {
        Archetype.Ship? archetype = (Archetype.Ship?)CBase_state.cobj.archetype;
        int surface = 0;
        int external = 0;
        if (FindHardpoint(get_index(), archetype.hpBaySurface, ref surface) && FindHardpoint(get_index(), archetype.hpBayExternal, ref external))
        {
            HardpointPosition(surface, archetype.hpBaySurface, ref position, ref orientation);
            Vector outside = default;
            HardpointPosition(external, archetype.hpBayExternal, ref outside);
            velocity = outside - position;
        }
        else
        {
            position = CBase_state.cobj.get_position();
            orientation = CBase_state.cobj.get_orientation();
            velocity = -orientation.GetJ();
        }

        velocity.Resize((float)((Globals.RandomFraction() * 0.5 + 0.75) * JETTISONED_CARGO_VELOCITY));
        velocity = velocity + get_velocity();
    }

    public override void apply_damage_list(DamageList damage)
    {
        if (damage.get_cause() == DC_CRUISE_DISRUPTOR && csimple().GetOwnerPlayer() == 0)
        {
            toggle_cruise(false, true, 0);
        }

        base.apply_damage_list(damage);
    }

    public override void connect(StarSystem? system, PhySys.CreateParms? parms)
    {
        base.connect(system, parms);
        jumpGate = 0;
    }

    public override bool light_fuse(uint inflictor, in ID_String fuse, ushort sub_obj, float fuse_t, float lifetime)
    {
        bool lit = base.light_fuse(inflictor, fuse, sub_obj, fuse_t, lifetime);
        if (lit && fuse.id == DEATH_COMM_FUSE.id)
        {
            CShip? ship = cship();
            TellFollowers(ship.formationFollowers, get_id());
            TellFollowers(ship.followers, get_id());
        }
        return lit;
    }

    public ushort allocate_equip_id()
    {
        if (csimple().GetOwnerPlayer() == 0)
        {
            return equipIdMaker.CreateEquipID();
        }

        SERVER_ERROR("Server/Space/Ship.cpp", 360, "Ship::allocate_equip_id (): Player tried to allocate id!");
        return SUBOBJ_ID_NONE;
    }

    public override void get_loot(EquipDescVector loot)
    {
        base.get_loot(loot);
        foreach (EquipDesc item in jettisoned)
        {
            loot.equip.Add(item.Clone());
        }
    }

    public void request_response(uint type, uint response, uint param)
    {
        if (requestCallback != null)
        {
            if (!requestCallback.response(type, response, param))
            {
                requestCallback = null;
                requestPending = false;
            }
            return;
        }

        uint client = csimple().GetOwnerPlayer();
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_REQUEST_RETURNED(client, get_id(), type, (int)response, (int)param);
        requestPending = type == REQUEST_DOCK && response == 3;
    }

    public override void set_throttle(float throttle)
    {
        cship().set_throttle(throttle);
    }

    public override void set_axis_throttle(in Vector throttle)
    {
        cship().steering.SetAxisThrottle(throttle);
    }

    public override void set_nudge_vec(in Vector nudge)
    {
        cship().set_nudge_vec(nudge);
    }

    public override void set_strafe_dir(StrafeDir direction)
    {
        if (cship().get_strafe_dir() != direction)
        {
            CEquipTraverser tr = new(EquipType.ENGINE);
            CEEngine? engine;
            while ((engine = CEEngine.cast(cship().equipManager.Traverse(tr))) != null)
            {
                if (!engine.IsActive())
                {
                    toggle_item(engine.GetID(), true, 0);
                }
            }
            cship().set_strafe_dir(direction);
        }
    }

    public override void instant_dock(uint @base)
    {
        if (launchInvulnerable)
        {
            launchInvulnerable = false;

            Invulnerability invulnerability = default;
            invulnerability.id = INVULNERABLE_LAUNCH;
            invulnerability.invulnerable = false;
            invulnerability.playerProof = false;
            invulnerability.maxHitPtsLoss = 1.0f;
            set_invulnerability(invulnerability);

            ShipEventMessage message = new();
            message.param = @base;
            message.ship = get_id();
            SendControllerMessage((int)CONTROLLER_MSG_LAUNCH_COMPLETE, message);
        }
    }

    public override void send_message(uint message)
    {
        ShipEventMessage @event = new();
        @event.param = message;
        @event.ship = get_id();
        SendControllerMessage((int)CONTROLLER_MSG_JUMP_IN_COMPLETE, @event);

        Invulnerability invulnerability = default;
        invulnerability.id = INVULNERABLE_DOCKING;
        invulnerability.invulnerable = false;
        invulnerability.playerProof = false;
        invulnerability.maxHitPtsLoss = 1.0f;
        set_invulnerability(invulnerability);
    }

    public override void jettison_cargo(ushort id, uint count, uint client)
    {
        if (starSystem == null || is_dead())
        {
            return;
        }

        CECargo? cargo = CECargo.cast(cship().equipManager.FindByID(id));
        if (cargo == null)
        {
            return;
        }

        uint units = count < cargo.GetCount() ? count : cargo.GetCount();

        JettisonMessage message = new();
        message.ship = get_id();
        message.good = Arch2Good(cargo.EquipArch().get_id());
        message.count = units;
        SendControllerMessage((int)CONTROLLER_MSG_JETTISON, message);

        CECargoPod? container = cargo.GetContainer();
        if (container != null)
        {
            DamageList damage = new();
            damage.set_cause(DC_TRACTOR);
            damage.set_inflictor_id(get_id());
            damage.set_inflictor_owner_player(csimple().GetOwnerPlayer());
            destroy_equipment(container, DamageEntry.SubObjFate.SOF_LOOT, damage);
            apply_damage_list(damage);
            return;
        }

        EquipDesc item = new();
        if (!cargo.GetEquipDesc(item))
        {
            return;
        }
        item.set_count((int)units);
        jettisoned.Add(item);
        cship().open_bay();
        if (!SinglePlayer())
        {
            cargo.RemoveFromStack(units);
        }
        starSystem.jettison_cargo(this, id, units);
    }

    public override void set_target(IObjRW? target, ushort sub_obj, int client)
    {
        if (starSystem == null || is_dead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!SinglePlayer() || client == 0)
        {
            CShip? ship = cship();
            if (ship.get_target() != target || ship.get_sub_target() != sub_obj)
            {
                changed = true;
                ship.set_target(target);
                ship.set_sub_target(sub_obj);
            }
        }

        if (client != 0 || changed)
        {
            starSystem.set_gun_target(get_id(), SUBOBJ_ID_NONE, target, sub_obj, client);
        }
    }

    public override void toggle_cruise(bool on, bool disrupted, int client)
    {
        if (starSystem == null || is_dead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!SinglePlayer() || client == 0)
        {
            CEquipTraverser tr = new(EquipType.ENGINE);
            CEEngine? engine;
            while ((engine = CEEngine.cast(cship().equipManager.Traverse(tr))) != null)
            {
                if (engine.IsCruiseEngaged() == on)
                {
                    continue;
                }

                changed = true;
                if (on && client == 0)
                {
                    toggle_thrusters(false, 0);
                }
                engine.EngageCruise(on, disrupted);
            }
        }

        if (client != 0 || changed)
        {
            starSystem.toggle_cruise(get_id(), on, disrupted, client);
        }
    }

    public override void toggle_thrusters(bool on, int client)
    {
        if (starSystem == null || is_dead())
        {
            return;
        }

        if (client == -1)
        {
            client = 0;
        }

        bool changed = false;
        if (!SinglePlayer() || client == 0)
        {
            bool cruise = false;
            CEquipTraverser tr = new(EquipType.ENGINE);
            CEEngine? engine;
            while ((engine = CEEngine.cast(cship().equipManager.Traverse(tr))) != null)
            {
                cruise = cruise || engine.IsCruiseEngaged();
            }
            if (!(client == 0 && on && cruise))
            {
                if (client == 0 && on)
                {
                    tr = new CEquipTraverser(EquipType.ENGINE);
                    CEquip? engine1;
                    while ((engine1 = cship().equipManager.Traverse(tr)) != null)
                    {
                        if (!engine1.IsActive())
                        {
                            toggle_item(engine1.GetID(), true, 0);
                        }
                    }
                }

                CEquipTraverser traverser = new(EquipType.THRUSTER);
                CEquip? thruster;
                while ((thruster = cship().equipManager.Traverse(traverser)) != null)
                {
                    if (thruster.IsActive() != on)
                    {
                        changed = true;
                        thruster.Activate(on);
                    }
                }
            }
        }

        if (client != 0 || changed)
        {
            starSystem.toggle_thrusters(get_id(), on, client);
        }
    }

    public override void request_event(uint type, uint target, uint param, bool noTimeout, IObjAffect.RequestCB? callback)
    {
        if (requestPending)
        {
            return;
        }

        requestCallback = callback;
        requestPending = true;
        switch (type)
        {
            case REQUEST_DOCK:
            {
                DockRequestMessage message = new();
                message.ship = get_id();
                message.target = target;
                message.system = starSystem.get_id();
                message.noTimeout = noTimeout;
                SendControllerMessage((int)CONTROLLER_MSG_DOCK_REQUEST, message);
            }
                break;

            case REQUEST_FORMATION:
            {
                ShipRequestMessage message = new();
                message.ship = get_id();
                message.target = target;
                message.system = starSystem.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_FORMATION_REQUEST, message);
            }
                break;

            case REQUEST_LANE:
            {
                LaneRequestMessage message = new();
                message.ship = get_id();
                message.target = target;
                message.param = param;
                message.system = starSystem.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_LANE_REQUEST, message);
            }
                break;

            default:
                requestPending = false;
                break;
        }
    }

    public override void request_cancel(uint type, uint target, uint param)
    {
        requestCallback = null;
        requestPending = false;

        ShipRequestMessage message = new();
        message.ship = get_id();
        message.target = target;
        switch (type)
        {
            case REQUEST_DOCK:
                message.system = param;
                SendControllerMessage((int)CONTROLLER_MSG_DOCK_CANCEL, message);
                break;

            case REQUEST_FORMATION:
                message.system = starSystem.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_FORMATION_CANCEL, message);
                break;

            case REQUEST_LANE:
                message.system = starSystem.get_id();
                SendControllerMessage((int)CONTROLLER_MSG_LANE_CANCEL, message);
                break;
        }

        Invulnerability invulnerability = default;
        invulnerability.id = INVULNERABLE_DOCKING;
        invulnerability.invulnerable = false;
        invulnerability.playerProof = false;
        invulnerability.maxHitPtsLoss = 1.0f;
        set_invulnerability(invulnerability);
    }

    public override void stop_tradelane()
    {
        cship().stop_tradelane();
        CShip? ship = cship();
        uint exitRing = ship.get_tradelane_exit_ring();
        uint entranceRing = ship.get_tradelane_entrance_ring();
        uint id = get_id();
        starSystem.stop_tradelane(id, entranceRing, exitRing);
    }

    public override int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant)
    {
        if (cship().go_tradelane(entrance, exit, this, instant) != 0)
        {
            return -5;
        }
        starSystem.go_tradelane(get_id(), entrance.get_id(), exit != null ? exit.get_id() : 0, instant);
        return 0;
    }

    public override void set_formation_offset(in Vector offset)
    {
        cship().formationOffset = offset;

        uint client = csimple().GetOwnerPlayer();
        if (client != 0)
        {
            IObjRW? leader = null;
            get_formation_leader(ref leader);
            Vector sent = offset;
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_FORMATION_UPDATE(client, leader != null ? leader.get_id() : 0, ref sent);
        }
    }

    public override void set_formation_leader(IObjRW? leader)
    {
        cship().formationLeader.CopyFrom(leader);

        uint client = csimple().GetOwnerPlayer();
        if (client != 0)
        {
            Vector offset = default;
            get_formation_offset(ref offset);
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_FORMATION_UPDATE(client, leader != null ? leader.get_id() : 0, ref offset);
        }
    }

    public override void add_formation_follower(IObjRW? follower)
    {
        cship().add_formation_follower(follower);
    }

    public override void remove_formation_follower(IObjRW? follower)
    {
        cship().remove_formation_follower(follower);
    }

    public override int get_formation_follower_count()
    {
        return cship().get_formation_follower_count();
    }

    public override void set_follow_offset(in Vector offset)
    {
        cship().set_follow_offset(offset);
    }

    public override void set_follow_leader(IObjRW? leader)
    {
        cship().set_follow_leader(leader);
    }

    public override void add_follow_follower(IObjRW? follower)
    {
        cship().add_follow_follower(follower);
    }

    public override void remove_follow_follower(IObjRW? follower)
    {
        cship().remove_follow_follower(follower);
    }
}

internal static partial class Ship_cpp
{
    internal const float ZONE_DAMAGE_DELAY = 1.0f;
    internal const float ZONE_DAMAGE_MINIMUM = 0.01f;

    internal static void TellFollowers(List<Watcher<IObjRW>> followers, uint leader)
    {
        foreach (Watcher<IObjRW> watcher in followers)
        {
            IObjRW? follower = watcher.get();
            if (follower == null || follower.is_player())
            {
                continue;
            }

            IBehaviorManager? behavior = CObjectCast<CShip>(follower.cobject()).get_behavior_interface();
            if (behavior != null)
            {
                BehaviorEvent message = new();
                message.type = BEHAVIOR_MSG_DYING;
                message.data = leader;
                behavior.receive(message);
            }
        }
    }
}
