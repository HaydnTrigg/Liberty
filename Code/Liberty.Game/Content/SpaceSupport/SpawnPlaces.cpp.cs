
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SpawnPlaces_cpp;

public static partial class Globals
{
    public static float GetSegmentDistance(in Vector point, in Vector start, in Vector end, ref Vector nearest)
    {
        Vector offset = point - start;
        Vector segment = end - start;
        float t = (offset.X * segment.X + offset.Y * segment.Y + offset.Z * segment.Z) / segment.MagnitudeSquared();

        if (t > 1.0f)
        {
            nearest = end;
        }
        else if (t < 0.0f)
        {
            nearest = start;
        }
        else
        {
            nearest = segment * t + start;
        }
        return (point - nearest).MagnitudeSquared();
    }

    public static bool IsWayClear(in Vector from, in Vector to, SystemInfo? system)
    {
        if (!GetRpopSolarDetection())
        {
            return true;
        }

        Vector way = to - from;
        float length = way.Magnitude();

        if (length * 0.5f < SPAWN_SOLAR_CLEARANCE + SPAWN_SHIP_CLEARANCE)
        {
            length = (SPAWN_SOLAR_CLEARANCE + SPAWN_SHIP_CLEARANCE) * 2.0f;
        }

        Vector middle = way * 0.5f + from;
        global::System.Span<uint> objects = stackalloc uint[32];
        uint count = 0;

        Pub.System.ScanObjects(system.get_id(), objects, 32, middle, length, OBJ_SOLARS, ref count);
        for (uint i = 0; i < count; i++)
        {
            float radius = 0.0f;
            Vector center = default;
            uint type = 0;
            Vector nearest = default;

            Pub.SpaceObj.GetRadius(objects[(int)i], ref radius, ref center);
            Pub.SpaceObj.GetType(objects[(int)i], ref type);
            if ((type & PLANETS) != 0)
            {
                radius += SPAWN_SOLAR_MARGIN + SPAWN_SOLAR_CLEARANCE;
            }
            if (GetSegmentDistance(center, from, to, ref nearest) < radius * radius)
            {
                return false;
            }
        }
        return true;
    }

    public static bool FindNearObject(uint system, Vector position, float radius, ref Vector nearest)
    {
        global::System.Span<uint> objects = stackalloc uint[32];
        uint count = 0;
        global::System.Span<Vector> found = stackalloc Vector[32];
        int number = 0;

        Pub.System.ScanObjects(system, objects, 32, position, (SPAWN_SHIP_CLEARANCE + SPAWN_SOLAR_CLEARANCE + radius) * 0.5f,
            OBJ_SOLARS, ref count);
        for (uint i = 0; i < count; i++)
        {
            float reach = 0.0f;
            Vector center = default;
            uint type = 0;

            Pub.SpaceObj.GetRadius(objects[(int)i], ref reach, ref center);
            Pub.SpaceObj.GetType(objects[(int)i], ref type);
            if ((type & PLANETS) != 0)
            {
                reach += SPAWN_SOLAR_CLEARANCE;
            }
            reach += radius * 0.5f;
            if ((position - center).MagnitudeSquared() < reach * reach)
            {
                found[number++] = center;
            }
        }

        nearest = new Vector(0.0f, 0.0f, 0.0f);
        if (number > 0)
        {
            float scale = 1.0f / number;

            for (int i = 0; i < number; i++)
            {
                nearest = nearest + found[i] * scale;
            }
        }
        return number > 0;
    }

    public partial class GetWanderPoints_Circle
    {
        public GetWanderPoints_Circle()
        {
            for (int i = 0; i < 16; i++)
            {
                float angle = i * (MathConstants.Pi / 8);

                unit[i] = new Vector(global::System.MathF.Cos(angle), 0.0f, global::System.MathF.Sin(angle));
            }
        }

        public Vector[] unit = new Vector[16];
    }

    internal static GetWanderPoints_Circle GetWanderPoints_circle;

    public static void GetWanderPoints(in Vector center, float min_radius, float max_radius, global::System.Span<Vector> points)
    {
        GetWanderPoints_circle ??= new GetWanderPoints_Circle();

        GetWanderPoints_Circle circle = GetWanderPoints_circle;

        for (int i = 0; i < 16; i++)
        {
            points[i] = circle.unit[i] * RandomBetween(min_radius, max_radius) + center;
        }
    }

    public static bool CheckObstacles(in Vector position, StdVector<SpawnObstacle>? obstacles, bool all, bool inside)
    {
        if (obstacles == null)
        {
            return true;
        }

        int @in = 0;
        int @out = 0;

        foreach (SpawnObstacle obstacle in obstacles)
        {
            if ((position - obstacle.position).Magnitude() < obstacle.radius)
            {
                @in++;
            }
            else
            {
                @out++;
            }
        }

        if (all)
        {
            return (inside ? @in : @out) == obstacles.size();
        }
        return (inside ? @in : @out) > 0;
    }

    public static bool FindPathSpawnPlace(StdVector<SpawnObstacle>? avoid, StdVector<SpawnObstacle>? within, StdVector<SystemZone?>? exclusions, StdVector<SystemZone?>? zones, float max_distance, in Vector position, in Vector from, in Vector to, ref Vector place, ref Vector target, ref int direction, SystemInfo? system)
    {
        Vector nearest = default;
        Vector step = to - from;

        GetSegmentDistance(position, from, to, ref nearest);
        step.Normalize();

        Vector turn;

        if (RandomIndex(2) != 0)
        {
            direction = -1;
            target = from;
            turn = to;
            step = step * PATH_SPAWN_STEP;
        }
        else
        {
            direction = 1;
            target = to;
            turn = from;
            step = step * -PATH_SPAWN_STEP;
        }

        for (int pass = 0; pass <= 2; pass++)
        {
            if (pass == 1)
            {
                step = step * -1.0f;
                target = turn;
                direction = -direction;
            }

            for (int i = 0; i < PATH_SPAWN_STEPS; i++)
            {
                place = nearest + step * (float)i;

                Vector on_path = default;

                GetSegmentDistance(place, from, to, ref on_path);
                if (on_path.Equal(from, 0.1f) || on_path.Equal(to, 0.1f))
                {
                    break;
                }

                if (!CheckObstacles(place, within, true, true) || !CheckObstacles(place, avoid, true, false) ||
                    !IsWithinZones(zones, max_distance, place))
                {
                    continue;
                }

                if (IsExcluded(exclusions, place) || (GetRpopSolarDetection() && HasObjectsNear(system, place)))
                {
                    continue;
                }
                if (IsClearOfObjects(place, system))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static bool FindOpenSpawnPlace(StdVector<SpawnObstacle>? avoid, StdVector<SpawnObstacle>? within, StdVector<SystemZone?>? exclusions, StdVector<SystemZone?>? zones, float max_distance, Vector position, float radius, Vector toward, float cylinder_radius, float cylinder_height, ref Vector place, ref Vector target, SystemInfo? system)
    {
        global::System.Span<Vector> points = stackalloc Vector[16 * 16];

        GetSpherePoints(position, radius, points);

        StdVector<StdPair<int, int>> candidates = new();
        double half_height = cylinder_height * 0.5;

        candidates.reserve(256);
        for (int i = 0; i < 16; i++)
        {
            for (int j = 0; j < 16; j++)
            {
                ref Vector point = ref points[i * 16 + j];
                bool in_height = point.Y <= toward.Y + half_height && point.Y >= toward.Y - half_height;
                bool in_within = CheckObstacles(point, within, true, true);

                if (CheckObstacles(point, avoid, true, false) && in_height && in_within)
                {
                    candidates.push_back(new StdPair<int, int>(i, j));
                }
            }
        }

        bool found = false;

        while (!candidates.empty() && !found)
        {
            int pick = DoubleToInt(global::System.Math.Floor(CRuntime.rand() * (1.0f / 32768.0f) * (double)(candidates.size() - 1) + 0.5));
            StdPair<int, int> candidate = candidates[pick];

            place = points[candidate.first * 16 + candidate.second];
            candidates.erase(candidates.begin() + pick);

            if (!IsWithinZones(zones, max_distance, place) || IsExcluded(exclusions, place))
            {
                continue;
            }

            for (int attempt = 1; !found && attempt < 3; attempt++)
            {
                uint tries = 0;

                do
                {
                    target = toward + random_inside_cylinder(cylinder_radius, cylinder_height);
                    target.Y = place.Y;
                    tries++;
                }
                while (GetRpopSolarDetection() && HasObjectsNear(system, target) && tries <= 3);

                found = tries <= 3 && IsWayClear(target, place, system) && IsClearOfObjects(place, system);
            }
        }
        return found;
    }
}

internal static partial class SpawnPlaces_cpp
{
    internal const float SPAWN_SOLAR_CLEARANCE = 400.0f;
    internal const float SPAWN_SHIP_CLEARANCE = 600.0f;
    internal const float SPAWN_SOLAR_MARGIN = 200.0f;
    internal const float SPAWN_SCAN_RANGE = 200.0f;
    internal const float PATH_SPAWN_STEP = 200.0f;
    internal const int PATH_SPAWN_STEPS = 15;
    internal const uint PLANETS = OBJ_MOON | OBJ_PLANET;
    internal const uint SHIPS_AND_SOLARS = OBJ_SHIPS | OBJ_SOLARS;

    internal static bool HasObjectsNear(SystemInfo? system, in Vector place)
    {
        global::System.Span<uint> objects = stackalloc uint[32];
        uint count = 0;

        Pub.System.ScanObjects(system.get_id(), objects, 32, place, SPAWN_SCAN_RANGE, SHIPS_AND_SOLARS, ref count);
        return count != 0;
    }

    internal static bool IsWithinZones(StdVector<SystemZone?>? zones, float max_distance, in Vector place)
    {
        if (zones == null || max_distance == -1.0f)
        {
            return true;
        }
        foreach (SystemZone? zone in zones)
        {
            if (Pub.Zone.GetDistance(zone.zone, place) > max_distance)
            {
                return false;
            }
        }
        return true;
    }

    internal static bool IsExcluded(StdVector<SystemZone?>? exclusions, in Vector place)
    {
        if (exclusions != null)
        {
            foreach (SystemZone? exclusion in exclusions)
            {
                if (Pub.Zone.ClassifyPoint(exclusion.zone, place) <= 1.0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal static bool IsClearOfObjects(in Vector position, SystemInfo? system)
    {
        const float range = 300.0f;
        global::System.Span<uint> objects = stackalloc uint[64];
        uint count = 0;

        Pub.System.ScanObjects(system.get_id(), objects, 64, position, range, OBJ_SHIPS, ref count);
        for (uint i = 0; i < count; i++)
        {
            float radius = 0.0f;
            Vector center = default;

            if (Pub.SpaceObj.GetRadius(objects[(int)i], ref radius, ref center) == 0 &&
                (position - center).MagnitudeSquared() < radius * radius + range * range)
            {
                return false;
            }
        }
        return true;
    }

    public partial class GetSpherePoints_Directions
    {
        public GetSpherePoints_Directions()
        {
            for (int i = 0; i < 16; i++)
            {
                double theta = i * (MathConstants.Pi / 16);
                double sine = global::System.Math.Sin(theta);

                for (int j = 0; j < 16; j++)
                {
                    double phi = j * (MathConstants.Pi / 8.0);

                    unit[j][i] = new Vector((float)(global::System.Math.Cos(phi) * sine), (float)(global::System.Math.Sin(phi) * sine),
                        (float)global::System.Math.Cos(theta));
                }
            }
        }

        public Vector[][] unit = Arrays.Jagged<Vector>(16, 16);
    }

    internal static GetSpherePoints_Directions GetSpherePoints_directions;

    internal static void GetSpherePoints(in Vector center, float radius, global::System.Span<Vector> points)
    {
        GetSpherePoints_directions ??= new GetSpherePoints_Directions();

        GetSpherePoints_Directions directions = GetSpherePoints_directions;

        for (int i = 0; i < 16; i++)
        {
            for (int j = 0; j < 16; j++)
            {
                points[i * 16 + j] = directions.unit[i][j] * radius + center;
            }
        }
    }
}
