using System.Collections.Generic;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class LaneRingFinder
{
    public static TradeLaneRing FindNearestLaneRing(SystemInfo system, in Vector position)
    {
        List<TradeLane> lanes = system.GetTradeLanes();
        TradeLaneRing nearest = new();
        float nearestDistance = -1.0f;

        foreach (TradeLane lane in lanes)
        {
            TradeLaneRing ring = FindNearestRing(position, lane.Rings, null);
            float distance = (ring.Position - position).MagnitudeSquared();

            if (nearestDistance == -1.0f || distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest.CopyFrom(ring);
            }
        }
        return nearest;
    }

    public static TradeLaneRing FindNearestLaneEnd(SystemInfo system, in Vector position)
    {
        List<TradeLane> lanes = system.GetTradeLanes();
        TradeLaneRing nearest = new();
        float nearestDistance = -1.0f;

        foreach (TradeLane lane in lanes)
        {
            TradeLaneRing first = lane.Rings[0];
            TradeLaneRing last = lane.Rings[^1];
            float firstDistance = (first.Position - position).MagnitudeSquared();
            float lastDistance = (last.Position - position).MagnitudeSquared();

            if (nearestDistance == -1.0f || firstDistance < nearestDistance)
            {
                nearestDistance = firstDistance;
                nearest.CopyFrom(first);
            }
            if (lastDistance < nearestDistance)
            {
                nearestDistance = lastDistance;
                nearest.CopyFrom(last);
            }
        }
        return nearest;
    }

    public static TradeLaneRing FindNearestRing(in Vector position, List<TradeLaneRing> rings, Vector? destination)
    {
        TradeLaneRing nearest = new();
        float nearestDistance = -1.0f;
        TradeLaneRing between = new();
        float betweenDistance = -1.0f;

        foreach (TradeLaneRing ring in rings)
        {
            float distance = (ring.Position - position).MagnitudeSquared();

            if (distance < nearestDistance || nearestDistance == -1.0f)
            {
                nearest.CopyFrom(ring);
                nearestDistance = distance;
            }

            if (destination is Vector target)
            {
                Vector normal = ring.Transform.Orientation * new Vector(0.0f, 0.0f, -1.0f);
                float length = normal.Magnitude();

                normal.X /= length;
                normal.Y /= length;
                normal.Z /= length;

                float plane = -Vector.Dot(normal, ring.Position);

                if ((Vector.Dot(normal, target) + plane) * (Vector.Dot(normal, position) + plane) < 0.0f &&
                    (distance < betweenDistance || betweenDistance == -1.0f))
                {
                    between.CopyFrom(ring);
                    betweenDistance = distance;
                }
            }
        }

        if (destination.HasValue && between.Ring.IsValid)
        {
            nearest.CopyFrom(between);
        }
        return nearest;
    }

    public static void GetLaneOfRing(SystemInfo system, ObjectId ring, TradeLaneRings lane)
    {
        List<TradeLane> lanes = system.GetTradeLanes();

        foreach (TradeLane tradeLane in lanes)
        {
            foreach (TradeLaneRing laneRing in tradeLane.Rings)
            {
                if (laneRing.Ring == ring)
                {
                    lane.CopyFrom(tradeLane.Rings);
                    return;
                }
            }
        }
    }

    public static void GetLaneRing(SystemInfo system, ObjectId ring, TradeLaneRing result)
    {
        TradeLaneRings lane = new();

        GetLaneOfRing(system, ring, lane);
        foreach (TradeLaneRing laneRing in lane)
        {
            if (laneRing.Ring == ring)
            {
                result.CopyFrom(laneRing);
                break;
            }
        }
    }

    public static void FindLaneSpawn(SystemInfo system, SystemZone? zone, SpawnLocation spawn, ref ObjectId entry, ref ObjectId exit, ref Vector position, ref Matrix3 orientation, float distanceBehindRing)
    {
        VectorSet<TradeLaneRings> lanes = new();

        entry = ObjectId.None;

        bool reverse = zone != null ? zone.IsTradeLane && spawn.ZoneKind == SpawnZoneKind.Zone : false;

        system.FindLaneRings(spawn.Transform.Translation, LaneSpawnRange, lanes);
        if (reverse && zone != null)
        {
            lanes.RemoveAll(lane => Zones.ClassifyPoint(zone.Zone, lane[0].Position) > 1.0f);
        }

        if (lanes.Count == 0)
        {
            return;
        }

        for (;;)
        {
            int laneIndex = GameRandom.ElementIndex(lanes);
            uint entryIndex = 0;
            int exitIndex = 0;

            while (laneIndex != -1 && !PickLaneEntry(system, lanes[laneIndex], spawn, reverse, ref entryIndex, ref exitIndex))
            {
                lanes.RemoveAt(laneIndex);
                laneIndex = GameRandom.ElementIndex(lanes);
            }

            if (laneIndex == -1)
            {
                entry = exit = ObjectId.None;
                return;
            }

            List<TradeLaneRing> lane = lanes[laneIndex];
            Vector entryPosition = default;
            Matrix3 entryOrientation = new Matrix3();
            Vector exitPosition = default;
            Matrix3 exitOrientation = new Matrix3();

            SpaceObjects.GetLocation(lane[(int)entryIndex].Ring, ref entryPosition, ref entryOrientation);
            entry = lane[(int)entryIndex].Ring;
            SpaceObjects.GetLocation(lane[exitIndex].Ring, ref exitPosition, ref exitOrientation);
            exit = lane[exitIndex].Ring;

            int size = lane.Count;
            int entryRing = (int)entryIndex;
            bool nearEnd = (exitIndex < entryRing && (entryRing == 1 || entryRing == 2)) ||
                (exitIndex > entryRing && (entryRing == size - 2 || entryRing == size - 3));

            PathDirection direction = Vector.Dot(exitPosition - entryPosition, entryOrientation.GetK()) < 0.0f
                ? PathDirection.Forward
                : PathDirection.Backward;
            float side = direction == PathDirection.Forward ? -distanceBehindRing : distanceBehindRing;
            Vector start = entryPosition + entryOrientation * new Vector(0.0f, 0.0f, side);
            float idle = system.GetLaneIdleTime(direction, entry);
            float gap = 0.0f;

            if ((!system.GetNearestLaneShip(direction, entry, start, ref gap) || global::System.Math.Abs((double)gap) > LaneShipGap) &&
                (!nearEnd || idle >= LaneIdleTime || idle < 0.0f))
            {
                orientation = entryOrientation;
                if (direction == PathDirection.Forward)
                {
                    position = entryPosition + entryOrientation * new Vector(0.0f, LaneSpawnOffset, side);
                }
                else
                {
                    orientation.SetI(-orientation.GetI());
                    orientation.SetK(-orientation.GetK());
                    position = entryPosition + entryOrientation * new Vector(0.0f, -LaneSpawnOffset, side);
                }
                return;
            }
            lanes.RemoveAt(laneIndex);
        }
    }

    internal const float MinLaneSpawnDistance = 5000.0f;
    internal const float LaneSpawnRange = 5000.0f;
    internal const float PlayerNearRange = 4000.0f;
    internal const float PlayerViewAngle = 70.0f;
    internal const float LaneShipGap = 15000.0f;
    internal const float LaneIdleTime = 7.0f;
    internal const float LaneSpawnOffset = 255.0f;

    internal static bool FindRingAway(List<TradeLaneRing> lane, uint index, PathDirection direction, in Vector position, ref uint found, ref int previous)
    {
        for (; index < (uint)lane.Count; index += (uint)(int)direction)
        {
            if ((direction == PathDirection.Forward && index > 0) ||
                (direction == PathDirection.Backward && index < (uint)(lane.Count - 1)))
            {
                if ((lane[(int)index].Position - position).Magnitude() > MinLaneSpawnDistance)
                {
                    found = index;
                    previous = (int)(found - (uint)(int)direction);
                    return true;
                }
            }
        }

        found = unchecked((uint)(-1));
        previous = -1;
        return false;
    }

    internal static bool IsHiddenFromPlayers(SystemInfo system, in Vector position)
    {
        float nearest = 0;

        return !(system.IsNearPlayer(position, PlayerNearRange, ref nearest) ||
            system.IsSeenByPlayer(position, PlayerNearRange, PlayerViewAngle) ||
            system.IsNearPlayerLaneEnd(position, PlayerNearRange));
    }

    internal static bool PickLaneEntry(SystemInfo system, List<TradeLaneRing> lane, SpawnLocation spawn, bool reverse, ref uint entry, ref int exit)
    {
        ref readonly Vector origin = ref spawn.Transform.Translation;
        float nearestDistance = -1.0f;
        int nearest = -1;
        int index = 0;

        for (; index < lane.Count; ++index)
        {
            float distance = (origin - lane[index].Position).MagnitudeSquared();

            if (nearestDistance == -1.0f || nearestDistance > distance)
            {
                nearest = index;
                nearestDistance = distance;
            }
            else if (nearestDistance < distance)
            {
                break;
            }
        }

        int last = lane.Count - 1;
        bool reversed = spawn.ZoneKind != SpawnZoneKind.Zone || (reverse && nearest != 0 && nearest != last);

        if (nearest == 0)
        {
            return FindRingAway(lane, 0, PathDirection.Forward, origin, ref entry, ref exit) &&
                reversed == IsHiddenFromPlayers(system, lane[0].Position);
        }
        if (nearest == last)
        {
            return FindRingAway(lane, (uint)nearest, PathDirection.Backward, origin, ref entry, ref exit) &&
                reversed == IsHiddenFromPlayers(system, lane[^1].Position);
        }

        PathDirection direction = GameRandom.Index(2) == 1 ? PathDirection.Forward : PathDirection.Backward;

        if (!FindRingAway(lane, (uint)nearest, direction, origin, ref entry, ref exit) &&
            !FindRingAway(lane, (uint)nearest, (PathDirection)(-(int)direction), origin, ref entry, ref exit))
        {
            return false;
        }

        ref readonly Vector end = ref exit > (int)entry ? ref lane[^1].Position : ref lane[0].Position;

        return reversed == IsHiddenFromPlayers(system, end);
    }
}
