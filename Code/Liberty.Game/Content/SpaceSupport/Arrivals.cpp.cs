
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Arrivals_cpp;

public static partial class Globals
{
    public static void SetNpcRoute(SystemInfo? system, MetaBehaviorRoute? route, NpcShipInfo? info)
    {
        MetaBehaviorParams @params = (MetaBehaviorParams)info!.behavior.ptr!;
        bool wander = @params.type == MB_WANDER;
        VectorSet<uint> classes = info.members;
        uint affiliation = info.rep.ptr!.get_affiliation();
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

                if ((path.usage & PATH_ONE_WAY) != 0)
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

                bool only_lane = lanes.size() == 1;

                if (RandomChance(0.5f) || only_lane)
                {
                    destination = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, home, position,
                        LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
                }

                lanes.remove(lane);
                while (destination == 0 && !lanes.empty())
                {
                    int index = RandomIndex(lanes.size());
                    TradeLane? near_lane = lanes[index];
                    bool start_nearer =
                        (near_lane!.start - position).MagnitudeSquared() < (near_lane.end - position).MagnitudeSquared();

                    destination = system.pick_dock_target(classes, ANY_REPUTATION, affiliation, home,
                        start_nearer ? near_lane.end : near_lane.start, LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
                    lanes.erase(lanes.begin() + index);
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
                int last = path.points.size() - 1;
                bool one_way = (path.usage & PATH_ONE_WAY) != 0;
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

        @params.set_route(home, destination, info.members, info.rep.ptr.get_rep());
    }

    public static bool PlaceGroupSpawn(SpawnLocation? spawn, SystemInfo? system, SystemZone? zone, double max_distance, MetaBehaviorRoute? route, StdList<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn!.transform.Translation;
        StdVector<SpawnObstacle> obstacles = new(() => new SpawnObstacle());
        StdVector<SystemZone?> zones = new();

        if (zone != null)
        {
            zones.push_back(zone);
        }
        CollectObstacles(spawn, system, obstacles, false);

        bool placed;
        Vector place = default;
        Vector target = default;

        SystemPatrolPath? path = ships.front().behavior.ptr!.type == MB_PATROL_PATH && zone != null ? zone.get_path() : null;
        StdVector<StdPair<uint, uint>> segments = new();

        if (path != null)
        {
            path.get_zone_segments(zone!.zone, segments);
        }

        if (!segments.empty())
        {
            obstacles.push_back(new SpawnObstacle(origin, spawn.flag ? 200.0f : PLAYER_CLEARANCE));

            ref readonly StdPair<uint, uint> segment = ref segments[RandomIndex(segments.size())];

            placed = FindPathSpawnPlace(obstacles, null, null, zones, (float)max_distance, origin,
                path!.points[(int)segment.first], path.points[(int)segment.second], ref place, ref target, ref route!.patrol.path_direction,
                system);
            if (placed)
            {
                route.patrol.path = path;
                route.patrol.path_start = (int)(route.patrol.path_direction == 1 ? segment.second : segment.first);
            }
        }
        else
        {
            float radius;
            Vector position;
            Vector toward;

            if (spawn.flag)
            {
                radius = (float)(Globals.RandomFraction() * 1775.0 + 100.0);
                toward = position = origin;
                obstacles.push_back(new SpawnObstacle(origin, 100.0f));
            }
            else
            {
                radius = (float)(Globals.RandomFraction() * 50.0 + 2500.0);
                position = origin + spawn.velocity * 5.0f;
                toward = origin + spawn.velocity * 7.0f;
                obstacles.push_back(new SpawnObstacle(origin, PLAYER_CLEARANCE));
            }

            placed = FindOpenSpawnPlace(obstacles, null, null, zones, (float)max_distance, position, radius,
                toward, 2000.0f, 500.0f, ref place, ref target, system);
        }

        if (!placed)
        {
            return false;
        }

        route!.patrol.start = place;
        route.type = 7;
        route.patrol.target = target;
        ships.front().position = place;

        Matrix3 orientation = FacingOrientation(place, target);

        foreach (NpcShipInfo ship in ships)
        {
            ship.orientation = orientation;
        }

        AddFirstGoto(ships, target, ships.front().behavior.ptr!.type == MB_PATROL_PATH ? 500.0f : 100.0f);
        return true;
    }

    public static bool ArriveEncounter(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, double radius, StdVector<bool> methods, MetaBehaviorRoute arrival, uint affiliation, StdList<NpcShipInfo> ships)
    {
        StdVector<bool> left = methods.Clone();

        if (spawn.flag)
        {
            left[7] = true;
            if (ships.front().behavior.ptr == null || ships.front().behavior.ptr.type != MB_PATROL_PATH)
            {
                left[8] = true;
                left[1] = false;
            }
        }

        while (arrival.type == 0)
        {
            if (Std.find(left.begin(), left.end(), true) == left.end())
            {
                return false;
            }

            uint pick = (uint)(left.size() * CRuntime.rand() / 32768);

            while (!left[(int)(pick % (uint)left.size())])
            {
                pick++;
            }

            switch (pick % (uint)left.size())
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
    internal const uint ROUTE_OBJECT_TYPES = 6294880;
    internal const float LANE_BASE_RANGE = 20000.0f;
    internal const int ANY_REPUTATION = -1;
    internal const uint ANY_TYPE = 4294967295;
    internal const uint PATH_ONE_WAY = 0x10;

    internal static void CollectObstacles(SpawnLocation spawn, SystemInfo? system, StdVector<SpawnObstacle> obstacles, bool spawn_first)
    {
        if (spawn_first)
        {
            obstacles.insert(obstacles.end(), spawn.obstacles.CloneDeep().data());
        }
        foreach (MPlayer? player in system!.get_players())
        {
            if (player!.ship != null && player.ship.get_id() != spawn.@object!.id)
            {
                obstacles.push_back(new SpawnObstacle(player.ship.get_position(), PLAYER_CLEARANCE));
            }
        }
        if (!spawn_first)
        {
            obstacles.insert(obstacles.end(), spawn.obstacles.CloneDeep().data());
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

    internal static void AddFirstGoto(StdList<NpcShipInfo> ships, in Vector target, float range)
    {
        using global::Liberty.Game.Runtime.ComPtr<NpcGotoDirective> directive = new();

        NewDirective(NPC_DIRECTIVE_GOTO_VEC, directive, 1);
        directive.ptr!.set_target(target, range, -1.0f, 0, false, false);
        directive.ptr.op.keepMoving = true;
        ships.front().directives.add_front(directive.ptr);
    }

    internal static bool ArriveCruise(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, double radius, MetaBehaviorRoute arrival, StdList<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn.transform.Translation;
        StdVector<SpawnObstacle> obstacles = new(() => new SpawnObstacle());
        StdVector<SystemZone?> zones = new();

        zones.push_back(zone);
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

        if (!spawn.flag)
        {
            obstacles.push_back(new SpawnObstacle(origin, PLAYER_CLEARANCE));
        }

        Vector position = default;
        Vector target = default;

        if (!FindOpenSpawnPlace(obstacles, null, null, zones, (float)radius, start, distance, end, 50.0f,
            50.0f, ref position, ref target, system))
        {
            return false;
        }

        arrival.type = 8;
        arrival.patrol.start = position;
        arrival.patrol.target = target;
        ships.front().position = position;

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
        ships.front().position += above * 50.0f;
        AddFirstGoto(ships, target, 401.0f);
        return true;
    }

    internal static bool ArriveDock(SpawnLocation spawn, SystemInfo? system, StdVector<bool> methods, MetaBehaviorRoute arrival, uint affiliation, StdList<NpcShipInfo> ships)
    {
        if (ships.size() != 1)
        {
            return false;
        }

        uint types = (methods[3] ? OBJ_DOCKING_RING : 0) | (methods[4] ? OBJ_JUMP_GATE : 0) |
            (methods[6] ? OBJ_CAPITAL : 0) | (methods[5] ? OBJ_STATION : 0);

        if (spawn.flag)
        {
            types &= ~(OBJ_GATES | OBJ_DOCKING_RING);
        }

        VectorSet<uint> members = ships.front().members;
        bool usable = true;
        float radius = 0.0f;
        bool near_only = false;

        if (members.contains(SHIPCLASS_CAN_USE_SMALL_MOORS) || members.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS) ||
            members.contains(SHIPCLASS_CAN_USE_LARGE_MOORS))
        {
            radius = 4000.0f;
        }
        else if (members.contains(SHIPCLASS_CAN_USE_BERTHS) && !spawn.flag)
        {
            radius = g_dock_arrival_range;
            near_only = true;
        }
        else if (!spawn.flag && (types & OBJ_GATES) != 0)
        {
            radius = g_dock_arrival_range;
            near_only = true;
        }
        else
        {
            usable = false;
        }

        ref readonly Vector origin = ref spawn.transform.Translation;
        float near_squared = g_dock_arrival_range * g_dock_arrival_range;
        float far_squared = 3500.0f * 3500.0f;
        StdVector<SpawnObstacle> obstacles = new(() => new SpawnObstacle());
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
            if (obstacles.empty())
            {
                CollectObstacles(spawn, system, obstacles, true);
            }
            if (!CheckObstacles(position, obstacles, true, false))
            {
                continue;
            }

            float distance = (position - origin).MagnitudeSquared();

            if (near_only ? distance > near_squared : (spawn.flag ? distance > far_squared : distance < far_squared))
            {
                continue;
            }
            arrival.type = 2;
            found = true;
        }
        return found;
    }

    internal static bool ArriveLaunch(SpawnLocation spawn, SystemInfo? system, SystemZone? zone, MetaBehaviorRoute arrival, StdList<NpcShipInfo> ships)
    {
        float range = spawn.zone_kind != 2 ? 3750.0f : 0.0f;
        uint entry = 0;
        uint exit = 0;
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        FindLaneSpawn(system, zone, spawn, ref entry, ref exit, ref position, ref orientation, range);
        if (entry == 0)
        {
            return false;
        }

        Vector entry_position = default;
        Matrix3 entry_orientation = new Matrix3();

        Pub.SpaceObj.GetLocation(entry, ref entry_position, ref entry_orientation);
        if (!CheckObstacles(entry_position, spawn.obstacles, true, false))
        {
            return false;
        }

        arrival.ring = entry;
        arrival.ring2 = exit;
        arrival.type = 1;
        ships.front().position = position;
        ships.front().orientation = orientation;

        using global::Liberty.Game.Runtime.ComPtr<NpcInstantTradelaneDirective> directive = new();

        ref NpcInstantTradelaneDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(NPC_DIRECTIVE_INSTANT_TRADELANE, ref created);
        slot = (NpcInstantTradelaneDirective?)created;
        directive.ptr!.set_target(entry, range, exit);
        ships.front().directives.add_front(directive.ptr);
        return true;
    }

    internal static int PickObjectPoint(SystemPatrolPath? path, uint @object, int min, int max, int point)
    {
        StdVector<int> points = new();
        StdVector<int> inside = new();

        path!.get_object_points(@object, points);
        foreach (int index in points)
        {
            if (index >= min && index <= max)
            {
                inside.push_back(index);
            }
        }

        int pick = RandomIndex(inside.size());

        if (!inside.empty())
        {
            return inside[pick];
        }
        return !points.empty() ? points.back() : point;
    }
}
