
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PathfindRay_cpp;

public partial class PathfindRay
{
    public void init(IBehaviorManager? m)
    {
        manager = m;
        time = 0.0f;
        Vector lo = default;
        Vector hi = default;
        m.owner.get().get_archetype_extents(ref lo, ref hi);
        length = -lo.Z;
        float width_x = global::System.MathF.Abs(hi.X - lo.X);
        float width_y = global::System.MathF.Abs(hi.Y - lo.Y);
        width = width_x < width_y ? width_y : width_x;
    }

    public void update(float dt)
    {
        IObjRW? ship = manager.owner.get();

        memory.update(dt);
        time += dt;
        blocker.hold_time -= dt;
        if (blocker.hold_time < 0.0f)
        {
            blocker.hold_time = 0.0f;
        }

        if (system == 0)
        {
            blocker.reset();
            return;
        }

        float speed = fast_length(ship.get_velocity());
        if (speed < 1.0f)
        {
            blocker.reset();
            return;
        }

        float angle = (SPIN_RATE * time) % (2.0f * MathConstants.Pi);
        ref readonly Transform xform = ref ship.get_transform();
        Vector heading = -xform.Orientation.GetK();
        Vector origin = xform.Translation + heading * length;
        ref readonly Matrix3 orient = ref xform.Orientation;

        float range = RANGE_PER_LENGTH * length;
        if (range == 0.0f)
        {
            blocker.reset();
            return;
        }
        if (range > MAX_RANGE)
        {
            range = MAX_RANGE;
        }

        float spread = RAY_LENGTH / range * width;
        Vector end = origin + orient * new Vector(global::System.MathF.Cos(angle) * spread, spread * global::System.MathF.Sin(angle), -RAY_LENGTH);
        PhySys.RayHit[] hits = Arrays.New<PhySys.RayHit>(8);
        int count = PhySys.FindRayCollisions(system, origin, end, hits);
        ObjectType own_type = OBJ_NONE;
        ship.get_type(ref own_type);

        Vector destination = manager.pathfindManager.goal_position;
        bool has_destination = destination.MagnitudeSquared() > 1.0f;
        bool hit = false;
        blocker.blocked = false;
        for (int k = 0; k < count; k++)
        {
            CSimple? simple = CSimple.cast(hits[k].@object);
            if (simple != null && (simple.type & (OBJ_SATELLITE | OBJ_JUMP_GATE | OBJ_STATION | OBJ_NON_TARGETABLE | OBJ_MISSION_SATELLITE | OBJ_CAPITAL)) != 0 && simple.type != own_type)
            {
                float distance = fast_length(hits[k].position - origin);

                if (has_destination && fast_length(destination - origin) < distance)
                {
                    blocker.reset();
                    return;
                }
                blocker.blocked = true;
                blocker.obstacle = simple.get_id();
                if (distance < range)
                {
                    hit = true;
                    blocker.hit_position = hits[k].position;
                }
            }
        }

        if (!hit)
        {
            if (blocker.hold_time <= 0.0f && has_destination &&
                PhySys.FindRayCollisions(system, origin, destination, Arrays.New<PhySys.RayHit>(1)) > 0)
            {
                Vector forward = -orient.GetK();
                Vector to = destination - origin;
                to.Normalize();
                float cosine = Vector.Dot(to, forward);
                Vector dir = to;
                if (global::System.MathF.Abs(cosine) <= 0.98f)
                {
                    dir = new Matrix3(get_rotation(Vector.Cross(forward, to), (1.0f - cosine) * DESTINATION_TURN_PER_COSINE)) * forward;
                }
                blocker.direction = dir;
                blocker.point = dir * 1000.0f + origin;
                return;
            }
            blocker.avoiding = false;
            return;
        }

        blocker.avoiding = true;
        float spread_half = range * 0.5f;
        for (int n = 0; n < 3; n++)
        {
            float r = spread_half * GameRandom.NextSingle();
            float a = GameRandom.NextSingle() * (2.0f * MathConstants.Pi);
            Vector point = orient * new Vector(global::System.MathF.Cos(a) * r, global::System.MathF.Sin(a) * r, -range) + origin;
            PhySys.RayHit[] one = Arrays.New<PhySys.RayHit>(1);
            if (PhySys.FindRayCollisions(system, origin, point, one) > 0)
            {
                Hit slot = memory.get_hit();
                slot.position = one[0].position;
                slot.normal = one[0].normal;
                slot.life = 1.0f;
            }
        }

        Vector away = default;
        if (!memory.get_direction(xform, ref away))
        {
            blocker.reset();
            return;
        }

        blocker.direction = away;
        blocker.hold_time = HOLD_TIME;
        if (speed > 1.0f)
        {
            blocker.speed_ratio = fast_length(blocker.hit_position - origin) / speed;
        }
        else
        {
            blocker.speed_ratio = 0.0f;
        }

        float cosine2 = Vector.Dot(heading, blocker.direction);
        Vector dir2 = heading;
        if (global::System.MathF.Abs(cosine2) <= 0.999f)
        {
            float turn = (1.0f - cosine2) * TURN_PER_COSINE;
            if (cosine2 > 0.0f)
            {
                turn = 0.0f;
            }
            dir2 = new Matrix3(get_rotation(Vector.Cross(heading, blocker.direction), turn)) * heading;
        }
        blocker.direction = dir2;
        blocker.point = dir2 * range * 10.0f + origin;
    }

    public float get_throttle()
    {
        if (blocker.avoiding && manager.owner.get() != null)
        {
            if (blocker.speed_ratio > 5.0f)
            {
                return 0.8f;
            }
            if (blocker.speed_ratio < 1.0f)
            {
                return 0.4f;
            }
            float t = (blocker.speed_ratio - 1.0f) * 0.25f;
            return t * t * 0.4f + 0.4f;
        }
        return 1.0f;
    }

    public bool get_direction(ref Vector dir, ref uint obstacle)
    {
        if (blocker.avoiding)
        {
            dir = blocker.direction;
            obstacle = blocker.obstacle;
            return true;
        }
        return false;
    }

    public bool get_point(ref Vector point, ref uint obstacle)
    {
        if (blocker.avoiding)
        {
            point = blocker.point;
            obstacle = blocker.obstacle;
            return true;
        }
        return false;
    }
}

public partial class PathfindRay
{
    public partial class Memory
    {
        public bool get_direction(in Transform xform, ref Vector dir)
        {
            Vector sum = new Vector(0.0f, 0.0f, 0.0f);
            int count = 0;
            for (int i = 0; i < 25; i++)
            {
                if (hits[i].life > 0.0f)
                {
                    Vector away = xform.Translation - hits[i].position;
                    away.Normalize();
                    sum += away + away + hits[i].normal;
                    count++;
                }
            }
            if (count > 0)
            {
                dir = sum / (float)count;
                if (dir.MagnitudeSquared() > 0.00001f)
                {
                    dir /= dir.Magnitude();
                }
                return true;
            }
            return false;
        }

        public void update(float dt)
        {
            for (int i = 0; i < 25; i++)
            {
                if (hits[i].life > 0.0f)
                {
                    hits[i].life -= dt;
                    if (hits[i].life < 0.0f)
                    {
                        hits[i].life = 0.0f;
                    }
                }
            }
        }

        public PathfindRay.Hit? get_hit()
        {
            float least = 1e+08f;
            int oldest = -1;
            for (int i = 0; i < 25; i++)
            {
                int index = (next + i) % 25;
                Hit hit = hits[index];
                if (hit.life <= 0.0f)
                {
                    next = index;
                    return hit;
                }
                if (least > hit.life)
                {
                    oldest = index;
                    least = hit.life;
                }
            }
            return hits[oldest];
        }
    }
}

internal static partial class PathfindRay_cpp
{
    internal const float RAY_LENGTH = 900.0f;
    internal const float RANGE_PER_LENGTH = 50.0f;
    internal const float MAX_RANGE = 750.0f;
    internal const float SPIN_RATE = 6.89f;
    internal const float HOLD_TIME = 1.0f;
    internal const float TURN_PER_COSINE = 0.2f;
    internal const float DESTINATION_TURN_PER_COSINE = 2.0f;

    internal static Quaternion get_rotation(in Vector axis, float angle)
    {
        Quaternion q = new Quaternion();
        float half = angle * 0.5f;
        q.W = global::System.MathF.Cos(half);
        Vector v = axis * (global::System.MathF.Sin(half) / axis.Magnitude());
        q.X = v.X;
        q.Y = v.Y;
        q.Z = v.Z;
        return q;
    }
}
