
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Arrivals_cpp;

public static partial class Globals
{
    public static void SetNpcRoute(SystemInfo? system, MetaBehaviorRoute? route, NpcShipInfo? info)
    {
        MetaBehaviorParams @params = (MetaBehaviorParams)info!.behavior;
        bool wander = @params.type == MB_WANDER;
        VectorSet<uint> classes = info.members;
        uint affiliation = info.rep.@object!.get_affiliation();
        Vector anywhere = new Vector(0.0f, 0.0f, 0.0f);
        uint home = 0;
        uint destination = 0;

        if (route!.type == 2)
        {
            home = route.home;
            if (wander)
            {
                destination = home;
            }
            else if (route.patrol.path != null)
            {
                SystemPatrolPath path = route.patrol.path;
                int min = -1;
                int max = -1;

                if (path.usage.HasFlag(PathUsage.Trade))
                {
                    if (route.patrol.path_direction == 1)
                    {
                        min = route.patrol.path_start;
                    }
                    else
                    {
                        min = 0;
                        max = route.patrol.path_start;
                    }
                }

                destination = system!.pick_target(classes, ANY_REPUTATION, affiliation, home, path, min, max, 0.0f, ANY_TYPE);
                route.patrol.path_end = PickObjectPoint(path, destination, min, max, route.patrol.path_end);
                if (destination == 0)
                {
                    destination = home;
                }
            }
            else
            {
                destination = system!.pick_dock_target(classes, ANY_REPUTATION, affiliation, home, anywhere, -1.0f,
                    ROUTE_OBJECT_TYPES);
            }
        }
        else if (route.type == 1)
        {
            TradeLane? lane = null;
            Vector position = default;

            system!.find_trade_lane(route.ring, ref lane);
            switch (system.get_lane_direction(route.ring, route.ring2))
            {
            case -1:
                position = lane!.start;
                home = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, lane.end, LANE_BASE_RANGE,
                    ROUTE_OBJECT_TYPES);
                break;

            case 0:
                return;

            case 1:
                position = lane!.end;
                home = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, lane.start, LANE_BASE_RANGE,
                    ROUTE_OBJECT_TYPES);
                break;
            }

            if (wander)
            {
                if (home == 0)
                {
                    home = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, anywhere, -1.0f,
                        ROUTE_OBJECT_TYPES);
                }
                destination = home;
            }
            else
            {
                VectorSet<TradeLane?> lanes = new();

                system.find_lanes(position, LANE_BASE_RANGE, lanes);

                bool only_lane = lanes.Count == 1;

                if (RandomChance(0.5f) || only_lane)
                {
                    destination = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, home, position,
                        LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
                }

                lanes.Remove(lane);
                while (destination == 0 && lanes.Count != 0)
                {
                    int index = RandomIndex(lanes.Count);
                    TradeLane? near_lane = lanes[index];
                    bool start_nearer =
                        (near_lane!.start - position).MagnitudeSquared() < (near_lane.end - position).MagnitudeSquared();

                    destination = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, home,
                        start_nearer ? near_lane.end : near_lane.start, LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
                    lanes.RemoveAt(index);
                }
                if (destination == 0)
                {
                    destination = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, home, anywhere, -1.0f,
                        ROUTE_OBJECT_TYPES);
                }
                if (home == 0)
                {
                    home = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, destination, anywhere, -1.0f,
                        ROUTE_OBJECT_TYPES);
                }
            }
        }
        else
        {
            SystemPatrolPath? path = route.patrol.path;

            if (path != null)
            {
                int last = path.points.Count - 1;
                bool one_way = path.usage.HasFlag(PathUsage.Trade);
                bool forward = route.patrol.path_direction == 1;
                int start = route.patrol.path_start;
                int min = !one_way ? 0 : (forward ? start : 0);
                int max = !one_way ? last : (forward ? last : start);

                destination = system!.pick_target(classes, ANY_REPUTATION, affiliation, 0, path, min, max, 0.0f, ANY_TYPE);
                route.patrol.path_end = PickObjectPoint(path, destination, min, max, route.patrol.path_end);

                int home_min;
                int home_max;

                if (path.loop)
                {
                    home_min = start;
                    home_max = route.patrol.path_end;
                }
                else
                {
                    home_min = !one_way ? 0 : (forward ? 0 : start);
                    home_max = !one_way ? last : (forward ? start : last);
                }

                home = system.pick_target(classes, ANY_REPUTATION, affiliation, destination, path, home_min, home_max,
                    5000.0f, ANY_TYPE);
                if (home == 0)
                {
                    home = destination;
                }
            }
            else
            {
                if (RandomChance(0.5f))
                {
                    destination = system!.pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, info.position,
                        LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
                }
                if (destination == 0)
                {
                    destination = system!.pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, anywhere, -1.0f,
                        ROUTE_OBJECT_TYPES);
                }
                home = system!.pick_dock_target(classes, ANY_REPUTATION, affiliation, destination, anywhere, -1.0f,
                    ROUTE_OBJECT_TYPES);
            }

            if (wander)
            {
                if (home == 0)
                {
                    home = destination;
                }
                else if (destination == 0)
                {
                    destination = home;
                }
            }
        }

        @params.set_route(home, destination, info.rep.@object.get_rep());
    }

    public static void PlaceGroupSpawn(SpawnLocation? spawn, SystemInfo? system, SystemZone? zone, double max_distance, MetaBehaviorRoute? route, List<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn!.transform.Translation;
        List<SpawnObstacle> obstacles = new();
        List<SystemZone?> zones = new();

        if (zone != null)
        {
            zones.Add(zone);
        }
        CollectObstacles(spawn, system, obstacles, false);

        bool placed;
        Vector place = default;
        Vector target = default;

        SystemPatrolPath? path = ships[0].behavior.type == MB_PATROL_PATH && zone != null ? zone.get_path() : null;
        List<(uint start, uint end)> segments = new();

        if (path != null)
        {
            path.get_zone_segments(zone!.zone, segments);
        }

        if (segments.Count != 0)
        {
            obstacles.Add(new SpawnObstacle(origin, spawn.nearby ? 200.0f : PLAYER_CLEARANCE));

            (uint start, uint end) segment = segments[RandomIndex(segments.Count)];

            placed = FindPathSpawnPlace(obstacles, null, null, zones, (float)max_distance, origin,
                path!.points[(int)segment.start], path.points[(int)segment.end], ref place, ref target, ref route!.patrol.path_direction,
                system);
            if (placed)
            {
                route.patrol.path = path;
                route.patrol.path_start = (int)(route.patrol.path_direction == 1 ? segment.end : segment.start);
            }
        }
        else
        {
            float radius;
            Vector position;
            Vector toward;

            if (spawn.nearby)
            {
                radius = (float)(Globals.RandomFraction() * 1775.0 + 100.0);
                toward = position = origin;
                obstacles.Add(new SpawnObstacle(origin, 100.0f));
            }
            else
            {
                radius = (float)(Globals.RandomFraction() * 50.0 + 2500.0);
                position = origin + spawn.velocity * 5.0f;
                toward = origin + spawn.velocity * 7.0f;
                obstacles.Add(new SpawnObstacle(origin, PLAYER_CLEARANCE));
            }

            placed = FindOpenSpawnPlace(obstacles, null, null, zones, (float)max_distance, position, radius,
                toward, 2000.0f, 500.0f, ref place, ref target, system);
        }

        if (!placed)
        {
            return;
        }

        route.type = 7;
        ships[0].position = place;

        Matrix3 orientation = FacingOrientation(place, target);

        foreach (NpcShipInfo ship in ships)
        {
            ship.orientation = orientation;
        }

        AddFirstGoto(ships, target, ships[0].behavior.type == MB_PATROL_PATH ? 500.0f : 100.0f);
    }

    public static bool ArriveEncounter(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, double radius, bool[] methods, MetaBehaviorRoute arrival, uint affiliation, List<NpcShipInfo> ships)
    {
        List<bool> left = new(methods);

        if (spawn.nearby)
        {
            left[7] = true;
            if (ships[0].behavior == null || ships[0].behavior.type != MB_PATROL_PATH)
            {
                left[8] = true;
                left[1] = false;
            }
        }

        while (arrival.type == 0)
        {
            if (!left.Contains(true))
            {
                return false;
            }

            uint pick = (uint)GameRandom.Next(left.Count);

            while (!left[(int)(pick % (uint)left.Count)])
            {
                pick++;
            }

            switch (pick % (uint)left.Count)
            {
            case 7:
                PlaceGroupSpawn(spawn, system, zone, radius, arrival, ships);
                left[7] = false;
                break;

            case 8:
                ArriveCruise(spawn, system, zone, radius, arrival, ships);
                left[8] = false;
                break;

            case 2:
            case 3:
            case 4:
            case 5:
            case 6:
                ArriveDock(spawn, system, left, arrival, affiliation, ships);
                left[2] = left[3] = left[4] = left[5] = left[6] = false;
                break;

            case 1:
                ArriveLaunch(spawn, system, zone, arrival, ships);
                left[1] = false;
                break;
            }
        }
        return true;
    }
}

internal static partial class Arrivals_cpp
{
    internal const float PLAYER_CLEARANCE = 2500.0f;
    internal const ObjectType ROUTE_OBJECT_TYPES = OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_STATION | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_CAPITAL | OBJ_MINING;
    internal const float LANE_BASE_RANGE = 20000.0f;
    internal const int ANY_REPUTATION = -1;
    internal const ObjectType ANY_TYPE = OBJ_ALL;

    internal static void CollectObstacles(SpawnLocation spawn, SystemInfo? system, List<SpawnObstacle> obstacles, bool spawn_first)
    {
        if (spawn_first)
        {
            obstacles.AddRange(spawn.obstacles);
        }
        foreach (MPlayer? player in system!.get_players())
        {
            if (player!.ship != null && player.ship.get_id() != spawn.@object!.id)
            {
                obstacles.Add(new SpawnObstacle(player.ship.get_position(), PLAYER_CLEARANCE));
            }
        }
        if (!spawn_first)
        {
            obstacles.AddRange(spawn.obstacles);
        }
    }

    internal static Matrix3 FacingOrientation(in Vector place, in Vector target)
    {
        Vector back = place - target;

        back.Normalize();

        Vector right = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), back);

        right.Normalize();

        Vector up = Vector.Cross(back, right);

        up.Normalize();

        return new Matrix3(right.X, up.X, back.X, right.Y, up.Y, back.Y, right.Z, up.Z, back.Z);
    }

    internal static void AddFirstGoto(List<NpcShipInfo> ships, in Vector target, float range)
    {

        NewDirective(NPC_DIRECTIVE_GOTO_VEC, out NpcGotoDirective directive, 1);
        directive.set_target(target, range, -1.0f, 0, false, false);
        directive.op.keepMoving = true;
        ships[0].directives.Insert(0, directive);
    }

    internal static void ArriveCruise(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, double radius, MetaBehaviorRoute arrival, List<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn.transform.Translation;
        List<SpawnObstacle> obstacles = new();
        List<SystemZone?> zones = new();

        zones.Add(zone);
        CollectObstacles(spawn, system, obstacles, true);

        Vector start;
        Vector end;
        float distance;

        if (spawn.velocity.Magnitude() <= 5.0f)
        {
            start = origin;
            distance = (float)(Globals.RandomFraction() * 50.0 + 2500.0);
            end = origin;
        }
        else
        {
            Vector direction = spawn.velocity;

            direction.Normalize();
            start = origin + direction * (float)(spawn.velocity.Magnitude() * 2.5 + 2500.0);
            end = origin - direction * 5000.0f;

            Vector way = start - end;

            way.Normalize();

            Vector side = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), way);

            if (side.X == 0.0 && side.Y == 0.0 && side.Z == 0.0)
            {
                start = origin;
                distance = (float)(Globals.RandomFraction() * 50.0 + 2500.0);
            }
            else
            {
                side.Normalize();

                Vector offset = Vector.Cross(way, side);

                offset.Normalize();
                start += offset * 150.0f;
                distance = 45.0f;
            }
        }

        if (!spawn.nearby)
        {
            obstacles.Add(new SpawnObstacle(origin, PLAYER_CLEARANCE));
        }

        Vector position = default;
        Vector target = default;

        if (!FindOpenSpawnPlace(obstacles, null, null, zones, (float)radius, start, distance, end, 50.0f,
            50.0f, ref position, ref target, system))
        {
            return;
        }

        arrival.type = 8;
        ships[0].position = position;

        Vector back = position - target;

        back.Normalize();

        Vector right = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), back);

        right.Normalize();

        Vector up = Vector.Cross(back, right);

        up.Normalize();

        Matrix3 orientation = new Matrix3(right.X, up.X, back.X, right.Y, up.Y, back.Y, right.Z, up.Z, back.Z);

        foreach (NpcShipInfo ship in ships)
        {
            ship.orientation = orientation;
        }

        Vector above = Vector.Cross(back, right);

        above.Normalize();
        ships[0].position += above * 50.0f;
        AddFirstGoto(ships, target, 401.0f);
    }

    internal static void ArriveDock(SpawnLocation spawn, SystemInfo? system, List<bool> methods, MetaBehaviorRoute arrival, uint affiliation, List<NpcShipInfo> ships)
    {
        if (ships.Count != 1)
        {
            return;
        }

        ObjectType types = (methods[3] ? OBJ_DOCKING_RING : 0) | (methods[4] ? OBJ_JUMP_GATE : 0) |
            (methods[6] ? OBJ_CAPITAL : 0) | (methods[5] ? OBJ_STATION : 0);

        if (spawn.nearby)
        {
            types &= ~(OBJ_GATES | OBJ_DOCKING_RING);
        }

        VectorSet<uint> members = ships[0].members;
        bool usable = true;
        float radius = 0.0f;
        bool near_only = false;

        if (members.Contains(SHIPCLASS_CAN_USE_SMALL_MOORS) || members.Contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS) ||
            members.Contains(SHIPCLASS_CAN_USE_LARGE_MOORS))
        {
            radius = 4000.0f;
        }
        else if (members.Contains(SHIPCLASS_CAN_USE_BERTHS) && !spawn.nearby)
        {
            radius = DOCK_ARRIVAL_RANGE;
            near_only = true;
        }
        else if (!spawn.nearby && (types & OBJ_GATES) != 0)
        {
            radius = DOCK_ARRIVAL_RANGE;
            near_only = true;
        }
        else
        {
            usable = false;
        }

        ref readonly Vector origin = ref spawn.transform.Translation;
        float near_squared = DOCK_ARRIVAL_RANGE * DOCK_ARRIVAL_RANGE;
        float far_squared = 3500.0f * 3500.0f;
        List<SpawnObstacle> obstacles = new();
        bool found = false;

        arrival.home = 0;
        for (int tries = 0; tries < 3 && !found && usable; tries++)
        {
            arrival.home = system!.pick_dock_target(members, ANY_REPUTATION, affiliation, arrival.home, origin, radius,
                types);
            if (IsNullID(arrival.home))
            {
                continue;
            }

            Vector position = default;
            Matrix3 orientation = new Matrix3();

            Pub.SpaceObj.GetLocation(arrival.home, ref position, ref orientation);
            if (obstacles.Count == 0)
            {
                CollectObstacles(spawn, system, obstacles, true);
            }
            if (!CheckObstacles(position, obstacles, true, false))
            {
                continue;
            }

            float distance = (position - origin).MagnitudeSquared();

            if (near_only ? distance > near_squared : (spawn.nearby ? distance > far_squared : distance < far_squared))
            {
                continue;
            }
            arrival.type = 2;
            found = true;
        }
    }

    internal static void ArriveLaunch(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, MetaBehaviorRoute arrival, List<NpcShipInfo> ships)
    {
        float range = spawn.zone_kind != 2 ? 3750.0f : 0.0f;
        uint entry = 0;
        uint exit = 0;
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        FindLaneSpawn(system, zone, spawn, ref entry, ref exit, ref position, ref orientation, range);
        if (entry == 0)
        {
            return;
        }

        Vector entry_position = default;
        Matrix3 entry_orientation = new Matrix3();

        Pub.SpaceObj.GetLocation(entry, ref entry_position, ref entry_orientation);
        if (!CheckObstacles(entry_position, spawn.obstacles, true, false))
        {
            return;
        }

        arrival.ring = entry;
        arrival.ring2 = exit;
        arrival.type = 1;
        ships[0].position = position;
        ships[0].orientation = orientation;

        NpcInstantTradelaneDirective? directive = (NpcInstantTradelaneDirective?)CreateDirective(NPC_DIRECTIVE_INSTANT_TRADELANE);
        directive.set_target(entry, exit);
        ships[0].directives.Insert(0, directive);
    }

    internal static int PickObjectPoint(SystemPatrolPath? path, uint @object, int min, int max, int point)
    {
        List<int> points = new();
        List<int> inside = new();

        path!.get_object_points(@object, points);
        foreach (int index in points)
        {
            if (index >= min && index <= max)
            {
                inside.Add(index);
            }
        }

        int pick = RandomIndex(inside.Count);

        if (inside.Count != 0)
        {
            return inside[pick];
        }
        return points.Count != 0 ? points[^1] : point;
    }
}
