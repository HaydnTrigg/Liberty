
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PilotState_cpp;

public partial class SystemManager
{
    public void set_maneuvers_enabled(bool enabled)
    {
        ((PilotState)this).maneuvers.enabled = enabled;
    }

    public TargetManager get_target_manager()
    {
        return ((PilotState)this).targets;
    }
}

public partial class PilotState
{
    public PilotState()
    {
        ship.set(null);
        manager = null;
        db = null;
        tougher = false;
    }

    public bool init(IObjRW? obj, IBehaviorManager? m)
    {
        ship.set(obj);
        manager = m;
        id = ship.get().get_id();
        surroundings.init(this);
        if (ship.get() != null)
        {
            info.set(ship.get(), ship.get());
        }
        thrust.init(this);
        maneuvers.init(this);
        formation.init(this);
        targets.init(this);
        tractor.init(this);
        repair.init(this);
        countermeasures.init(this);
        return true;
    }

    public void update(float dt)
    {
        if (ship.get() != null)
        {
            info.set(ship.get(), ship.get());
        }
        surroundings.invalidate();
        targets.update(dt);
        maneuvers.update(dt);
        countermeasures.update(dt);
        thrust.update();
        surroundings.update(dt);
        tractor.update(dt);
        repair.update(dt);
        formation.update(dt);

        if (tougher && !info.is_player() && personality.formation.leader_makes_me_tougher && formation.get_leader() == null)
        {
            tougher = false;
            personality.formation.leader_makes_me_tougher = false;
            update_personality();
        }
    }

    public void set_db(IObjDB? d)
    {
        db = d;
        surroundings.set_db(d);
        targets.set_db(d);
    }

    public void update_personality()
    {
        maneuvers.set_personality();
        surroundings.set_personality();
        repair.set_personality();
        formation.update_personality();
    }

    public void object_destroyed(uint @object)
    {
        formation.object_destroyed(@object);
    }
}

public partial struct DamageTrigger
{
    public bool update(float dt, float damage)
    {
        if (damage > 0.0f && damage > threshold)
        {
            active = true;
        }
        if (active)
        {
            elapsed += dt;
            if (elapsed <= duration)
            {
                return true;
            }
            elapsed = 0.0f;
            active = false;
        }
        return false;
    }
}

public partial class ShipInfo
{
    public void get_attitude(ref float mine, ref float theirs)
    {
        if (!attitude_valid)
        {
            attitude = 0.0f;
            their_attitude = 0.0f;
            if (observer == null || ship == null || observer.get_attitude_towards_symmetrical(ref attitude, ship, ref their_attitude) != 0)
            {
                attitude = 0.0f;
                their_attitude = 0.0f;
            }
            attitude_valid = true;
        }
        mine = attitude;
        theirs = their_attitude;
    }
}

public partial class Surroundings
{
    public Surroundings()
    {
        scanlist_held = false;
        state = null;
        db = null;
        damage = 0.0f;
        max_hit_points = 0.0f;
        damage_fade = 0.5f;
        missile_time = float.MaxValue;
    }

    public bool init(PilotState? s)
    {
        if (s == null || s.ship.get() == null)
        {
            return false;
        }
        state = s;
        if (state.ship.get().find_equipment(new global::System.Span<ushort>(ref scanner), 1, 0x80000) != 0)
        {
            return false;
        }

        float hit_pts = 0.0f;
        float max_hit_pts = 0.0f;
        state.ship.get().get_status(ref hit_pts, ref max_hit_pts);
        float max_shield = 0.0f;
        bool up = false;
        state.ship.get().get_shield_status(ref hit_pts, ref max_shield, ref up);
        ships_valid = false;
        scanlist_held = false;
        max_hit_points = max_shield + max_hit_pts;
        return true;
    }

    public void set_db(IObjDB? d)
    {
        db = d;
        if (state.ship.get() != null && d != null)
        {
            invalidate();
        }
    }

    public void update_missiles(float arg0)
    {
        missile.set(null);
        bool found = false;
        float best = float.MaxValue;
        Vector velocity = default;

        StdList<Watcher<IObjRW>>.Iterator it = missiles.begin();
        while (it != missiles.end())
        {
            IObjRW? m = it.Value.get();
            if (m == null)
            {
                it = missiles.erase(it);
                continue;
            }
            Vector to = state.info.get_center() - m.get_position();
            if (Vector.Dot(to, m.get_velocity()) > 0.0f)
            {
                float distance = to.Magnitude();
                if (distance < state.personality.missile_reaction.evade_missile_distance && distance < best)
                {
                    best = distance;
                    velocity = m.get_velocity();
                    missile.set(m);
                    found = true;
                }
            }
            ++it;
        }

        if (found)
        {
            Vector own_dir = normalized(state.info.get_velocity());
            Vector missile_dir = normalized(velocity);
            float cosine = TurnHelper.clamped_dot(own_dir, missile_dir);
            float time = best / (velocity.Magnitude() - state.info.get_velocity().Magnitude() * cosine);
            if (time < missile_time && time > 0.0f)
            {
                missile_time = time;
            }
        }
        else
        {
            missile_time = float.MaxValue;
        }
    }

    public void update(float dt)
    {
        update_missiles(dt);
        evade_break.update(dt, damage);
        evade_dodge_more.update(dt, damage);
        brake_reverse.update(dt, damage);
        engine_kill_face.update(dt, damage);
        afterburner.update(dt, damage);
        roll.update(dt, damage);
        fire_guns.update(dt, damage);
        drop_mines.update(dt, damage);
        fire_missiles.update(dt, damage);
        break_formation.update(dt, damage);
        break_apart_formation.update(dt, damage);
        if (damage > 0.0f)
        {
            damage -= damage_fade * max_hit_points * dt;
            if (damage < 0.0f)
            {
                damage = 0.0f;
            }
        }
    }

    public bool set_personality()
    {
        if (state != null)
        {
            Pub.AI.Personality p = state.personality;
            evade_break.set(p.damage_reaction.evade_break_damage_trigger_percent * max_hit_points, 1.0f);
            evade_dodge_more.set(p.damage_reaction.evade_dodge_more_damage_trigger_percent * max_hit_points, 1.0f);
            brake_reverse.set(p.damage_reaction.brake_reverse_damage_trigger_percent * max_hit_points, 1.0f);
            engine_kill_face.set(p.damage_reaction.engine_kill_face_damage_trigger_percent * max_hit_points,
                p.damage_reaction.engine_kill_face_damage_trigger_time);
            afterburner.set(p.damage_reaction.afterburner_damage_trigger_percent * max_hit_points,
                p.damage_reaction.afterburner_damage_trigger_time);
            roll.set(p.damage_reaction.roll_damage_trigger_percent * max_hit_points, p.damage_reaction.roll_damage_trigger_time);
            fire_guns.set(p.damage_reaction.fire_guns_damage_trigger_percent * max_hit_points,
                p.damage_reaction.fire_guns_damage_trigger_time);
            drop_mines.set(p.damage_reaction.drop_mines_damage_trigger_percent * max_hit_points,
                p.damage_reaction.drop_mines_damage_trigger_time);
            fire_missiles.set(p.damage_reaction.fire_missiles_damage_trigger_percent * max_hit_points,
                p.damage_reaction.fire_missiles_damage_trigger_time);
            break_formation.set(p.formation.break_formation_damage_trigger_percent * max_hit_points,
                p.formation.break_formation_damage_trigger_time);
            break_apart_formation.set(p.formation.break_apart_formation_damage_trigger_percent * max_hit_points,
                p.formation.break_apart_formation_damage_trigger_time);
        }
        return true;
    }

    public IObjRW? get_dock_parent(IObjRW? obj)
    {
        if (obj == null || (TurnHelper.get_dock_flags(obj) & 3) == 0)
        {
            return null;
        }

        uint @base = 0;
        obj.get_base(ref @base);
        IObjDB.Iterator it = new IObjDB.Iterator();
        it.list = null;
        it.node = null;
        it.types = 0x20;
        for (IObjRW? parent = db.traverse(it); parent != null; parent = db.traverse(it))
        {
            uint target = 0;
            parent.get_dock_target(ref target);
            if (target == @base)
            {
                return parent;
            }
        }
        return null;
    }

    public IObjRW? find(uint @object)
    {
        if (@object != 0 && db != null)
        {
            IObjRW? obj = db.find_object(@object);
            if (obj != null && obj.get_id() == @object)
            {
                return obj;
            }
        }
        return null;
    }

    public bool get_scanlist(ref ScanList? list, uint types)
    {
        if (state.ship.get() == null)
        {
            return false;
        }
        EquipStatus status = new EquipStatus();
        state.ship.get().get_equipment_status(status, scanner);
        if (status.destroyed)
        {
            return false;
        }
        return state.ship.get().get_scanlist(ref list, types, scanlist_held) == 0;
    }

    public StdVector<ShipInfo> get_ships()
    {
        if (!scanlist_held)
        {
            ships.clear();
        }
        if (!ships_valid || !scanlist_held)
        {
            ships_valid = true;
            ScanList? list = null;
            if (get_scanlist(ref list, SCAN_TYPES))
            {
                ships.reserve(list.count);
                for (int i = 0; i < list.count; i++)
                {
                    if (list.list[i].get() is IObjRW obj)
                    {
                        ShipInfo info = new ShipInfo(state.ship.get(), obj);
                        if ((info.get_type() & SCAN_TYPES) != 0)
                        {
                            ships.push_back(info);
                        }
                    }
                }
            }
        }
        return ships;
    }

    public void invalidate()
    {
        ships_valid = false;
        ships.clear();
    }

    public float get_closest_trailing_ship()
    {
        float closest = float.MaxValue;
        foreach (ShipInfo other in state.surroundings.get_ships())
        {
            if ((other.get_type() & 0x7F0000) == 0 || other.is_player())
            {
                continue;
            }
            IObjRW? target = other.get_target();
            if (target != null && target.get_id() == state.info.get_id() && TurnHelper.is_closing(other, state.info, 0.0f) &&
                other.get_my_attitude() <= TRAILING_ATTITUDE)
            {
                Vector own_center = state.info.get_center();
                Vector other_center = other.get_center();
                float length = fast_length(other_center - own_center);
                closest = length < closest ? length : closest;
            }
        }
        return closest;
    }

    public IObjRW? find_obstacle(uint ignore, uint types)
    {
        float speed = state.info.get_speed();
        if (speed < 5.0f)
        {
            return null;
        }

        IObjRW? obstacle = null;
        float closest = 1.0e12f;
        ref readonly Transform xform = ref state.info.get_transform();
        ref readonly Vector position = ref xform.Translation;
        float radius = state.info.get_radius();
        Vector forward = TurnHelper.get_heading(state.ship.get());
        if (TurnHelper.get_speed(state.ship.get(), 1.0f, (int)IObject.ThrustEquipType.ThrustEquipType_Nudge) * 0.5f <= 1.0f)
        {
            return null;
        }

        float time = TurnHelper.get_acceleration_distance(state.ship.get(), 0.0f, (int)IObject.ThrustEquipType.ThrustEquipType_Nudge) / speed + 6.0f;
        float range = time * speed;
        float range_squared = range * range;

        BoxExtents box = default;
        Vector lo = default, hi = default;
        if (state.ship.get().get_archetype_extents(ref lo, ref hi) == 0)
        {
            box.x0 = lo.X * 1.5f;
            box.y0 = lo.Y * 1.5f;
            box.z0 = lo.Z * 1.5f;
            box.x1 = hi.X * 1.5f;
            box.y1 = hi.Y * 1.5f;
            box.z1 = hi.Z * 1.5f;
        }

        IObjRW? leader = null;
        state.ship.get().get_formation_leader(ref leader);
        ScanList? list = null;
        get_scanlist(ref list, OBSTACLE_TYPES);
        if (list == null)
        {
            return null;
        }

        for (int i = 0; i < list.count; i++)
        {
            if (list.list[i].get() == null)
            {
                continue;
            }

            ShipInfo other = new ShipInfo(state.ship.get(), list.list[i].get());
            if ((other.get_type() & types) == 0)
            {
                continue;
            }
            Vector to = other.get_center() - position;
            if (Vector.Dot(to, forward) < 0.0f || to.MagnitudeSquared() > range_squared || other.get_id() == ignore ||
                other.get_id() == state.info.get_id())
            {
                continue;
            }
            if ((other.get_type() & OBSTACLE_TYPES) == 0 || other.get_radius() > 1000.0f)
            {
                continue;
            }

            float t = time;
            bool boxes = (other.get_type() & 0x20000000) != 0;
            IObjRW? other_leader = null;
            other.get_ship().get_formation_leader(ref other_leader);
            if (other_leader != null && leader != null && other_leader.get_id() == leader.get_id())
            {
                boxes = true;
                t = 0.3f;
            }

            Vector center = other.get_center();
            float ahead = t * speed;
            float other_ahead = other.get_speed() * t;
            bool hit = false;
            if (boxes)
            {
                Vector other_lo = default, other_hi = default;
                if (other.get_ship().get_archetype_extents(ref other_lo, ref other_hi) != 0)
                {
                    continue;
                }
                BoxExtents swept = box;
                swept.z0 -= ahead;
                BoxExtents other_box = default;
                other_box.x0 = other_lo.X;
                other_box.y0 = other_lo.Y;
                other_box.z0 = other_lo.Z - other_ahead;
                other_box.x1 = other_hi.X;
                other_box.y1 = other_hi.Y;
                other_box.z1 = other_hi.Z;
                hit = boxes_collide(xform, swept, other.get_transform(), other_box) == 1;
            }
            else
            {
                float when = 0.0f;
                float other_radius = TurnHelper.get_radius(other);
                Vector other_end = center + other.get_heading() * other_ahead;
                Vector end = forward * ahead + position;
                hit = TurnHelper.get_collision_time(radius, position, end, other_radius, center, other_end, ref when);
            }

            if (hit)
            {
                float distance = fast_length(center - position);
                if (distance < closest)
                {
                    closest = distance;
                    obstacle = other.get_ship();
                }
            }
        }
        return obstacle;
    }

    public IObjRW? find_threat(float range)
    {
        IObjRW? threat = null;
        float closest = 100000.0f;
        Vector position = TurnHelper.get_center(state.ship.get());
        foreach (ShipInfo other in get_ships())
        {
            if ((other.get_type() & 0x7F0000) == 0)
            {
                continue;
            }
            if (other.get_my_attitude() <= Reputation.HOSTILE_REPUTATION &&
                (range < 0.0f || TurnHelper.get_distance(state.info, other) < range))
            {
                float distance = TurnHelper.get_distance(position, other.get_center());
                if (distance < closest)
                {
                    closest = distance;
                    threat = other.ship;
                }
            }
        }
        return threat;
    }

    public bool is_enemy_behind(float angle, float range)
    {
        foreach (ShipInfo other in get_ships())
        {
            if ((other.get_type() & 0x7F0000) == 0)
            {
                continue;
            }
            Vector other_center = other.get_center();
            Vector to = state.info.get_center() - other_center;
            float along = Vector.Dot(to, state.info.get_heading());
            if (along > 0.0f && to.MagnitudeSquared() < range * range && other.get_velocity().MagnitudeSquared() > 100.0f &&
                Vector.Dot(other.get_heading(), state.info.get_heading()) > 0.95f &&
                other.get_my_attitude() <= Reputation.HOSTILE_REPUTATION)
            {
                float ratio = along / to.Magnitude();
                float cosine = 1.0f < ratio ? 1.0f : ratio;
                if (global::System.MathF.Acos(cosine) <= angle)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void on_damage(DamageEvent? @event)
    {
        if (@event != null && @event.ship == state.info.get_id() && @event.type >= 2 && @event.type <= 7)
        {
            damage += @event.amount;
        }
    }

    public void add_missile(MissileEvent? @event)
    {
        if (@event != null)
        {
            missiles.push_back(new Watcher<IObjRW>(db.find_object(@event.missile)));
        }
    }

    public void object_added(uint arg0)
    {
    }

    public bool evade_break_active()
    {
        return evade_break.active;
    }

    public bool evade_dodge_more_active()
    {
        return evade_dodge_more.active;
    }

    public bool engine_kill_face_active()
    {
        return engine_kill_face.active;
    }

    public bool roll_active()
    {
        return roll.active;
    }

    public bool afterburner_active()
    {
        return afterburner.active;
    }

    public bool brake_reverse_active()
    {
        return brake_reverse.active;
    }

    public bool is_missile_near()
    {
        return missile_time > 0.0f && (is_missile_break_time() || is_missile_slide_time() || is_missile_afterburn_time());
    }

    public bool is_missile_break_time()
    {
        return missile_time > 0.0f && missile_time <= state.personality.missile_reaction.evade_break_missile_reaction_time;
    }

    public bool is_missile_slide_time()
    {
        return missile_time > 0.0f && missile_time <= state.personality.missile_reaction.evade_slide_missile_reaction_time;
    }

    public bool is_missile_afterburn_time()
    {
        return missile_time > 0.0f && missile_time <= state.personality.missile_reaction.evade_afterburn_missile_reaction_time;
    }

    public bool is_missile_break_formation_time()
    {
        return missile_time > 0.0f && missile_time <= state.personality.formation.break_formation_missile_reaction_time;
    }

    public bool is_missile_break_apart_formation_time()
    {
        return missile_time > 0.0f && missile_time <= state.personality.formation.break_apart_formation_missile_reaction_time;
    }
}

public partial class ThrustManager
{
    public bool init(PilotState? pilot)
    {
        if (pilot.ship.get() == null)
        {
            return false;
        }
        state = pilot;
        auto_level = true;
        auto_avoidance = !state.ship.get().is_player();
        engine_on = false;
        cruise_on = false;
        max_throttle = 5.0f;
        axis_throttle = new Vector(0.0f, 0.0f, 0.0f);
        cruise_allowed = true;
        return true;
    }

    public void update()
    {
        cruise_allowed = state.manager.pathfindManager.is_clear();
        bool cruise = false;
        state.ship.get().is_cruise_active(ref cruise);
        if (cruise && !cruise_allowed)
        {
            engage_cruise(false);
        }
    }

    public bool set_throttle(float throttle, int type)
    {
        if (state.ship.get() == null)
        {
            return false;
        }

        float value = max_throttle < throttle ? max_throttle : throttle;
        if (!cruise_allowed && type == 2)
        {
            type = 0;
        }

        IObjRW? ship = state.ship.get();
        switch (type)
        {
            case 0:
            {
                value = 1.0f < value ? 1.0f : (value < -1.0f ? -1.0f : value);
                set_engine(true);
                bool cruise = false;
                bool charging = false;
                ship.is_cruise_active(ref cruise, ref charging);
                if (cruise || cruise_on)
                {
                    ship.toggle_cruise(false, false, -1);
                    cruise_on = false;
                }
                set_engine(true);
                ship.set_throttle(value);
                break;
            }

            case 2:
            {
                float limited = CRUISE_THROTTLE_MAX < value ? CRUISE_THROTTLE_MAX : value;
                value = limited < 0.0f ? 0.0f : limited;
                bool cruise = false;
                bool charging = false;
                ship.is_cruise_active(ref cruise, ref charging);
                if (!cruise || charging)
                {
                    ship.set_throttle(value);
                }
                if (value > 0.0f && cruise_allowed)
                {
                    set_engine(true);
                    bool active = false;
                    bool active_charging = false;
                    ship.is_cruise_active(ref active, ref active_charging);
                    if (!active || !cruise_on)
                    {
                        ship.toggle_cruise(true, false, -1);
                        cruise_on = true;
                    }
                }
                if (cruise && !charging)
                {
                    ship.set_throttle(value);
                }
                break;
            }
        }
        return true;
    }

    public void set_axis_throttle(in Vector throttle)
    {
        if (state.ship.get() != null && state.ship.get().get_axis_throttle(ref axis_throttle) == 0 && !throttle.Equal(axis_throttle, 0.001f))
        {
            state.ship.get().set_axis_throttle(throttle);
            axis_throttle = throttle;
        }
    }

    public void set_nudge_vec(in Vector nudge)
    {
        set_engine(true);
        Vector n = nudge;
        if (n.MagnitudeSquared() > 1.0f)
        {
            n = normalized(n);
        }
        Vector local = Matrix3.TransposeMultiply(TurnHelper.get_orientation(state.ship.get()), n);
        Vector current = default;
        if (state.ship.get().get_nudge_vec(ref current) == 0 && !local.Equal(current, 0.001f))
        {
            state.ship.get().set_nudge_vec(local);
        }
    }

    public void ramp_nudge_vec(in Vector nudge, float scale)
    {
        Vector n = nudge;
        Vector current = default;
        state.ship.get().get_nudge_vec(ref current);
        current = state.info.get_orientation() * current;
        Vector n_dir = normalized(n);
        Vector current_dir = normalized(current);
        if (TurnHelper.clamped_dot(current_dir, n_dir) < 0.99f)
        {
            current = new Vector(0.0f, 0.0f, 0.0f);
        }
        float length = n.Magnitude();
        if (length > current.Magnitude())
        {
            n = current + n * NUDGE_GAIN * scale * length;
        }
        set_nudge_vec(n);
    }

    public void set_strafe_dir(StrafeDir dir)
    {
        set_engine(true);
        StrafeDir current = default;
        if (state.ship.get().get_strafe_dir(ref current) == 0 && current != dir)
        {
            state.ship.get().set_strafe_dir(dir);
        }
    }

    public void engage_cruise(bool on)
    {
        if (!on || cruise_allowed)
        {
            set_engine(true);
            bool active = false;
            bool charging = false;
            state.ship.get().is_cruise_active(ref active, ref charging);
            if (active != on || cruise_on != on)
            {
                state.ship.get().toggle_cruise(on, false, -1);
                cruise_on = on;
            }
        }
    }

    public void engage_afterburner(bool on)
    {
        bool cruise = false;
        bool charging = false;
        state.ship.get().is_cruise_active(ref cruise, ref charging);
        if (!cruise || charging)
        {
            if (on)
            {
                set_engine(true);
            }
            bool active = false;
            state.ship.get().are_thrusters_active(ref active);
            if (active != on)
            {
                state.ship.get().toggle_thrusters(on, -1);
            }
        }
    }

    public void set_engine(bool on)
    {
        if (state.ship.get() == null)
        {
            return;
        }
        if (state.info.is_player() || engine_on != on)
        {
            ushort engine = SUBOBJ_ID_NONE;
            state.ship.get().find_equipment(new global::System.Span<ushort>(ref engine), 1, 0x20000);
            if (engine != SUBOBJ_ID_NONE)
            {
                EquipStatus status = new EquipStatus();
                state.ship.get().get_equipment_status(status, engine);
                if (!status.destroyed && on != status.active)
                {
                    state.ship.get().toggle_item(engine, on, -1);
                }
            }
            engine_on = on;
        }
    }

    public void set_auto_level(bool on)
    {
        auto_level = on;
    }

    public bool get_level_status()
    {
        if (state.manager.get_camera_level_status())
        {
            return true;
        }
        if (state.info.is_player())
        {
            int behavior = state.manager.behaviorID;
            if (behavior == 10 || behavior == 7)
            {
                return true;
            }
        }
        return auto_level;
    }

    public bool get_auto_avoidance()
    {
        return auto_avoidance;
    }

    public void set_auto_avoidance(bool on)
    {
        auto_avoidance = on;
    }
}

public partial class Maneuvers
{
    public Maneuvers()
    {
        state = null;
        enabled = true;
        target.set(null);
        target_type = 0;
        cruise_time = 0.0f;
        gun_count = 0;
        unknown834 = -1;
        fire_multiple = 0;
        unknown108C = MathConstants.Pi / 32.0f;
        gun_fire_interval_time = 0.5f;
        auto_turret_interval_time = 0.5f;
        gun_fire_interval_variance_percent = 0.2f;
        gun_fire_burst_interval_time = 4.0f;
        gun_fire_burst_interval_variance_percent = 0.3f;
        gun_fire_no_burst_interval_time = 2.0f;
        auto_turret_burst_interval_time = 4.0f;
        auto_turret_burst_interval_variance_percent = 0.3f;
        auto_turret_no_burst_interval_time = 2.0f;
        unknown107C = 0.0f;
        missile_launch_allow_out_of_range = 0.0f;
        unguided_cone_angle = MathConstants.Pi / 32.0f;
        aim_time = 0.0f;
        missile_launch_interval_time = 3.0f;
        missile_launch_interval_variance_percent = 0.5f;
        missile_launch_cone_angle = MathConstants.Pi;
        mine_launch_interval = 5.0f;
        mine_launch_cone_angle = MathConstants.Pi / 8.0f;
        gun_fire_accuracy_cone_angle = 0.05f;
        gun_range = 1100.0f;
        missile_launch_range = 800.0f;
    }

    public bool init(PilotState? s)
    {
        if (s.ship.get() == null)
        {
            return false;
        }
        state = s;
        gun_count = 0;
        unknown834 = -1;
        find_weapons();
        for (int i = 0; i < gun_count; i++)
        {
            randomize(guns[i]);
        }
        turret_timer.start(TURRET_PERIOD);
        return true;
    }

    public void randomize(WeaponInfo weapon)
    {
        switch (weapon.kind)
        {
            case 0:
                if (weapon.auto_turret)
                {
                    weapon.interval = auto_turret_burst_interval_time + random_range(-auto_turret_burst_interval_variance_percent,
                        auto_turret_burst_interval_variance_percent) * auto_turret_burst_interval_time;
                    weapon.burst = auto_turret_no_burst_interval_time + random_range(-auto_turret_burst_interval_variance_percent,
                        auto_turret_burst_interval_variance_percent) * auto_turret_no_burst_interval_time;
                    weapon.cycle = (CRuntime.rand() * (1.0f / 32768.0f) * 0.5f + 0.75f) * auto_turret_interval_time;
                }
                else
                {
                    weapon.interval = gun_fire_burst_interval_time + random_range(-gun_fire_burst_interval_variance_percent,
                        gun_fire_burst_interval_variance_percent) * gun_fire_burst_interval_time;
                    weapon.burst = gun_fire_no_burst_interval_time + random_range(-gun_fire_burst_interval_variance_percent,
                        gun_fire_burst_interval_variance_percent) * gun_fire_no_burst_interval_time;
                    weapon.cycle = gun_fire_interval_time + random_range(-gun_fire_interval_variance_percent,
                        gun_fire_interval_variance_percent) * gun_fire_interval_time;
                }
                break;

            case 1:
                weapon.cycle = missile_launch_interval_time + random_range(-missile_launch_interval_variance_percent,
                    missile_launch_interval_variance_percent) * missile_launch_interval_time;
                break;

            case 4:
                weapon.cycle = state.personality.missile.anti_cruise_missile_interval_time;
                break;

            case 2:
            case 3:
                weapon.interval = 0.0f;
                weapon.burst = 0.0f;
                weapon.cycle = (CRuntime.rand() * (1.0f / 32768.0f) * 0.4f + 0.8f) * missile_launch_interval_time;
                break;
        }
        weapon.timer = random_range(-weapon.cycle, 0.0f);
    }

    public uint init_weapons(ushort[]? ids, int max, WeaponInfo[]? weapons, bool mines)
    {
        if (ids == null || weapons == null)
        {
            return 0;
        }

        uint count = 0;
        for (; (int)count < max && ids[count] != SUBOBJ_ID_NONE; count++)
        {
            weapons[count].id = ids[count];
            weapons[count].auto_turret = false;
            weapons[count].kind = 5;
        }

        IObjRW? ship = state.ship.get();
        for (uint i = 0; i < count; i++)
        {
            WeaponInfo weapon = weapons[i];
            EquipmentVal value = new EquipmentVal();
            if (mines)
            {
                weapon.kind = 3;
            }
            else if (ship.get_equipment_val(value, weapon.id, (EquipmentValType)6, 0.0f) == 0)
            {
                switch (value.i)
                {
                    case 0:
                        weapon.kind = 0;
                        break;

                    case 1:
                        weapon.kind = 1;
                        break;

                    case 2:
                        weapon.kind = 2;
                        break;

                    case 3:
                        weapon.kind = 4;
                        break;
                }
            }
            if (ship.get_equipment_val(value, weapon.id, (EquipmentValType)9, 0.0f) == 0 && value.b)
            {
                weapon.auto_turret = true;
            }
            if (ship.get_equipment_val(value, weapon.id, (EquipmentValType)10, 0.0f) == 0)
            {
                weapon.seeker = value.b;
            }
            EquipStatus status = new EquipStatus();
            if (ship.get_equipment_status(status, weapon.id) == 0 && !ship.is_player() && !status.active)
            {
                ship.toggle_item(ids[i], true, -1);
            }
        }
        return count;
    }

    public bool find_weapons()
    {
        if (state.ship.get() == null)
        {
            return false;
        }

        ushort[] gun_ids = new ushort[64];
        gun_count = 0;
        if (state.ship.get().find_equipment(gun_ids, 64, 0x80) == 0)
        {
            gun_count = (int)init_weapons(gun_ids, 64, guns, false);
        }

        ushort[] mine_ids = new ushort[64];
        mine_count = 0;
        if (state.ship.get().find_equipment(mine_ids, 64, 0x20) == 0)
        {
            mine_count = (int)init_weapons(mine_ids, 64, mines, true);
        }
        return true;
    }

    public bool enable_avoidance(bool on)
    {
        if (state.ship.get() == null)
        {
            return false;
        }
        ushort shield = SUBOBJ_ID_NONE;
        if (state.ship.get().find_equipment(new global::System.Span<ushort>(ref shield), 1, 0x100) == 0)
        {
            state.ship.get().toggle_item(shield, on, -1);
        }
        return true;
    }

    public bool set_target(IObjRW? new_target)
    {
        if (new_target == null)
        {
            return false;
        }
        if (new_target != target.get())
        {
            target.set(new_target);
            target_type = 0;
            new_target.get_type(ref target_type);
            state.ship.get().set_target(target.get(), SUBOBJ_ID_NONE, -1);
            if (!state.ship.get().is_player())
            {
                for (int i = 0; i < gun_count; i++)
                {
                    state.ship.get().set_gun_target(guns[i].id, new_target, SUBOBJ_ID_NONE, -1);
                }
            }
        }
        return true;
    }

    public void clear_gun_targets()
    {
        for (int i = 0; i < gun_count; i++)
        {
            state.ship.get().set_gun_target(guns[i].id, null, SUBOBJ_ID_NONE, -1);
        }
    }

    public void update_turrets(float dt)
    {
        if (!turret_timer.update(dt))
        {
            return;
        }

        ushort subtarget = SUBOBJ_ID_NONE;
        float range = gun_range * 1.2f;
        float range_squared = range * range;
        IObjRW? player_target = null;
        if (state.info.is_player())
        {
            player_target = state.info.get_target();
            if (player_target != null)
            {
                subtarget = state.info.get_subtarget();
            }
        }

        bool no_guns = (state.info.get_type() & 0xA0) == 0;
        bool hostile = false;
        for (int i = 0; i < gun_count; i++)
        {
            WeaponInfo gun = guns[i];
            if (!gun.auto_turret)
            {
                continue;
            }

            float closest = float.MaxValue;
            IObjRW? best = null;
            foreach (ShipInfo other in state.surroundings.get_ships())
            {
                if (!state.targets.in_attack_order(other))
                {
                    continue;
                }
                CELauncher? launcher = find_launcher(state.ship.get(), gun.id);
                if (launcher == null)
                {
                    continue;
                }

                Vector barrel = launcher.GetBarrelPosWS(0);
                float distance_squared = (other.ship.get_position() - barrel).MagnitudeSquared();
                CShip? ship = CShip.cast(other.ship.cobject());
                IBehaviorManager? manager;
                if (ship != null && (manager = ship.get_behavior_interface()) != null && manager.creationType == 2 && !no_guns)
                {
                    continue;
                }

                if (other.get_my_attitude() <= Reputation.HOSTILE_REPUTATION)
                {
                    hostile = true;
                    if (distance_squared > range_squared)
                    {
                        continue;
                    }
                    bool pointing = false;
                    state.ship.get().can_point_at(ref pointing, gun.id, other.ship.get_position(), 0.3f);
                    if (pointing && distance_squared < closest)
                    {
                        closest = distance_squared;
                        best = other.ship;
                    }
                }
            }
            state.ship.get().set_gun_target(gun.id, best, best == player_target ? subtarget : SUBOBJ_ID_NONE, -1);
        }
        if ((state.info.get_type() & 0x7F0000) == 0)
        {
            state.targets.set_mode(hostile ? 0 : 2);
        }
    }

    public bool fire_turrets()
    {
        if (!enabled || state.targets.mode != 0)
        {
            return false;
        }

        float cone = state.info.is_player() ? 0.0f : gun_fire_accuracy_cone_angle;
        bool fire = state.surroundings.fire_guns.active;
        for (int i = 0; i < gun_count; i++)
        {
            WeaponInfo gun = guns[i];
            if (!(((gun.timer >= 0.0f && gun.ready) || fire) && gun.auto_turret))
            {
                continue;
            }
            EquipmentVal value = new EquipmentVal();
            if (state.ship.get().get_equipment_val(value, gun.id, (EquipmentValType)11, 0.0f) != 0 ||
                (value.u & 0x3FFFFFFF) == 0)
            {
                continue;
            }
            IObjRW? gun_target = state.db.find_object(value.u);
            if (gun_target != null && can_fire(gun.id, gun_target, gun_range) == 1)
            {
                bool pointing = false;
                state.ship.get().is_pointing_at(ref pointing, gun.id, POINTING_TOLERANCE);
                if (pointing)
                {
                    Vector aim = get_aim(gun_target, SUBOBJ_ID_NONE, true, cone, gun.id);
                    state.ship.get().fire_weapons(new global::System.ReadOnlySpan<ushort>(in gun.id), 1, aim, -1);
                    if (gun.kind != 0)
                    {
                        gun.timer = -gun.cycle;
                    }
                }
            }
        }
        return true;
    }

    public void update(float dt)
    {
        aim_time -= dt;
        foreach (ref FireSlot slot in new global::System.Span<FireSlot>(slots))
        {
            slot.update(dt);
        }

        if (target.get() != null)
        {
            bool cruise = false;
            target.get().is_cruise_active(ref cruise);
            cruise_time = cruise ? cruise_time + dt : 0.0f;
        }
        else
        {
            cruise_time = 0.0f;
        }

        for (int i = 0; i < gun_count; i++)
        {
            guns[i].update(dt);
        }
        for (int i = 0; i < mine_count; i++)
        {
            mines[i].update(dt);
        }
    }

    public bool is_blocked(IObjRW? blocked_target, ushort gun)
    {
        uint target_id = blocked_target.get_id();
        CObject? @object = blocked_target.cobject();

        int free = -1;
        for (int i = 0; i < 16; i++)
        {
            ref FireSlot slot = ref slots[i];
            if (!slot.used)
            {
                if (free == -1)
                {
                    free = i;
                }
                continue;
            }
            if (slot.target != target_id || slot.gun != gun)
            {
                continue;
            }

            if (slot.clear)
            {
                slot.clear = false;
                slot.blocked = false;
                slot.time = 0.0f;

                CELauncher? launcher = find_launcher(state.ship.get(), gun);
                if (launcher != null && !launcher.IsDestroyed() && !launcher.IsDisabled())
                {
                    Vector position = launcher.GetBarrelPosWS(0);
                    Vector direction = launcher.GetBarrelDirWS(0);
                    uint system = state.db.get_system().get_id();
                    Vector target_position = blocked_target.get_position();
                    PhySys.RayHit[] hits = Arrays.New<PhySys.RayHit>(8);
                    int count = PhySys.FindRayCollisions(system, position + direction * 20.0f, position + direction * 2000.0f,
                        hits);
                    for (int j = 0; j < count; j++)
                    {
                        CObject? hit = hits[j].@object;
                        if (hit != null && (hit.objectClass & CObject.Class.CEQOBJ_MASK) == CObject.Class.CEQOBJ_MASK &&
                            (hit.objectClass == CObject.Class.CSOLAR_OBJECT || hit.objectClass == CObject.Class.CSHIP_OBJECT) && hit != @object)
                        {
                            if ((hits[j].position - position).MagnitudeSquared() < (target_position - position).MagnitudeSquared())
                            {
                                slot.blocked = true;
                            }
                            break;
                        }
                    }
                }
            }
            return slot.blocked;
        }
        if (free != -1)
        {
            slots[free].set(target_id, gun);
        }
        return false;
    }

    public int can_fire(ushort id, IObjRW? fire_target, float range)
    {
        if (fire_target == null || state.ship.get() == null)
        {
            return 2;
        }

        int result = 2;
        EquipStatus status = new EquipStatus();
        if (state.ship.get().get_equipment_status(status, id) == 0 && status.active && !status.destroyed && !status.disabled &&
            (status.flags & 0xA) != 0)
        {
            Vector position = TurnHelper.get_center(fire_target);
            CELauncher? launcher = find_launcher(state.ship.get(), id);
            if (launcher == null)
            {
                return 0;
            }
            result = fast_length(position - launcher.GetBarrelPosWS(0)) < range ? 1 : 5;
        }
        else
        {
            if (!status.active)
            {
                result = 0;
            }
            if ((status.flags & 4) != 0)
            {
                result = 4;
            }
            if ((status.flags & 8) != 0)
            {
                result = 3;
            }
        }
        if (result == 1 && is_blocked(fire_target, id))
        {
            result = 7;
        }
        return result;
    }

    public Vector get_aim(IObjRW? aim_target, ushort arg1, bool lead, float cone, ushort id)
    {
        Transform xform = aim_target.get_transform();
        if (lead)
        {
            if (id != SUBOBJ_ID_NONE)
            {
                state.ship.get().get_tgt_lead_fire_pos(id, ref xform.Translation);
            }
            else
            {
                CShip? ship = CShip.cast(state.ship.get().cobject());
                if (ship == null || !ship.get_tgt_lead_fire_pos(ref xform.Translation))
                {
                    xform.Translation = aim_target.get_position();
                }
            }
        }

        Vector to = xform.Translation - state.info.get_center();
        float r = CRuntime.rand() * (1.0f / 32768.0f);
        float angle;
        if (aim_target.is_player())
        {
            if (aim_target.get_velocity().MagnitudeSquared() < 10.0f)
            {
                return xform.Translation;
            }
            angle = global::System.MathF.Pow(r, state.personality.gun.gun_fire_accuracy_power) * cone;
        }
        else
        {
            angle = global::System.MathF.Pow(r, state.personality.gun.gun_fire_accuracy_power_npc) * cone;
        }

        Vector random = RandomVector(1.0f);
        if (angle > 0.01f)
        {
            Vector axis = normalized(Vector.Cross(random, to));
            axis *= to.Magnitude() * global::System.MathF.Tan(angle);
            return xform.Translation + axis;
        }
        return xform.Translation;
    }

    public int fire_guns(float arg0)
    {
        if ((state.targets.weapons & 1) == 0)
        {
            return 8;
        }
        if (state.ship.get() == null || target.get() == null)
        {
            return 0;
        }

        bool forced = false;
        float cone = gun_fire_accuracy_cone_angle;
        if ((target_type & 0x30000000) != 0)
        {
            forced = true;
            cone = 0.0f;
        }
        int result = 2;
        bool fire = state.surroundings.fire_guns.active;

        if (aim_time <= 0.0f)
        {
            Transform xform = target.get().get_transform();
            Vector aim = get_aim(target.get(), SUBOBJ_ID_NONE, false, cone, SUBOBJ_ID_NONE);
            aim_offset = xform.InverseRotateTranslate(aim);
            aim_time = state.personality.gun.gun_target_point_switch_time;
        }

        global::System.Span<ushort> ids = stackalloc ushort[64];
        int count = 0;
        for (int i = 0; i < gun_count; i++)
        {
            WeaponInfo gun = guns[i];
            if (((gun.timer >= 0.0f && gun.ready) || forced || fire) && gun.kind == 0 && !gun.auto_turret)
            {
                result = can_fire(gun.id, target.get(), gun_range);
                if (result == 1 || fire)
                {
                    state.ship.get().set_gun_target(gun.id, target.get(), SUBOBJ_ID_NONE, -1);
                    bool pointing = false;
                    state.ship.get().is_pointing_at(ref pointing, gun.id, POINTING_TOLERANCE);
                    if (pointing || fire)
                    {
                        ids[count++] = gun.id;
                    }
                    if (fire_multiple == 0)
                    {
                        break;
                    }
                }
            }
        }

        if (count > 0)
        {
            Transform xform = target.get().get_transform();
            Vector lead = default;
            CShip? ship = CShip.cast(state.ship.get().cobject());
            if (ship == null || !ship.get_tgt_lead_fire_pos(ref lead))
            {
                lead = target.get().get_position();
            }
            xform.Translation = lead;
            Vector point = xform.RotateTranslate(aim_offset);
            state.ship.get().fire_weapons(ids, (uint)count, point, -1);
        }
        return result;
    }

    public int fire_missiles(float arg0)
    {
        if (target.get() == null || state.ship.get() == null)
        {
            return 0;
        }
        if ((target_type & 0x30000000) != 0)
        {
            return 2;
        }

        int result = 0;
        uint allowed = state.targets.weapons;
        bool fire = state.surroundings.fire_missiles.active;
        for (int i = 0; i < gun_count; i++)
        {
            WeaponInfo weapon = guns[i];
            if (!(weapon.timer >= 0.0f && weapon.ready))
            {
                continue;
            }

            bool unguided = false;
            if (weapon.kind == 1)
            {
                if (weapon.seeker)
                {
                    if ((allowed & 2) == 0)
                    {
                        continue;
                    }
                }
                else
                {
                    unguided = true;
                    if ((allowed & 4) == 0)
                    {
                        continue;
                    }
                }
            }
            else if (weapon.kind == 2)
            {
                unguided = true;
                if ((allowed & 8) == 0)
                {
                    continue;
                }
            }
            else if (weapon.kind == 4)
            {
                if (!(cruise_time > state.personality.missile.anti_cruise_missile_pre_fire_delay))
                {
                    continue;
                }
                float distance = fast_length(target.get().get_position() - state.info.get_center());
                if (!(distance > state.personality.missile.anti_cruise_missile_min_distance &&
                    distance < state.personality.missile.anti_cruise_missile_max_distance))
                {
                    continue;
                }
            }
            else
            {
                continue;
            }

            result = can_fire(weapon.id, target.get(), missile_launch_range);
            if (result != 1)
            {
                continue;
            }
            state.ship.get().set_gun_target(weapon.id, target.get(), SUBOBJ_ID_NONE, -1);
            bool pointing = false;
            state.ship.get().is_pointing_at(ref pointing, weapon.id, unguided ? unguided_cone_angle : missile_launch_cone_angle);
            if (pointing || fire)
            {
                state.ship.get().fire_weapons(new global::System.ReadOnlySpan<ushort>(in weapon.id), 1,
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), -1);
                if (weapon.kind != 0)
                {
                    weapon.timer = -weapon.cycle;
                }
            }
        }
        return result;
    }

    public int drop_mines_behind(float arg0)
    {
        if (target.get() == null || state.ship.get() == null)
        {
            return 0;
        }
        if ((target_type & 0x30000000) != 0)
        {
            return 2;
        }

        int result = 0;
        bool drop = state.surroundings.drop_mines.active;
        if (state.info.get_velocity().Magnitude() > 20.0f &&
            (drop || state.surroundings.is_enemy_behind(mine_launch_cone_angle, state.personality.mine.mine_launch_range)))
        {
            EquipStatus status = new EquipStatus();
            for (int i = 0; i < mine_count; i++)
            {
                WeaponInfo mine = mines[i];
                if (drop || (mine.timer >= 0.0f && mine.ready))
                {
                    state.ship.get().get_equipment_status(status, mine.id);
                    if ((status.flags & 0xA) == 0xA)
                    {
                        result = 1;
                        state.ship.get().fire_weapons(new global::System.ReadOnlySpan<ushort>(in mine.id), 1,
                            in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), -1);
                        if (mine.kind != 0)
                        {
                            mine.timer = -mine.cycle;
                        }
                    }
                }
            }
        }
        return result;
    }

    public void drop_mines()
    {
        for (int i = 0; i < mine_count; i++)
        {
            state.ship.get().fire_weapons(new global::System.ReadOnlySpan<ushort>(in mines[i].id), 1,
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), -1);
        }
    }

    public bool get_gun_range(ref float average, ref float longest)
    {
        float max = 0.0f;
        float total = 0.0f;
        int count = 0;
        for (int i = 0; i < gun_count; i++)
        {
            if (guns[i].kind != 0)
            {
                continue;
            }
            EquipmentVal range = new EquipmentVal();
            if (state.ship.get().get_equipment_val(range, guns[i].id, (EquipmentValType)5, 0.0f) == 0)
            {
                count++;
                total += range.f;
                max = max < range.f ? range.f : max;
            }
        }
        if (count > 0)
        {
            average = total / count;
            longest = max;
            return true;
        }
        return false;
    }

    public bool update_weapons(IObjRW? new_target, float dt, ushort arg2)
    {
        if (!enabled || !set_target(new_target))
        {
            return false;
        }
        fire_guns_result = fire_guns(dt);
        fire_missiles(dt);
        drop_mines_behind(dt);
        return true;
    }

    public bool set_personality()
    {
        if (state == null)
        {
            return false;
        }

        Pub.AI.Personality p = get_personality_source(state).personality;
        gun_fire_interval_time = p.gun.gun_fire_interval_time;
        gun_fire_interval_variance_percent = p.gun.gun_fire_interval_variance_percent;
        auto_turret_interval_time = p.gun.auto_turret_interval_time;
        gun_fire_burst_interval_time = p.gun.gun_fire_burst_interval_time;
        gun_fire_burst_interval_variance_percent = p.gun.gun_fire_burst_interval_variance_percent;
        auto_turret_burst_interval_time = p.gun.auto_turret_burst_interval_time;
        auto_turret_burst_interval_variance_percent = p.gun.auto_turret_burst_interval_variance_percent;
        gun_fire_no_burst_interval_time = p.gun.gun_fire_no_burst_interval_time;
        auto_turret_no_burst_interval_time = p.gun.auto_turret_no_burst_interval_time;
        gun_fire_accuracy_cone_angle = p.gun.gun_fire_accuracy_cone_angle;
        float variance = p.gun.gun_range_threshold_variance_percent;
        float range = (random_range(-variance, variance) + 1.0f) * p.gun.gun_range_threshold;
        float average = 0.0f, longest = 0.0f;
        if (get_gun_range(ref average, ref longest))
        {
            gun_range = longest * range;
        }
        missile_launch_range = p.missile.missile_launch_range;
        missile_launch_allow_out_of_range = p.missile.missile_launch_allow_out_of_range ? 1.0f : 0.0f;
        switch (p.gun.fire_style)
        {
            case 0:
                fire_multiple = 1;
                break;

            case 1:
                fire_multiple = 0;
                break;
        }
        missile_launch_interval_time = p.missile.missile_launch_interval_time;
        missile_launch_interval_variance_percent = p.missile.missile_launch_interval_variance_percent;
        missile_launch_cone_angle = p.missile.missile_launch_cone_angle;
        mine_launch_interval = p.mine.mine_launch_interval;
        mine_launch_cone_angle = p.mine.mine_launch_cone_angle;
        for (int i = 0; i < gun_count; i++)
        {
            randomize(guns[i]);
        }
        for (int i = 0; i < mine_count; i++)
        {
            randomize(mines[i]);
        }
        return true;
    }

    public bool has_weapons()
    {
        for (int i = 0; i < gun_count; i++)
        {
            EquipmentVal kind = new EquipmentVal();
            if (state.ship.get().get_equipment_val(kind, guns[i].id, (EquipmentValType)6, 0.0f) == 0 && kind.i >= 0 &&
                kind.i <= 2)
            {
                EquipStatus status = new EquipStatus();
                state.ship.get().get_equipment_status(status, guns[i].id);
                if (!status.destroyed && !status.disabled)
                {
                    return true;
                }
            }
        }
        return false;
    }
}

public partial struct FireSlot
{
    public void update(float dt)
    {
        if (!used)
        {
            return;
        }
        time += dt;
        if (!clear)
        {
            check_time += dt;
            if (check_time >= SLOT_CHECK_TIME)
            {
                check_time = 0.0f;
                clear = true;
            }
        }
        if (time > SLOT_LIFETIME)
        {
            used = false;
            target = 0;
            gun = SUBOBJ_ID_NONE;
            clear = true;
            time = 0.0f;
            check_time = 0.0f;
            blocked = false;
        }
    }
}

public partial class Countermeasures
{
    public bool init(PilotState? s)
    {
        if (s == null || s.ship.get() == null)
        {
            return false;
        }

        state = s;
        if (!state.info.is_player())
        {
            active = false;
            time = 0.0f;
            count = 0;
            if (state.ship.get().find_equipment(ids, 8, 0x40) == 0)
            {
                for (int i = 0; i < 8 && ids[i] != 0; i++)
                {
                    count++;
                }
            }
            activate(true);
        }
        return true;
    }

    public void update(float dt)
    {
        if (state.info.is_player())
        {
            return;
        }

        time += dt;
        if (time >= state.personality.countermeasure.countermeasure_unactive_time)
        {
            time = 0.0f;
        }
        if (time < state.personality.countermeasure.countermeasure_active_time)
        {
            activate(true);
        }
        else if (time < state.personality.countermeasure.countermeasure_unactive_time && !state.ship.get().is_player())
        {
            activate(false);
        }
    }

    public void activate(bool on)
    {
        if (active == on)
        {
            return;
        }
        for (int i = 0; i < count; i++)
        {
            EquipStatus status = new EquipStatus();
            if (state.ship.get().get_equipment_status(status, ids[i]) == 0 && status.active != on)
            {
                state.ship.get().toggle_item(ids[i], on, -1);
            }
        }
        active = on;
    }
}

public partial class Formation
{
    public Formation()
    {
        free_turn_angle = 0.1f;
        slow_turn_angle = 0.2f;
        unknownA4 = 200.0f;
        exiting = false;
        exit_time = 0.0f;
        attack_time = 0.0f;
        in_lane = false;
        leader_gone = false;
        leader_gate = 0;
        lane_instant = false;
        leader.set(null);
        follow_leader.set(null);
        leader_docking = false;
        leader_dock = 0;
        lane_position = 0.0f;
        lane_ring = 0;
        lane_next_ring = 0;
        leader_holds_fire = false;
        force_attack = false;
        leader_dying = false;
        breaking_apart = false;
        left_formation = false;
    }

    public bool init(PilotState? s)
    {
        if (s.ship.get() == null)
        {
            return false;
        }
        state = s;
        return true;
    }

    public void update_personality()
    {
        if (state != null)
        {
            force_attack = state.personality.job.force_attack_formation;
        }
    }

    public void object_destroyed(uint id)
    {
        if (leader.get() != null && leader.get().get_id() == id)
        {
            leader.set(null);
        }
        if (follow_leader.get() != null && follow_leader.get().get_id() == id)
        {
            follow_leader.set(null);
        }
    }

    public void update(float dt)
    {
        if (in_lane && !leader_dying)
        {
            if ((follow_leader.get() != null ? follow_leader.get() : leader.get()) is IObjRW l)
            {
                bool lane = false;
                l.is_using_tradelane(ref lane);
                if (!lane)
                {
                    in_lane = false;
                }
            }
        }

        Pub.AI.Personality p = state.personality;
        if (force_attack)
        {
            attack_time += dt;
            if (attack_time > p.formation.force_attack_formation_unactive_time + p.formation.force_attack_formation_active_time)
            {
                attack_time = 0.0f;
            }
        }
        if (force_attack && get_leader() != null)
        {
            exiting = false;
        }

        Surroundings surroundings = state.surroundings;
        if (surroundings.break_formation.active && force_attack && get_leader() != null)
        {
            exiting = true;
        }
        if (surroundings.is_missile_break_formation_time() && force_attack && get_leader() != null)
        {
            exiting = true;
        }

        if (surroundings.break_apart_formation.active)
        {
            if (!breaking_apart)
            {
                breaking_apart = true;
                break_formation(p.formation.break_formation_damage_trigger_time);
            }
        }
        else if (surroundings.is_missile_break_apart_formation_time())
        {
            if (!breaking_apart)
            {
                breaking_apart = true;
                break_formation(p.formation.break_apart_formation_missile_reaction_time);
            }
        }
        else
        {
            breaking_apart = false;
        }

        if (exiting)
        {
            exit_time += dt;
        }
        else
        {
            exit_time = 0.0f;
        }
    }

    public bool get_speed_limit(SpeedLimit limit)
    {
        if (state.ship.get() == null)
        {
            return false;
        }

        bool cruise = false;
        state.ship.get().is_cruise_active(ref cruise);
        int thrust = cruise ? (int)IObject.ThrustEquipType.ThrustEquipType_Cruise : (int)IObject.ThrustEquipType.ThrustEquipType_Normal;
        float speed = TurnHelper.get_speed(state.ship.get(), 1.0f, thrust);
        float turn_speed = float.MaxValue;
        limit.speed = speed;
        limit.throttle = 1.0f;
        limit.turn_throttle = 1.0f;
        limit.followers_in_place = true;

        uint count = (uint)CShip.cast(state.ship.get().cobject()).get_formation_followers(followers, 32);
        if (count == 0)
        {
            return false;
        }

        ref readonly Matrix3 orientation = ref state.info.get_orientation();
        Vector forward = TurnHelper.get_heading(state.ship.get());
        float behind = -10000.0f;
        float aligned = 1.0f;
        for (uint i = 0; i < count; i++)
        {
            IObjRW? f = followers[i];
            if (f == null)
            {
                continue;
            }

            float follower_speed = f.get_speed(1.0f, (IObject.ThrustEquipType)thrust);
            speed = follower_speed < speed ? follower_speed : speed;
            float follower_turn_speed = f.get_angular_speed_XY(1.0f, 0.0f);
            turn_speed = follower_turn_speed < turn_speed ? follower_turn_speed : turn_speed;

            Vector offset = default;
            f.get_formation_offset(ref offset);
            Vector place = orientation * offset + state.info.get_center();
            Vector d = place - TurnHelper.get_center(f);
            Vector back = -state.info.get_orientation().GetK();
            float cosine = TurnHelper.clamped_dot(normalized(d), back);
            float lag = cosine * d.Magnitude();
            behind = behind < lag ? lag : behind;
            float follower_aligned = TurnHelper.clamped_dot(forward, TurnHelper.get_heading(f));
            aligned = follower_aligned < aligned ? follower_aligned : aligned;
        }

        if (behind > -20.0f)
        {
            float slow = !cruise ? 300.0f : 1000.0f;
            float f = behind / slow;
            if (behind < 20.0f)
            {
                f = f * f;
                if (f < 0.01f)
                {
                    f = 0.0f;
                }
            }
            float slowed = speed - f * speed;
            float half = speed * 0.5f;
            float v = slowed < half ? half : slowed;
            limit.speed = v;
            limit.throttle = TurnHelper.get_projected_throttle(state.ship.get(), v, thrust);

            float angle = global::System.MathF.Acos(aligned);
            float d;
            if (angle < free_turn_angle)
            {
                d = float.MaxValue;
            }
            else if (angle < slow_turn_angle)
            {
                float scaled = turn_speed / slow_turn_angle * (slow_turn_angle - angle);
                float half_turn = turn_speed * 0.5f;
                d = scaled < half_turn ? half_turn : scaled;
            }
            else
            {
                d = turn_speed * 0.2f;
            }
            d = turn_speed < d ? turn_speed : d;
            limit.distance = d;
            limit.turn_throttle = TurnHelper.get_projected_turn_throttle(state.ship.get(), d);
        }
        else
        {
            limit.speed = TurnHelper.get_speed(state.ship.get(), 1.0f, thrust);
            limit.throttle = 1.0f;
            limit.distance = TurnHelper.get_turn_speed(state.ship.get(), 1.0f, 1.0f);
            limit.turn_throttle = 1.0f;
        }

        if (!cruise)
        {
            limit.followers_in_place = behind < 20.0f && aligned > 0.995f;
        }
        return true;
    }

    public bool is_follower(uint id)
    {
        if (state.ship.get() == null)
        {
            return false;
        }
        uint count = (uint)state.ship.get().get_formation_followers(followers, 32);
        for (uint i = 0; i < count; i++)
        {
            if (followers[i] != null && followers[i].get_id() == id)
            {
                return true;
            }
        }
        return false;
    }

    public void set_leader_dock(int value, bool flag)
    {
        leader_dock = value;
        leader_docking = flag;
    }

    public bool get_leader_dock(ref int value)
    {
        if (leader_docking)
        {
            value = leader_dock;
        }
        return leader_docking;
    }

    public void set_formation_info(bool new_in_lane, int new_ring, int new_next_ring, bool new_instant, float new_position)
    {
        in_lane = new_in_lane;
        lane_ring = new_ring;
        lane_next_ring = new_next_ring;
        lane_instant = new_instant;
        lane_position = new_position;
    }

    public void get_formation_info(FormationInfo info)
    {
        info.ring = (uint)lane_ring;
        info.next_ring = (uint)lane_next_ring;
        info.in_lane = in_lane;
        info.instant = lane_instant;
        info.position = lane_position;
    }

    public void set_leader_gate(int value)
    {
        leader_gate = value;
        leader_gone = value != 0;
    }

    public bool get_leader_gate(ref int value)
    {
        if (leader_gone)
        {
            value = leader_gate;
        }
        return leader_gone;
    }

    public void set_leader_dying()
    {
        leader_dying = true;
    }

    public void update_leader()
    {
        IObjRW? l = null;
        if (state != null && state.ship.get() != null)
        {
            state.ship.get().get_formation_leader(ref l);
        }
        if (l != null && l.get_id() != state.info.get_id() && !l.is_dying())
        {
            set_leader(l);

            leader_holds_fire = false;
            if (CEqObj.cast(l.cobject()).get_behavior_interface() is IBehaviorManager manager)
            {
                IDirectiveInfo? directive = manager.get_current_directive();
                leader_holds_fire = directive.kind == 1 && directive.fireWeapons == 0;
            }
        }
        else
        {
            if ((l != null && l.is_dying()) || (!left_formation && !leader_dying && leader.get() != null && !leader_gone))
            {
                state.ship.get().request_dock_cancel(5, 0);
            }
            set_leader(null);
        }
        left_formation = false;
    }

    public void set_leader(IObjRW? l)
    {
        if (l != null)
        {
            if (l.get_id() == state.info.get_id())
            {
                return;
            }
            if (leader.get() != null && leader.get().get_id() != l.get_id())
            {
                leader_dying = false;
            }
            if (leader.get() == null || l.get_id() != leader.get().get_id())
            {
                reset();
            }
        }
        else
        {
            leader_dying = false;
        }
        leader.set(l);
    }

    public int set_follow_leader(IObjRW? l)
    {
        if (l != null && l.get_id() == state.info.get_id())
        {
            follow_leader.set(null);
        }
        else
        {
            if (l != null)
            {
                if (follow_leader.get() != null && follow_leader.get().get_id() != l.get_id())
                {
                    leader_dying = false;
                }
                if (follow_leader.get() == null || l.get_id() != follow_leader.get().get_id())
                {
                    reset();
                }
            }
            else
            {
                leader_dying = false;
            }
            follow_leader.set(l);
        }
        return (int)state.ship.get().set_follow_leader(follow_leader.get());
    }

    public IObjRW? get_leader()
    {
        return leader_dying ? null : leader.get();
    }

    public IObjRW? get_follow_leader()
    {
        return leader_dying ? null : follow_leader.get();
    }

    public IObjRW? get_formation_leader()
    {
        if (leader_dying)
        {
            return null;
        }
        return follow_leader.get() != null ? follow_leader.get() : leader.get();
    }

    public bool is_following()
    {
        if (state.info.is_player() || !state.personality.job.force_attack_formation)
        {
            return false;
        }
        IObjRW? l = get_leader();
        if (l == null)
        {
            return false;
        }
        if (exiting || !force_attack)
        {
            return state.manager.behaviorID == 10 && exiting &&
                exit_time < state.personality.formation.formation_exit_max_time;
        }
        IBehaviorManager? manager = GetBehaviorManager(l);
        return (manager == null || manager.behaviorID != 15) &&
            attack_time <= state.personality.formation.force_attack_formation_active_time;
    }

    public bool is_exiting()
    {
        return !state.info.is_player() && exiting && exit_time < state.personality.formation.formation_exit_max_time;
    }

    public void set_force_attack(bool on)
    {
        force_attack = on;
    }

    public void break_formation(float time)
    {
        IObjRW? l = null;
        state.ship.get().get_formation_leader(ref l);
        if (l != null)
        {
            state.manager.notify_followers(l, 1, 0.0f);
            if (time > 0.0f)
            {
                state.manager.notify_followers(l, 2, time);
            }
        }
    }

    public void regroup()
    {
        IObjRW? l = null;
        state.ship.get().get_formation_leader(ref l);
        if (l != null)
        {
            state.manager.notify_followers(l, 2, 0.0f);
        }
    }

    public int leave()
    {
        left_formation = true;
        uint id = state.info.get_id();
        return state.ship.get().request_cancel(1, id, 0xFFFFFFFFu);
    }
}

public partial class TractorManager
{
    public bool init(PilotState? s)
    {
        if (s.ship.get() == null)
        {
            return false;
        }
        state = s;
        state.ship.get().find_equipment(new global::System.Span<ushort>(ref tractor), 1, 0x100000);
        return true;
    }

    public bool tractor_in(IObjRW? l)
    {
        if (l == null || tractor == SUBOBJ_ID_NONE)
        {
            return false;
        }
        if (loot.get() != null && l.get_id() == loot.get().get_id())
        {
            return false;
        }
        loot.set(l);
        return state.ship.get().tractor_single(tractor, loot.get(), -1) == 0;
    }

    public bool stop()
    {
        if (loot.get() == null || tractor == SUBOBJ_ID_NONE)
        {
            return false;
        }
        loot.set(null);
        return state.ship.get().toggle_item(tractor, false, -1) == 0;
    }
}

public partial class PotionHelper
{
    public void update(float dt, IObjRW? ship)
    {
        if (ship.is_player())
        {
            return;
        }

        time += dt;
        switch (state)
        {
            case 0:
                if (count > 0 && get_level(ship) <= at_damage_percent)
                {
                    time = 0.0f;
                    state = 1;
                }
                break;

            case 1:
                if (time >= pre_delay)
                {
                    ship.use_item(id, 1, -1);
                    time = 0.0f;
                    state = 2;
                }
                break;

            case 2:
                if (time >= post_delay)
                {
                    state = 0;
                    time = 0.0f;
                }
                break;
        }
    }
}

public partial class RepairManager
{
    public override bool cargo(ushort id, Archetype.Equipment? arch, uint count)
    {
        Archetype.AClassType type = arch.get_class_type();
        if (type == Archetype.AClassType.REPAIR_KIT)
        {
            hull.id = id;
            hull.count += (int)count;
        }
        else if (type == Archetype.AClassType.SHIELD_BATTERY)
        {
            shield.id = id;
            shield.count += (int)count;
        }
        return true;
    }

    public bool init(PilotState? s)
    {
        if (s.ship.get() == null)
        {
            return false;
        }
        state = s;
        time = 0.0f;
        hull.count = 0;
        shield.count = 0;
        state.ship.get().enumerate_cargo(this);
        return true;
    }

    public void update(float dt)
    {
        time += dt;
        if (time > CARGO_CHECK_TIME)
        {
            time = 0.0f;
            hull.count = 0;
            shield.count = 0;
            state.ship.get().enumerate_cargo(this);
        }
        hull.update(dt, state.ship.get());
        shield.update(dt, state.ship.get());
    }

    public bool set_personality()
    {
        if (state != null)
        {
            Pub.AI.Personality p = get_personality_source(state).personality;
            hull.pre_delay = p.repair.use_hull_repair_pre_delay;
            hull.post_delay = p.repair.use_hull_repair_post_delay;
            hull.at_damage_percent = p.repair.use_hull_repair_at_damage_percent;
            shield.pre_delay = p.repair.use_shield_repair_pre_delay;
            shield.post_delay = p.repair.use_shield_repair_post_delay;
            shield.at_damage_percent = p.repair.use_shield_repair_at_damage_percent;
        }
        return true;
    }
}

internal static partial class PilotState_cpp
{
    internal const float TRAILING_ATTITUDE = -0.2f;
    internal const float CRUISE_THROTTLE_MAX = 1.2f;
    internal const float TURRET_PERIOD = 1.0f;
    internal const float SLOT_CHECK_TIME = 1.0f;
    internal const float SLOT_LIFETIME = 10.0f;
    internal const float CARGO_CHECK_TIME = 3.0f;
    internal const float NUDGE_GAIN = 1.5f;
    internal const float POINTING_TOLERANCE = 0.05235987901687622f;
    internal const uint SCAN_TYPES = 0x7FFDFF;
    internal const uint OBSTACLE_TYPES = 0x207F8010;

    internal static CELauncher? find_launcher(IObjRW? ship, ushort id)
    {
        CEqObj? eqobj = CEqObj.cast(ship.cobject());
        return CELauncher.cast(eqobj.equipManager.FindByID(id));
    }

    internal static PilotState? get_personality_source(PilotState? state)
    {
        if (!state.info.is_player() && state.personality.formation.leader_makes_me_tougher)
        {
            if (state.formation.get_leader() is IObjRW leader)
            {
                if (CEqObj.cast(leader.cobject()) is CEqObj eqobj)
                {
                    if (eqobj.get_behavior_interface() is IBehaviorManager manager)
                    {
                        state.tougher = true;
                        return GetPilotState(manager);
                    }
                }
            }
        }
        return state;
    }
}
