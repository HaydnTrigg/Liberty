using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class SpawnPlaces
{
    public static float GetSegmentDistance(in Vector point, in Vector start, in Vector end, ref Vector nearest)
    {
        Vector offset = point - start;
        Vector segment = end - start;
        float segmentFraction = (offset.X * segment.X + offset.Y * segment.Y + offset.Z * segment.Z) / segment.MagnitudeSquared();

        if (segmentFraction > 1.0f)
        {
            nearest = end;
        }
        else if (segmentFraction < 0.0f)
        {
            nearest = start;
        }
        else
        {
            nearest = segment * segmentFraction + start;
        }
        return (point - nearest).MagnitudeSquared();
    }

    public static bool IsWayClear(in Vector origin, in Vector destination, SystemInfo system)
    {
        if (!SpacePop.GetRpopSolarDetection())
        {
            return true;
        }

        Vector way = destination - origin;
        float length = way.Magnitude();

        if (length * 0.5f < SpawnSolarClearance + SpawnShipClearance)
        {
            length = (SpawnSolarClearance + SpawnShipClearance) * 2.0f;
        }

        Vector middle = way * 0.5f + origin;
        const int MaxObjects = 32;
        global::System.Span<ObjectId> objects = stackalloc ObjectId[MaxObjects];
        uint count = 0;

        StarSystems.ScanObjects(system.GetId(), objects, MaxObjects, middle, length, ObjectTypeSet.Solars, ref count);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            float radius = 0.0f;
            Vector center = default;
            ObjectType type = ObjectType.None;
            Vector nearest = default;

            SpaceObjects.GetRadius(objects[(int)objectIndex], ref radius, ref center);
            SpaceObjects.GetType(objects[(int)objectIndex], ref type);
            if (type is ObjectType.Moon or ObjectType.Planet)
            {
                radius += SpawnSolarMargin + SpawnSolarClearance;
            }
            if (GetSegmentDistance(center, origin, destination, ref nearest) < radius * radius)
            {
                return false;
            }
        }
        return true;
    }

    public static bool FindNearObject(SystemId system, Vector position, float radius, ref Vector nearest)
    {
        const int MaxObjects = 32;
        global::System.Span<ObjectId> objects = stackalloc ObjectId[MaxObjects];
        uint count = 0;
        global::System.Span<Vector> found = stackalloc Vector[32];
        int foundCount = 0;

        StarSystems.ScanObjects(system, objects, MaxObjects, position, (SpawnShipClearance + SpawnSolarClearance + radius) * 0.5f,
            ObjectTypeSet.Solars, ref count);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            float reach = 0.0f;
            Vector center = default;
            ObjectType type = ObjectType.None;

            SpaceObjects.GetRadius(objects[(int)objectIndex], ref reach, ref center);
            SpaceObjects.GetType(objects[(int)objectIndex], ref type);
            if (type is ObjectType.Moon or ObjectType.Planet)
            {
                reach += SpawnSolarClearance;
            }
            reach += radius * 0.5f;
            if ((position - center).MagnitudeSquared() < reach * reach)
            {
                found[foundCount++] = center;
            }
        }

        nearest = new Vector(0.0f, 0.0f, 0.0f);
        if (foundCount > 0)
        {
            float scale = 1.0f / foundCount;

            for (int foundIndex = 0; foundIndex < foundCount; foundIndex++)
            {
                nearest = nearest + found[foundIndex] * scale;
            }
        }
        return foundCount > 0;
    }

    private static readonly ImmutableArray<Vector> s_wanderDirections = MakeWanderDirections();

    private static ImmutableArray<Vector> MakeWanderDirections()
    {
        Vector[] unit = new Vector[DirectionCount];
        for (int directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
        {
            float angle = directionIndex * (MathConstants.Pi / (DirectionCount / 2));

            unit[directionIndex] = new Vector(global::System.MathF.Cos(angle), 0.0f, global::System.MathF.Sin(angle));
        }
        return [.. unit];
    }

    public static void GetWanderPoints(in Vector center, float minRadius, float maxRadius, global::System.Span<Vector> points)
    {
        for (int directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
        {
            points[directionIndex] = s_wanderDirections[directionIndex] * GameRandom.Between(minRadius, maxRadius) + center;
        }
    }

    public static bool CheckObstacles(in Vector position, List<SpawnObstacle>? obstacles, bool all, bool inside)
    {
        if (obstacles == null)
        {
            return true;
        }

        int insideCount = 0;
        int result = 0;

        foreach (SpawnObstacle obstacle in obstacles)
        {
            if ((position - obstacle.Position).Magnitude() < obstacle.Radius)
            {
                insideCount++;
            }
            else
            {
                result++;
            }
        }

        if (all)
        {
            return (inside ? insideCount : result) == obstacles.Count;
        }
        return (inside ? insideCount : result) > 0;
    }

    public static bool FindPathSpawnPlace(List<SpawnObstacle>? avoid, List<SpawnObstacle>? within, List<SystemZone>? exclusions, List<SystemZone>? zones, float maxDistance, in Vector position, in Vector origin, in Vector destination, ref Vector place, ref Vector target, ref PathDirection direction, SystemInfo system)
    {
        Vector nearest = default;
        Vector step = destination - origin;

        GetSegmentDistance(position, origin, destination, ref nearest);
        step.Normalize();

        Vector turn;

        if (GameRandom.Index(2) != 0)
        {
            direction = PathDirection.Backward;
            target = origin;
            turn = destination;
            step = step * PathSpawnStep;
        }
        else
        {
            direction = PathDirection.Forward;
            target = destination;
            turn = origin;
            step = step * -PathSpawnStep;
        }

        for (int pass = 0; pass <= 2; pass++)
        {
            if (pass == 1)
            {
                step = step * -1.0f;
                target = turn;
                direction = (PathDirection)(-(int)direction);
            }

            for (int stepIndex = 0; stepIndex < PathSpawnSteps; stepIndex++)
            {
                place = nearest + step * (float)stepIndex;

                Vector onPath = default;

                GetSegmentDistance(place, origin, destination, ref onPath);
                if (onPath.Equal(origin, 0.1f) || onPath.Equal(destination, 0.1f))
                {
                    break;
                }

                if (!CheckObstacles(place, within, true, true) || !CheckObstacles(place, avoid, true, false) ||
                    !IsWithinZones(zones, maxDistance, place))
                {
                    continue;
                }

                if (IsExcluded(exclusions, place) || (SpacePop.GetRpopSolarDetection() && HasObjectsNear(system, place)))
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

    public static bool FindOpenSpawnPlace(List<SpawnObstacle>? avoid, List<SpawnObstacle>? within, List<SystemZone>? exclusions, List<SystemZone>? zones, float maxDistance, Vector position, float radius, Vector toward, float cylinderRadius, float cylinderHeight, ref Vector place, ref Vector target, SystemInfo system)
    {
        global::System.Span<Vector> points = stackalloc Vector[RingCount * DirectionCount];

        GetSpherePoints(position, radius, points);

        List<int> candidates = new(256);
        double halfHeight = cylinderHeight * 0.5;

        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            for (int directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
            {
                ref Vector point = ref points[ringIndex * DirectionCount + directionIndex];
                bool inHeight = point.Y <= toward.Y + halfHeight && point.Y >= toward.Y - halfHeight;
                bool inWithin = CheckObstacles(point, within, true, true);

                if (CheckObstacles(point, avoid, true, false) && inHeight && inWithin)
                {
                    candidates.Add(ringIndex * DirectionCount + directionIndex);
                }
            }
        }

        bool found = false;

        while (candidates.Count != 0 && !found)
        {
            int pick = DoubleToInt(global::System.Math.Floor(GameRandom.NextSingle() * (double)(candidates.Count - 1) + 0.5));

            place = points[candidates[pick]];
            candidates.RemoveAt(pick);

            if (!IsWithinZones(zones, maxDistance, place) || IsExcluded(exclusions, place))
            {
                continue;
            }

            for (int attempt = 1; !found && attempt < 3; attempt++)
            {
                uint tries = 0;

                do
                {
                    target = toward + RandomPoints.InsideCylinder(cylinderRadius, cylinderHeight);
                    target.Y = place.Y;
                    tries++;
                }
                while (SpacePop.GetRpopSolarDetection() && HasObjectsNear(system, target) && tries <= 3);

                found = tries <= 3 && IsWayClear(target, place, system) && IsClearOfObjects(place, system);
            }
        }
        return found;
    }

    internal const float SpawnSolarClearance = 400.0f;
    internal const float SpawnShipClearance = 600.0f;
    internal const float SpawnSolarMargin = 200.0f;
    internal const float SpawnScanRange = 200.0f;
    internal const float PathSpawnStep = 200.0f;
    internal const int PathSpawnSteps = 15;
    internal static readonly ObjectTypeSet s_shipsAndSolars = [.. ObjectTypeSet.Ships, .. ObjectTypeSet.Solars];

    internal static bool HasObjectsNear(SystemInfo system, in Vector place)
    {
        const int MaxObjects = 32;
        global::System.Span<ObjectId> objects = stackalloc ObjectId[MaxObjects];
        uint count = 0;

        StarSystems.ScanObjects(system.GetId(), objects, MaxObjects, place, SpawnScanRange, s_shipsAndSolars, ref count);
        return count != 0;
    }

    internal static bool IsWithinZones(List<SystemZone>? zones, float maxDistance, in Vector place)
    {
        if (zones == null || maxDistance == -1.0f)
        {
            return true;
        }
        foreach (SystemZone? zone in zones)
        {
            if (Zones.GetDistance(zone.Zone, place) > maxDistance)
            {
                return false;
            }
        }
        return true;
    }

    internal static bool IsExcluded(List<SystemZone>? exclusions, in Vector place)
    {
        if (exclusions != null)
        {
            foreach (SystemZone? exclusion in exclusions)
            {
                if (Zones.ClassifyPoint(exclusion.Zone, place) <= 1.0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal static bool IsClearOfObjects(in Vector position, SystemInfo system)
    {
        const float Range = 300.0f;
        const int MaxObjects = 64;
        global::System.Span<ObjectId> objects = stackalloc ObjectId[MaxObjects];
        uint count = 0;

        StarSystems.ScanObjects(system.GetId(), objects, MaxObjects, position, Range, ObjectTypeSet.Ships, ref count);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            float radius = 0.0f;
            Vector center = default;

            if (SpaceObjects.GetRadius(objects[(int)objectIndex], ref radius, ref center) &&
                (position - center).MagnitudeSquared() < radius * radius + Range * Range)
            {
                return false;
            }
        }
        return true;
    }

    private static readonly ImmutableArray<ImmutableArray<Vector>> s_sphereDirections = MakeSphereDirections();

    private static ImmutableArray<ImmutableArray<Vector>> MakeSphereDirections()
    {
        Vector[][] unit = Arrays.Jagged<Vector>(RingCount, DirectionCount);
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            double theta = ringIndex * (MathConstants.Pi / RingCount);
            double sine = global::System.Math.Sin(theta);

            for (int directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
            {
                double phi = directionIndex * (MathConstants.Pi / (DirectionCount / 2.0));

                unit[directionIndex][ringIndex] = new Vector((float)(global::System.Math.Cos(phi) * sine), (float)(global::System.Math.Sin(phi) * sine),
                    (float)global::System.Math.Cos(theta));
            }
        }
        return [.. unit.Select(row => ImmutableArray.Create(row))];
    }

    internal static void GetSpherePoints(in Vector center, float radius, global::System.Span<Vector> points)
    {
        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            for (int directionIndex = 0; directionIndex < DirectionCount; directionIndex++)
            {
                points[ringIndex * DirectionCount + directionIndex] = s_sphereDirections[ringIndex][directionIndex] * radius + center;
            }
        }
    }

    private const int DirectionCount = 16;

    private const int RingCount = 16;
}
