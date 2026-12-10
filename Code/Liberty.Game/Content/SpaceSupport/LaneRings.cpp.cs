
namespace Liberty.Game.Content;
using static Liberty.Game.Content.LaneRings_cpp;

public partial class SpawnLocation
{
    public SpawnLocation(bool nearby, uint zone_kind, uint controller, ObjDistance? @object, Transform transform, Vector velocity, StdVector<SpawnObstacle> obstacles)
    {
        this.nearby = nearby;
        this.zone_kind = zone_kind;
        this.controller = controller;
        this.@object = @object;
        this.transform = transform;
        this.velocity = velocity;
        this.obstacles.CopyFromDeep(obstacles);
    }
}

public static partial class Globals
{
    public static TradeLaneRing FindNearestLaneRing(SystemInfo? system, in Vector position)
    {
        StdVector<TradeLane> lanes = system!.get_trade_lanes();
        TradeLaneRing nearest = new();
        float nearest_distance = -1.0f;

        for (StdVector<TradeLane>.Iterator it = lanes.begin(); it != lanes.end(); ++it)
        {
            TradeLaneRing ring = FindNearestRing(position, it.Value.rings, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
            float distance = (ring.position - position).MagnitudeSquared();

            if (nearest_distance == -1.0f || distance < nearest_distance)
            {
                nearest_distance = distance;
                nearest.CopyFrom(ring);
            }
        }
        return nearest;
    }

    public static TradeLaneRing FindNearestLaneEnd(SystemInfo? system, in Vector position)
    {
        StdVector<TradeLane> lanes = system!.get_trade_lanes();
        TradeLaneRing nearest = new();
        float nearest_distance = -1.0f;

        for (StdVector<TradeLane>.Iterator it = lanes.begin(); it != lanes.end(); ++it)
        {
            TradeLaneRing first = it.Value.rings.front();
            TradeLaneRing last = it.Value.rings.back();
            float first_distance = (first.position - position).MagnitudeSquared();
            float last_distance = (last.position - position).MagnitudeSquared();

            if (nearest_distance == -1.0f || first_distance < nearest_distance)
            {
                nearest_distance = first_distance;
                nearest.CopyFrom(first);
            }
            if (last_distance < nearest_distance)
            {
                nearest_distance = last_distance;
                nearest.CopyFrom(last);
            }
        }
        return nearest;
    }

    public static TradeLaneRing FindNearestRing(in Vector position, StdVector<TradeLaneRing> rings, in Vector destination)
    {
        TradeLaneRing nearest = new();
        float nearest_distance = -1.0f;
        TradeLaneRing between = new();
        float between_distance = -1.0f;

        for (StdVector<TradeLaneRing>.Iterator it = rings.begin(); it != rings.end(); ++it)
        {
            float distance = (it.Value.position - position).MagnitudeSquared();

            if (distance < nearest_distance || nearest_distance == -1.0f)
            {
                nearest.CopyFrom(it.Value);
                nearest_distance = distance;
            }

            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in destination))
            {
                Vector normal = it.Value.transform.Orientation * new Vector(0.0f, 0.0f, -1.0f);
                float length = normal.Magnitude();

                normal.X /= length;
                normal.Y /= length;
                normal.Z /= length;

                float plane = -Vector.Dot(normal, it.Value.position);

                if ((Vector.Dot(normal, destination) + plane) * (Vector.Dot(normal, position) + plane) < 0.0f &&
                    (distance < between_distance || between_distance == -1.0f))
                {
                    between.CopyFrom(it.Value);
                    between_distance = distance;
                }
            }
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in destination) && !IsNullID(between.ring))
        {
            nearest.CopyFrom(between);
        }
        return nearest;
    }

    public static void GetLaneOfRing(SystemInfo? system, uint ring, TradeLaneRings lane)
    {
        StdVector<TradeLane> lanes = system!.get_trade_lanes();

        for (StdVector<TradeLane>.Iterator it = lanes.begin(); it != lanes.end(); ++it)
        {
            for (StdVector<TradeLaneRing>.Iterator r = it.Value.rings.begin(); r != it.Value.rings.end(); ++r)
            {
                if (r.Value.ring == ring)
                {
                    lane.CopyFrom(it.Value.rings);
                    return;
                }
            }
        }
    }

    public static void GetLaneRing(SystemInfo? system, uint ring, TradeLaneRing result)
    {
        TradeLaneRings lane = new();

        GetLaneOfRing(system, ring, lane);
        for (StdVector<TradeLaneRing>.Iterator it = lane.begin(); it != lane.end(); ++it)
        {
            if (it.Value.ring == ring)
            {
                result.CopyFrom(it.Value);
                break;
            }
        }
    }

    public static void FindLaneSpawn(SystemInfo? system, SystemZone? zone, SpawnLocation? spawn, ref uint entry, ref uint exit, ref Vector position, ref Matrix3 orientation, float distance)
    {
        VectorSet<TradeLaneRings> lanes = new();

        entry = 0;

        bool reverse = zone != null ? zone.trade_lane && spawn!.zone_kind == 0 : false;

        system!.find_lane_rings(spawn!.transform.Translation, LANE_SPAWN_RANGE, lanes);
        if (reverse)
        {
            for (StdVector<TradeLaneRings>.Iterator it = lanes.begin(); it != lanes.end();)
            {
                if (Pub.Zone.ClassifyPoint(zone!.zone, it.Value.front().position) > 1.0f)
                {
                    it = lanes.erase(it);
                }
                else
                {
                    ++it;
                }
            }
        }

        if (lanes.empty())
        {
            return;
        }

        for (;;)
        {
            StdVector<TradeLaneRings>.Iterator it = RandomElement(ref lanes);
            uint entry_index = 0;
            int exit_index = 0;

            while (it != lanes.end() && !PickLaneEntry(system, it.Value, spawn, reverse, ref entry_index, ref exit_index))
            {
                lanes.erase(it);
                it = RandomElement(ref lanes);
            }

            if (it == lanes.end())
            {
                entry = exit = 0;
                return;
            }

            StdVector<TradeLaneRing> lane = it.Value;
            Vector entry_position = default;
            Matrix3 entry_orientation = new Matrix3();
            Vector exit_position = default;
            Matrix3 exit_orientation = new Matrix3();

            Pub.SpaceObj.GetLocation(lane[(int)entry_index].ring, ref entry_position, ref entry_orientation);
            entry = lane[(int)entry_index].ring;
            Pub.SpaceObj.GetLocation(lane[exit_index].ring, ref exit_position, ref exit_orientation);
            exit = lane[exit_index].ring;

            int size = lane.size();
            int entry_ring = (int)entry_index;
            bool near_end = (exit_index < entry_ring && (entry_ring == 1 || entry_ring == 2)) ||
                (exit_index > entry_ring && (entry_ring == size - 2 || entry_ring == size - 3));

            int direction = Vector.Dot(exit_position - entry_position, entry_orientation.GetK()) < 0.0f ? 1 : -1;
            float side = direction == 1 ? -distance : distance;
            Vector start = entry_position + entry_orientation * new Vector(0.0f, 0.0f, side);
            float idle = system.get_lane_idle_time(direction, entry);
            float gap = 0.0f;

            if ((!system.get_nearest_lane_ship(direction, entry, start, ref gap) || global::System.Math.Abs((double)gap) > LANE_SHIP_GAP) &&
                (!near_end || idle >= LANE_IDLE_TIME || idle < 0.0f))
            {
                orientation = entry_orientation;
                if (direction == 1)
                {
                    position = entry_position + entry_orientation * new Vector(0.0f, LANE_SPAWN_OFFSET, side);
                }
                else
                {
                    orientation.SetI(-orientation.GetI());
                    orientation.SetK(-orientation.GetK());
                    position = entry_position + entry_orientation * new Vector(0.0f, -LANE_SPAWN_OFFSET, side);
                }
                return;
            }
            lanes.erase(it);
        }
    }
}

internal static partial class LaneRings_cpp
{
    internal const float MIN_LANE_SPAWN_DISTANCE = 5000.0f;
    internal const float LANE_SPAWN_RANGE = 5000.0f;
    internal const float PLAYER_NEAR_RANGE = 4000.0f;
    internal const float PLAYER_VIEW_ANGLE = 70.0f;
    internal const float LANE_SHIP_GAP = 15000.0f;
    internal const float LANE_IDLE_TIME = 7.0f;
    internal const float LANE_SPAWN_OFFSET = 255.0f;

    internal static bool FindRingAway(StdVector<TradeLaneRing> lane, uint index, int direction, in Vector position, ref uint found, ref int previous)
    {
        for (; index < (uint)lane.size(); index += (uint)direction)
        {
            if ((direction == 1 && index > 0) || (direction == -1 && index < (uint)(lane.size() - 1)))
            {
                if ((lane[(int)index].position - position).Magnitude() > MIN_LANE_SPAWN_DISTANCE)
                {
                    found = index;
                    previous = (int)(found - (uint)direction);
                    return true;
                }
            }
        }

        found = unchecked((uint)(-1));
        previous = -1;
        return false;
    }

    internal static bool IsHiddenFromPlayers(SystemInfo? system, in Vector position)
    {
        float nearest = 0;

        return !(system!.is_near_player(position, PLAYER_NEAR_RANGE, ref nearest) ||
            system.is_seen_by_player(position, PLAYER_NEAR_RANGE, PLAYER_VIEW_ANGLE) ||
            system.is_near_player_lane_end(position, PLAYER_NEAR_RANGE));
    }

    internal static bool PickLaneEntry(SystemInfo? system, StdVector<TradeLaneRing> lane, SpawnLocation? spawn, bool reverse, ref uint entry, ref int exit)
    {
        ref readonly Vector origin = ref spawn!.transform.Translation;
        float nearest_distance = -1.0f;
        int nearest = -1;
        int index = 0;

        for (StdVector<TradeLaneRing>.Iterator it = lane.begin(); it != lane.end(); ++it, ++index)
        {
            float distance = (origin - it.Value.position).MagnitudeSquared();

            if (nearest_distance == -1.0f || nearest_distance > distance)
            {
                nearest = index;
                nearest_distance = distance;
            }
            else if (nearest_distance < distance)
            {
                break;
            }
        }

        int last = lane.size() - 1;
        bool reversed = spawn.zone_kind != 0 || (reverse && nearest != 0 && nearest != last);

        if (nearest == 0)
        {
            return FindRingAway(lane, 0, 1, origin, ref entry, ref exit) &&
                reversed == IsHiddenFromPlayers(system, lane.front().position);
        }
        if (nearest == last)
        {
            return FindRingAway(lane, (uint)nearest, -1, origin, ref entry, ref exit) &&
                reversed == IsHiddenFromPlayers(system, lane.back().position);
        }

        int direction = RandomIndex(2) == 1 ? 1 : -1;

        if (!FindRingAway(lane, (uint)nearest, direction, origin, ref entry, ref exit) &&
            !FindRingAway(lane, (uint)nearest, -direction, origin, ref entry, ref exit))
        {
            return false;
        }

        ref readonly Vector end = ref exit > (int)entry ? ref lane.back().position : ref lane.front().position;

        return reversed == IsHiddenFromPlayers(system, end);
    }
}
