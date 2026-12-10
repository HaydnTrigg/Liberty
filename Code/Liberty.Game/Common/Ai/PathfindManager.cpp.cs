
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PathfindManager_cpp;

public partial class PathfindManager
{
    public PathfindManager(IBehaviorManager? mgr)
    {
        has_user_zone = false;
        obstacle = 0;
        avoiding = false;
        owner = mgr;
        unknown1F0 = 0;
        enabled = true;
        dock_id = -1;
        give_way = true;
        unknown250 = 0x7F0000;
        avoid_obstacles = true;
        target = 0;
        unknown1C8.CopyFrom((IObjRW?)null);
        unknown1D0 = new Vector(0.0f, 0.0f, 0.0f);
        unknown1DC = 0;
        flags = 0;
        top_speed = 80.0f;
        stop_distance = 0.0f;
        stop_distance_300 = 0.0f;
        owner.owner.get().get_type(ref ship_type);
        rays.init(owner);
        rays.system = 0;
        goal_position = new Vector(0.0f, 0.0f, 0.0f);
        properties_timer.set(1.0f);
        rays_timer.set(0.5f);
        goal_timer.set(0.1f);
        ramp_nudge = false;
        properties = 0;
        dock_found = false;
        dock_object = 0;
        steering = 0;
        avoid_time = 0.0f;
        path_valid = false;
        measure_speeds();
        avoid_direction = new Vector(0.0f, 1.0f, 0.0f);
    }

    public void measure_speeds()
    {
        IObjRW? ship = owner.owner.get();
        float speed = ship.get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Normal);
        top_speed = speed;
        if (speed == -1.0f)
        {
            stop_distance = 0.0f;
            stop_distance_300 = 0.0f;
        }
        else
        {
            stop_distance = ship.get_distance_travelled(0.0f, speed, STOP_TIME, IObject.ThrustEquipType.ThrustEquipType_Normal);
            stop_distance_300 = ship.get_distance_travelled(0.0f, 300.0f, STOP_TIME, IObject.ThrustEquipType.ThrustEquipType_Normal);
        }
    }

    public void connect(IObjDB? db)
    {
        rays.system = db != null ? db.get_system().get_id() : 0;
    }

    public void submit_user_zone(PathfindManager.UserZone zone)
    {
        has_user_zone = true;
        user_zone.CopyFrom(zone);
    }

    public void clear_user_zone()
    {
        has_user_zone = false;
    }

    public bool in_user_zone(in Vector position, float arg1)
    {
        if (!has_user_zone)
        {
            return true;
        }

        Vector ship = TurnHelper.get_center(owner.owner.get());
        float radius_squared = user_zone.sphere.radius * user_zone.sphere.radius;
        bool inside = false;
        switch (user_zone.type)
        {
            case 0:
                inside = (ship - user_zone.sphere.center).MagnitudeSquared() < radius_squared;
                break;

            case 1:
                inside = user_zone.box.contains(position);
                break;

            case 2:
            {
                IObjDB? db = owner.db;
                if (db == null)
                {
                    return false;
                }
                IObjRW? obj = db.find_object(user_zone.@object);
                if (obj == null)
                {
                    return false;
                }
                inside = (ship - obj.get_position()).MagnitudeSquared() < radius_squared;
                break;
            }
        }

        return user_zone.exclude != 0 ? !inside : inside;
    }

    public bool get_obstacle_capsule(IObjRW? obj, PathfindManager.Capsule capsule)
    {
        ref readonly Transform xform = ref obj.get_transform();
        Vector mn = default;
        Vector mx = default;
        if (obj.get_archetype_extents(ref mn, ref mx) != 0)
        {
            float radius = 0.0f;
            Vector center = default;
            obj.get_physical_radius(ref radius, ref center);
            capsule.axis.start = center;
            capsule.axis.delta = new Vector(0.0f, 1.0f, 0.0f);
            capsule.radius = radius;

            float atmosphere = 0.0f;
            obj.get_atmosphere_range(ref atmosphere);
            if (atmosphere > radius)
            {
                capsule.radius = atmosphere;
            }
            return true;
        }

        Vector center2 = (mn + mx) * 0.5f;
        float sx = mx.X - mn.X;
        float sy = mx.Y - mn.Y;
        float sz = mx.Z - mn.Z;
        if (sx > sy && sx > sz)
        {
            capsule.axis.start = new Vector(mn.X, center2.Y, center2.Z);
            capsule.axis.delta = new Vector(mx.X, center2.Y, center2.Z) - capsule.axis.start;
            capsule.radius = (sy < sz ? sz : sy) * 0.5f;
        }
        else if (sy > sx && sy > sz)
        {
            capsule.axis.start = new Vector(center2.X, mn.Y, center2.Z);
            capsule.axis.delta = new Vector(center2.X, mx.Y, center2.Z) - capsule.axis.start;
            capsule.radius = (sx < sz ? sz : sx) * 0.5f;
        }
        else
        {
            capsule.axis.start = new Vector(center2.X, center2.Y, mn.Z);
            capsule.axis.delta = new Vector(center2.X, center2.Y, mx.Z) - capsule.axis.start;
            capsule.radius = (sx < sy ? sy : sx) * 0.5f;
        }
        capsule.axis.start = xform.RotateTranslate(capsule.axis.start);
        capsule.axis.delta = xform.Rotate(capsule.axis.delta);
        return true;
    }

    public int get_way_round(PathfindManager.Capsule capsule, in Vector goal, in Transform xform, ref Vector way, bool facing)
    {
        Vector mid = capsule.get_center();
        Vector dir = xform.Translation - mid;
        dir.Normalize();
        Vector hit = default;
        if (intersect_capsule(mid, dir, capsule, ref hit) == 0)
        {
            return 3;
        }

        Vector to_ship = xform.Translation - mid;
        float ship_dist = to_ship.Magnitude();
        if (ship_dist < 1.0f)
        {
            return 1;
        }
        to_ship /= ship_dist;

        Vector to_goal = goal - mid;
        float goal_dist = to_goal.Magnitude();
        if (goal_dist < 1.0f)
        {
            return 1;
        }
        to_goal /= goal_dist;

        Vector ahead = goal - xform.Translation;
        float ahead_dist = ahead.Magnitude();
        if (ahead_dist < 1.0f)
        {
            return 1;
        }
        ahead /= ahead_dist;

        if (Vector.Dot(to_ship, to_goal) > 0.9f)
        {
            if (!facing || !(Vector.Dot(ahead, -xform.Orientation.GetK()) < 0.85f))
            {
                return 1;
            }
        }

        if (fast_length(xform.Translation - mid) > fast_length(hit - mid) * 1.2f)
        {
            return 2;
        }

        if (fast_length(goal - xform.Translation) > 100.0f)
        {
            Vector side = rotate_toward(to_ship, to_goal, 0.3f);
            if (intersect_capsule(mid, side, capsule, ref way) == 0)
            {
                return 3;
            }
        }
        else
        {
            way = goal;
        }
        return 0;
    }

    public void update_avoidance(float interval)
    {
        int found = find_path();
        ref readonly Transform xform = ref owner.owner.get().get_transform();
        if (found == 0)
        {
            avoid_direction = avoidance.direction;
            avoid_time = AVOID_TIME;
        }
        else if (found == 1 || (avoid_time -= interval) < 0.0f || !path_valid)
        {
            avoid_time = 0.0f;
            avoidance.reset();
        }
        else
        {
            Vector dir = destination - xform.Translation;
            dir.Normalize();
            float t = (AVOID_TIME - avoid_time) * (1.0f / AVOID_TIME);
            avoidance.@object = 0;
            avoidance.sharp_turn = false;
            avoidance.state = 2;
            avoidance.direction = turn_toward(avoid_direction, dir, t);
        }
    }

    public int find_path()
    {
        avoidance.reset();
        obstacle = 0;
        avoiding = false;

        Vector dest = goal_position;
        destination = dest;
        int behavior = owner.behaviorID;
        if (behavior == BEHAVIOR_FORMATION)
        {
            return 4;
        }

        bool free_flight =
            Std.find<int>(FREE_FLIGHT_BEHAVIORS, behavior) != FREE_FLIGHT_BEHAVIORS.Length;

        ref readonly Transform xform = ref owner.owner.get().get_transform();
        if (dest.MagnitudeSquared() < 1.0f)
        {
            if (!free_flight)
            {
                path_valid = false;
                return 4;
            }
            dest = xform.RotateTranslate(new Vector(0.0f, 0.0f, -2000.0f));
        }
        path_valid = true;

        float throttle = 1.0f;
        owner.owner.get().get_throttle(ref throttle);
        if (throttle < 0.1f)
        {
            return 4;
        }

        ScanList? scan = null;
        GetPilotState(owner).surroundings.get_scanlist(ref scan, 0xFD58);
        if (scan == null)
        {
            return 4;
        }

        ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
        ISpatialPartition? spatial = owner.db.get_spatial(7);
        if (spatial != null)
        {
            spatial.query(new Geometry.Sphere(xform.Translation, 20000.0f), found);
        }

        float best = float.MaxValue;
        IObjRW? best_obj = null;
        Capsule best_capsule = new Capsule();
        for (int pass = 0; pass < 2; pass++)
        {
            uint count = pass == 0 ? (uint)scan.count : found.count;
            uint types = pass == 0 ? 0xFD58u : 7u;
            for (uint i = 0; i < count; i++)
            {
                IObjRW? obj = pass == 0 ? scan.list[i].get() : (IObjRW?)found[i];
                if (obj == null)
                {
                    continue;
                }
                uint type = 0;
                obj.get_type(ref type);
                if ((type & types) == 0)
                {
                    continue;
                }
                bool ship = (type & 7) != 0;

                Capsule capsule = new Capsule();
                get_obstacle_capsule(obj, capsule);
                if (capsule.radius < 100.0f || capsule.radius > 20000.0f)
                {
                    continue;
                }

                float clearance = capsule.radius * 0.15f;
                float margin_a = ship && free_flight ? 750.0f : 250.0f;
                float margin = margin_a < clearance ? clearance : margin_a;
                capsule.radius += margin;
                capsule.radius += stop_distance_300 * 0.5f;
                if (in_capsule(xform.Translation, capsule) != 0)
                {
                    float dist = fast_length(capsule.get_center() - dest);
                    if (dist < best)
                    {
                        best = dist;
                        best_capsule.CopyFrom(capsule);
                        best_obj = obj;
                    }
                }
            }
        }

        if (best_obj == null)
        {
            return 4;
        }

        if (behavior == 2 && fast_length(best_obj.get_position() - dest) <= 1.0f)
        {
            return 4;
        }

        obstacle = best_obj.get_id();
        avoiding = true;

        uint type2 = 0;
        best_obj.get_type(ref type2);
        bool ship2 = (type2 & 7) != 0;
        if (ship2)
        {
            float dist = fast_length(best_obj.get_position() - xform.Translation);
            float atmosphere = 0.0f;
            best_obj.get_atmosphere_range(ref atmosphere);
            if (dist <= atmosphere)
            {
                avoidance.in_atmosphere = true;
            }

            if (free_flight)
            {
                IObjRW? target_obj = null;
                owner.owner.get().get_target(ref target_obj);
                if (target_obj != null)
                {
                    ref readonly Vector pos = ref target_obj.get_position();
                    if (fast_length(pos - xform.Translation) > 500.0f)
                    {
                        dest = pos;
                    }
                    else
                    {
                        avoidance.capsule.CopyFrom(best_capsule);
                        avoidance.state = 1;
                        avoidance.@object = best_obj.get_id();
                        avoidance.sharp_turn = true;
                        Vector away = best_capsule.get_center() - xform.Translation;
                        away.Normalize();
                        avoidance.direction = -away;
                        return 0;
                    }
                }
            }
        }

        Vector way = default;
        if (in_capsule(dest, best_capsule) == 1)
        {
            int result = get_way_round(best_capsule, dest, xform, ref way, avoidance.in_atmosphere);
            if (result != 0)
            {
                return result;
            }
        }
        else
        {
            if (ship2)
            {
                float radius = 0.0f;
                float atmosphere = 0.0f;
                Vector center = default;
                best_obj.get_physical_radius(ref radius, ref center);
                best_obj.get_atmosphere_range(ref atmosphere);
                radius = (radius < atmosphere ? atmosphere : radius) + 200.0f;
                Vector dir = dest - xform.Translation;
                dir.Normalize();
                if (intersect_sphere(xform.Translation, dir, center, radius, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>()) != 1)
                {
                    return 4;
                }
            }
            else
            {
                PhySys.RayHit[] hit = Arrays.New<PhySys.RayHit>(1);
                CSimple? simple = CSimple.cast(best_obj.cobject());
                if (PhySys.FindRayIntersect(simple, xform.Translation, dest, hit) == 0)
                {
                    return 4;
                }
            }

            int result = get_way_round(best_capsule, dest, xform, ref way, false);
            if (result != 0)
            {
                return result;
            }
        }

        avoidance.capsule.CopyFrom(best_capsule);
        avoidance.state = 0;
        avoidance.@object = best_obj.get_id();
        avoidance.sharp_turn = false;
        avoidance.direction = way - xform.Translation;
        avoidance.direction.Normalize();
        if (Vector.Dot(-xform.Orientation.GetK(), avoidance.direction) < 0.5f)
        {
            avoidance.sharp_turn = true;
        }
        return 0;
    }

    public void set_avoidance(bool enable, int what)
    {
        if ((what & 2) != 0)
        {
            avoid_obstacles = enable;
        }
        if ((what & 1) != 0)
        {
            give_way = enable;
        }
        if (!enable)
        {
            if ((what & 1) != 0 && (goal.type & 1) != 0)
            {
                GetPilotState(owner).thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
            }
            goal.type = 0;
            goal.@object.set(null);
            goal.nudge = new Vector(0.0f, 0.0f, 0.0f);
            goal.point = new Vector(0.0f, 0.0f, 0.0f);
            goal.blocked = false;
            goal.throttle = 1.0f;
            goal.kind = 0;
        }
    }

    public void update_goal()
    {
        goal.@object.CopyFrom((IObjRW?)null);
        goal.type = 0;
        goal.point = new Vector(0.0f, 0.0f, 0.0f);
        goal.nudge = new Vector(0.0f, 0.0f, 0.0f);
        goal.throttle = 1.0f;
        goal.kind = 0;

        int kind = 0;
        if (get_steering(ref goal.point, ref goal.throttle, ref kind) == 0)
        {
            goal.blocked = rays.blocker.blocked;
            goal.@object.CopyFrom((IObjRW?)null);
            goal.type = 2;
            goal.kind = kind;
        }
        else if ((ship_type & 0x130000) != 0)
        {
            IObjRW? dock = null;
            Vector nudge = default;
            if (find_dock_target(ref nudge, ref dock, target) == 0)
            {
                goal.@object.CopyFrom(dock);
                goal.kind = 4;
                bool cruise = false;
                owner.owner.get().is_cruise_active(ref cruise);
                uint type = 0;
                if (goal.@object.get() != null)
                {
                    goal.@object.get().get_type(ref type);
                }

                ramp_nudge = !cruise || (type & 0x7F0000) != 0;
                if (!ramp_nudge)
                {
                    GetPilotState(owner).thrust.set_nudge_vec(nudge);
                }
                goal.type = 1;
                goal.nudge = nudge;
            }
        }
    }

    public void update(float interval)
    {
        if ((ship_type & 0x7F0000) == 0)
        {
            return;
        }

        int behavior = owner.behaviorID;
        if (properties_timer.update(interval))
        {
            Universe.ISystem? system = owner.db.get_system();
            properties = system.get_zone_properties(new Geometry.Sphere(owner.owner.get().get_position(), 20.0f));
            flags = 0;
            if ((properties & 0x7000) != 0)
            {
                flags = 1;
            }
            if (rays.blocker.blocked)
            {
                flags |= 8;
            }
        }

        if (without_pathfinding(behavior))
        {
            rays.blocker.reset();
            avoidance.reset();
            return;
        }

        int type = goal.type;
        if (goal_timer.update(interval))
        {
            update_goal();
        }
        if ((goal.type & 1) != 0)
        {
            if (ramp_nudge)
            {
                GetPilotState(owner).thrust.ramp_nudge_vec(goal.nudge, interval);
            }
        }
        else if ((type & 1) != 0)
        {
            GetPilotState(owner).thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        }

        if (enabled && avoid_obstacles)
        {
            update_avoidance(interval);
            if (rays_timer.update(interval))
            {
                rays.update(rays_timer.period);
                rays_timer.period = rays.is_blocked() ? 0.1f : 0.5f;
            }
        }
    }

    public int get_steering(ref Vector position, ref float throttle, ref int kind)
    {
        if (!enabled || !avoid_obstacles)
        {
            return 2;
        }

        IObjRW? ship = owner.owner.get();
        Vector dir = default;
        if (get_user_zone_direction(ref dir) == 0)
        {
            kind = 2;
            steering = 2;
            position = dir * 100.0f + ship.get_transform().Translation;
            return 0;
        }

        if (avoidance.state != 3)
        {
            ref readonly Transform xform = ref ship.get_transform();
            position = avoidance.direction * 100.0f + xform.Translation;
            throttle = TurnHelper.get_approach_throttle(ship, position, 0.0f, 0.0f);

            if (avoidance.in_atmosphere && Vector.Dot(-xform.Orientation.GetK(), avoidance.direction) < 0.93f)
            {
                throttle = 0.0f;
            }
            kind = 3;
            steering = 3;
            if (position.MagnitudeSquared() > 1.0f)
            {
                return 0;
            }
        }
        else
        {
            Vector escape = default;
            uint @object = 0;
            if (rays.get_point(ref escape, ref @object) && @object != target)
            {
                position = escape;
                throttle = rays.get_throttle();
                kind = 1;
                steering = 1;
                return 0;
            }
            kind = 0;
            steering = 0;
        }
        return 2;
    }

    public int get_user_zone_direction(ref Vector direction)
    {
        if (!has_user_zone)
        {
            return 2;
        }

        Vector ship = TurnHelper.get_center(owner.owner.get());
        float dist = 0.0f;
        Vector dir = default;
        switch (user_zone.type)
        {
            case 1:
            {
                float squared = user_zone.box.get_distance_squared(ship);
                dist = squared < 0.0f ? -global::System.MathF.Sqrt(-squared) : global::System.MathF.Sqrt(squared);
                dir = user_zone.box.xform.Translation - ship;
                dir.Normalize();
                break;
            }

            case 2:
            {
                IObjDB? db = owner.db;
                if (db == null)
                {
                    return 2;
                }
                IObjRW? obj = db.find_object(user_zone.@object);
                if (obj == null)
                {
                    return 2;
                }
                user_zone.sphere.center = obj.get_position();
                goto case 0;
            }

            case 0:
                dist = user_zone.sphere.get_distance(ship);
                dir = user_zone.sphere.center - ship;
                dir.Normalize();
                break;

            default:
                break;
        }

        if (user_zone.exclude == 0)
        {
            if (dist > 0.0f)
            {
                direction = dir;
                return 0;
            }
        }
        else if (dist < 0.0f)
        {
            direction = -dir;
            return 0;
        }
        return 2;
    }

    public int get_zone_direction(ref Vector direction)
    {
        return get_user_zone_direction(ref direction);
    }

    public int find_dock_target(ref Vector position, ref IObjRW? dock, uint id)
    {
        if (!enabled || !give_way)
        {
            return 2;
        }

        PilotState? state = GetPilotState(owner);
        position = new Vector(0.0f, 0.0f, 0.0f);
        dock_found = false;
        IObjRW? obj = state.surroundings.find_obstacle(id, (uint)dock_id);
        if (obj != null)
        {
            position = TurnHelper.get_away_direction(state.info, obj);
            dock = obj;
            dock_found = true;
            dock_object = obj.get_id();
            return 0;
        }

        uint blocker = 0;
        if (rays.get_direction(ref position, ref blocker))
        {
            dock = owner.db.find_object(blocker);
            dock_found = true;
            dock_object = blocker;
            return 0;
        }
        return 2;
    }

    public bool is_clear()
    {
        if (rays.blocker.blocked)
        {
            return false;
        }
        return !(avoidance.state != 3 && avoidance.sharp_turn);
    }
}

internal static partial class PathfindManager_cpp
{
    internal const float STOP_TIME = 1000.0f;
    internal const float AVOID_TIME = 4.0f;
    internal static readonly int[] FREE_FLIGHT_BEHAVIORS = { 1, 3, 5, 11, 13, 18 };

    internal static Vector turn_toward(in Vector from, in Vector to, float t)
    {
        float cosine = Vector.Dot(from, to);
        if (cosine > 0.999f)
        {
            return to;
        }
        Quaternion q = new Quaternion(Vector.Cross(from, to), global::System.MathF.Acos(cosine) * t);
        return new Matrix3(q) * from;
    }

    internal static Vector rotate_toward(in Vector v, in Vector to, float angle)
    {
        if (Vector.Dot(v, to) > 0.999f)
        {
            return to;
        }
        Quaternion q = new Quaternion(Vector.Cross(v, to), angle);
        return new Matrix3(q) * v;
    }

    internal static bool without_pathfinding(int behavior)
    {
        return behavior == BEHAVIOR_IDLE || behavior == BEHAVIOR_LAUNCH || behavior == BEHAVIOR_FREE_FLIGHT ||
            behavior == BEHAVIOR_NONE;
    }
}
