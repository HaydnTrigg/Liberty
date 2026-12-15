using System.Collections.Generic;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Space;

public static class NpcArrivals
{
    public static void SetNpcRoute(SystemInfo system, MetaBehaviorRoute route, NpcShipInfo info)
    {
        MetaBehaviorParameters parameters = (MetaBehaviorParameters)info.RequiredBehavior;
        bool wander = parameters.Type == MetaBehaviorType.Wander;
        VectorSet<uint> classes = info.Members;
        ReputationGroupId affiliation = info.Reputation.Required.GetAffiliation();
        Vector anywhere = new Vector(0.0f, 0.0f, 0.0f);
        ObjectId home = ObjectId.None;
        ObjectId destination = ObjectId.None;

        if (route.Type == ArrivalMethod.Object)
        {
            home = route.Home;
            if (wander)
            {
                destination = home;
            }
            else if (route.Patrol.Path != null)
            {
                SystemPatrolPath path = route.Patrol.Path;
                int min = -1;
                int max = -1;

                if (path.IsTradeRoute)
                {
                    if (route.Patrol.PathDirection == PathDirection.Forward)
                    {
                        min = route.Patrol.PathStart;
                    }
                    else
                    {
                        min = 0;
                        max = route.Patrol.PathStart;
                    }
                }

                destination = system.PickTarget(classes, affiliation, home, path, min, max, 0.0f, ObjectTypeSet.All);
                route.Patrol.PathEnd = PickObjectPoint(path, destination, min, max, route.Patrol.PathEnd);
                if (destination == ObjectId.None)
                {
                    destination = home;
                }
            }
            else
            {
                destination = system.PickDockTarget(classes, affiliation, home, anywhere, -1.0f,
                    s_routeObjectTypes);
            }
        }
        else if (route.Type == ArrivalMethod.TradeLane)
        {
            Vector position = default;

            PathDirection direction = system.GetLaneDirection(route.Ring, route.NextRing);
            if (direction == PathDirection.None)
            {
                return;
            }
            TradeLane lane = system.RequireTradeLane(route.Ring);
            switch (direction)
            {
            case PathDirection.Backward:
                position = lane.Start;
                home = system.PickDockTarget(classes, affiliation, ObjectId.None, lane.End, LaneBaseRange,
                    s_routeObjectTypes);
                break;

            case PathDirection.Forward:
                position = lane.End;
                home = system.PickDockTarget(classes, affiliation, ObjectId.None, lane.Start, LaneBaseRange,
                    s_routeObjectTypes);
                break;
            }

            if (wander)
            {
                if (home == ObjectId.None)
                {
                    home = system.PickDockTarget(classes, affiliation, ObjectId.None, anywhere, -1.0f,
                        s_routeObjectTypes);
                }
                destination = home;
            }
            else
            {
                VectorSet<TradeLane> lanes = new();

                system.FindLanes(position, LaneBaseRange, lanes);

                bool onlyLane = lanes.Count == 1;

                if (GameRandom.Chance(0.5f) || onlyLane)
                {
                    destination = system.PickDockTarget(classes, affiliation, home, position,
                        LaneBaseRange, s_routeObjectTypes);
                }

                lanes.Remove(lane);
                while (destination == ObjectId.None && lanes.Count != 0)
                {
                    int index = GameRandom.Index(lanes.Count);
                    TradeLane nearLane = lanes[index];
                    bool startNearer =
                        (nearLane.Start - position).MagnitudeSquared() < (nearLane.End - position).MagnitudeSquared();

                    destination = system.PickDockTarget(classes, affiliation, home,
                        startNearer ? nearLane.End : nearLane.Start, LaneBaseRange, s_routeObjectTypes);
                    lanes.RemoveAt(index);
                }
                if (destination == ObjectId.None)
                {
                    destination = system.PickDockTarget(classes, affiliation, home, anywhere, -1.0f,
                        s_routeObjectTypes);
                }
                if (home == ObjectId.None)
                {
                    home = system.PickDockTarget(classes, affiliation, destination, anywhere, -1.0f,
                        s_routeObjectTypes);
                }
            }
        }
        else
        {
            SystemPatrolPath? path = route.Patrol.Path;

            if (path != null)
            {
                int last = path.Points.Count - 1;
                bool oneWay = path.IsTradeRoute;
                bool forward = route.Patrol.PathDirection == PathDirection.Forward;
                int start = route.Patrol.PathStart;
                int min = !oneWay ? 0 : (forward ? start : 0);
                int max = !oneWay ? last : (forward ? last : start);

                destination = system.PickTarget(classes, affiliation, ObjectId.None, path, min, max, 0.0f, ObjectTypeSet.All);
                route.Patrol.PathEnd = PickObjectPoint(path, destination, min, max, route.Patrol.PathEnd);

                int homeMin;
                int homeMax;

                if (path.Loop)
                {
                    homeMin = start;
                    homeMax = route.Patrol.PathEnd;
                }
                else
                {
                    homeMin = !oneWay ? 0 : (forward ? 0 : start);
                    homeMax = !oneWay ? last : (forward ? start : last);
                }

                home = system.PickTarget(classes, affiliation, destination, path, homeMin, homeMax,
                    5000.0f, ObjectTypeSet.All);
                if (home == ObjectId.None)
                {
                    home = destination;
                }
            }
            else
            {
                if (GameRandom.Chance(0.5f))
                {
                    destination = system.PickDockTarget(classes, affiliation, ObjectId.None, info.Position,
                        LaneBaseRange, s_routeObjectTypes);
                }
                if (destination == ObjectId.None)
                {
                    destination = system.PickDockTarget(classes, affiliation, ObjectId.None, anywhere, -1.0f,
                        s_routeObjectTypes);
                }
                home = system.PickDockTarget(classes, affiliation, destination, anywhere, -1.0f,
                    s_routeObjectTypes);
            }

            if (wander)
            {
                if (home == ObjectId.None)
                {
                    home = destination;
                }
                else if (destination == ObjectId.None)
                {
                    destination = home;
                }
            }
        }

        parameters.SetRoute(home, destination, info.Reputation.Required.GetReputation());
    }

    public static void PlaceGroupSpawn(SpawnLocation spawn, SystemInfo system, SystemZone? zone, double maxDistance, MetaBehaviorRoute route, List<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn.Transform.Translation;
        List<SpawnObstacle> obstacles = new();
        List<SystemZone> zones = new();

        if (zone != null)
        {
            zones.Add(zone);
        }
        CollectObstacles(spawn, system, obstacles, false);

        bool placed;
        Vector place = default;
        Vector target = default;

        SystemPatrolPath? path = ships[0].RequiredBehavior.Type == MetaBehaviorType.PatrolPath && zone != null ? zone.GetPath() : null;
        List<(uint start, uint end)> segments = new();

        if (path != null && zone != null)
        {
            path.GetZoneSegments(zone.Zone, segments);
        }

        if (segments.Count != 0 && path != null)
        {
            obstacles.Add(new SpawnObstacle(origin, spawn.Nearby ? 200.0f : PlayerClearance));

            (uint start, uint end) segment = segments[GameRandom.Index(segments.Count)];

            placed = SpawnPlaces.FindPathSpawnPlace(obstacles, null, null, zones, (float)maxDistance, origin,
                path.Points[(int)segment.start], path.Points[(int)segment.end], ref place, ref target, ref route.Patrol.PathDirection,
                system);
            if (placed)
            {
                route.Patrol.Path = path;
                route.Patrol.PathStart = (int)(route.Patrol.PathDirection == PathDirection.Forward ? segment.end : segment.start);
            }
        }
        else
        {
            float radius;
            Vector position;
            Vector toward;

            if (spawn.Nearby)
            {
                radius = (float)(GameRandom.Fraction() * 1775.0 + 100.0);
                toward = position = origin;
                obstacles.Add(new SpawnObstacle(origin, 100.0f));
            }
            else
            {
                radius = (float)(GameRandom.Fraction() * 50.0 + 2500.0);
                position = origin + spawn.Velocity * 5.0f;
                toward = origin + spawn.Velocity * 7.0f;
                obstacles.Add(new SpawnObstacle(origin, PlayerClearance));
            }

            placed = SpawnPlaces.FindOpenSpawnPlace(obstacles, null, null, zones, (float)maxDistance, position, radius,
                toward, 2000.0f, 500.0f, ref place, ref target, system);
        }

        if (!placed)
        {
            return;
        }

        route.Type = ArrivalMethod.Cruise;
        ships[0].Position = place;

        Matrix3 orientation = FacingOrientation(place, target);

        foreach (NpcShipInfo ship in ships)
        {
            ship.Orientation = orientation;
        }

        AddFirstGoto(ships, target, ships[0].RequiredBehavior.Type == MetaBehaviorType.PatrolPath ? 500.0f : 100.0f);
    }

    public static bool ArriveEncounter(SpawnLocation spawn, SystemInfo system, SystemZone zone, double radius, IReadOnlySet<ArrivalMethod> methods, MetaBehaviorRoute arrival, ReputationGroupId affiliation, List<NpcShipInfo> ships)
    {
        HashSet<ArrivalMethod> methodsLeft = new(methods);

        if (spawn.Nearby)
        {
            methodsLeft.Add(ArrivalMethod.Cruise);
            if (ships[0].Behavior is not { Type: MetaBehaviorType.PatrolPath })
            {
                methodsLeft.Add(ArrivalMethod.Buzz);
                methodsLeft.Remove(ArrivalMethod.TradeLane);
            }
        }

        while (arrival.Type == ArrivalMethod.None)
        {
            if (methodsLeft.Count == 0)
            {
                return false;
            }

            ArrivalMethod method = (ArrivalMethod)GameRandom.Next((int)ArrivalMethod.Buzz + 1);

            while (!methodsLeft.Contains(method))
            {
                method = method == ArrivalMethod.Buzz ? ArrivalMethod.None : method + 1;
            }

            switch (method)
            {
            case ArrivalMethod.Cruise:
                PlaceGroupSpawn(spawn, system, zone, radius, arrival, ships);
                methodsLeft.Remove(ArrivalMethod.Cruise);
                break;

            case ArrivalMethod.Buzz:
                ArriveCruise(spawn, system, zone, radius, arrival, ships);
                methodsLeft.Remove(ArrivalMethod.Buzz);
                break;

            case ArrivalMethod.Object:
            case ArrivalMethod.DockingRing:
            case ArrivalMethod.JumpGate:
            case ArrivalMethod.Station:
            case ArrivalMethod.Capital:
                ArriveDock(spawn, system, methodsLeft, arrival, affiliation, ships);
                methodsLeft.ExceptWith([ArrivalMethod.Object, ArrivalMethod.DockingRing, ArrivalMethod.JumpGate, ArrivalMethod.Station, ArrivalMethod.Capital]);
                break;

            case ArrivalMethod.TradeLane:
                ArriveLaunch(spawn, system, zone, arrival, ships);
                methodsLeft.Remove(ArrivalMethod.TradeLane);
                break;
            }
        }
        return true;
    }

    internal const float PlayerClearance = 2500.0f;
    internal static readonly ObjectTypeSet s_routeObjectTypes = [ObjectType.DockingRing, ObjectType.JumpGate, ObjectType.Station, ObjectType.AirlockGate, ObjectType.JumpHole, ObjectType.Capital, ObjectType.Mining];
    internal const float LaneBaseRange = 20000.0f;
    internal static void CollectObstacles(SpawnLocation spawn, SystemInfo system, List<SpawnObstacle> obstacles, bool spawnFirst)
    {
        if (spawnFirst)
        {
            obstacles.AddRange(spawn.Obstacles);
        }
        foreach (ContentPlayer player in system.GetPlayers())
        {
            if (player.Ship != null && player.Ship.GetId() != spawn.PlayerShip.Id)
            {
                obstacles.Add(new SpawnObstacle(player.Ship.GetPosition(), PlayerClearance));
            }
        }
        if (!spawnFirst)
        {
            obstacles.AddRange(spawn.Obstacles);
        }
    }

    internal static Matrix3 FacingOrientation(in Vector place, in Vector target)
    {
        Vector back = place - target;

        back.Normalize();

        Vector right = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), back);

        right.Normalize();

        Vector upVector = Vector.Cross(back, right);

        upVector.Normalize();

        return new Matrix3(right.X, upVector.X, back.X, right.Y, upVector.Y, back.Y, right.Z, upVector.Z, back.Z);
    }

    internal static void AddFirstGoto(List<NpcShipInfo> ships, in Vector target, float range)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective directive, ShipAi.DirectivePriority.MayFight);
        directive.SetTarget(target, range, -1.0f, ObjectId.None, false, false);
        directive.Operation.KeepMoving = true;
        ships[0].Directives.Insert(0, directive);
    }

    internal static void ArriveCruise(SpawnLocation spawn, SystemInfo system, SystemZone zone, double radius, MetaBehaviorRoute arrival, List<NpcShipInfo> ships)
    {
        ref readonly Vector origin = ref spawn.Transform.Translation;
        List<SpawnObstacle> obstacles = new();
        List<SystemZone> zones = new();

        zones.Add(zone);
        CollectObstacles(spawn, system, obstacles, true);

        Vector start;
        Vector end;
        float distance;

        if (spawn.Velocity.Magnitude() <= 5.0f)
        {
            start = origin;
            distance = (float)(GameRandom.Fraction() * 50.0 + 2500.0);
            end = origin;
        }
        else
        {
            Vector direction = spawn.Velocity;

            direction.Normalize();
            start = origin + direction * (float)(spawn.Velocity.Magnitude() * 2.5 + 2500.0);
            end = origin - direction * 5000.0f;

            Vector way = start - end;

            way.Normalize();

            Vector side = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), way);

            if (side.X == 0.0 && side.Y == 0.0 && side.Z == 0.0)
            {
                start = origin;
                distance = (float)(GameRandom.Fraction() * 50.0 + 2500.0);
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

        if (!spawn.Nearby)
        {
            obstacles.Add(new SpawnObstacle(origin, PlayerClearance));
        }

        Vector position = default;
        Vector target = default;

        if (!SpawnPlaces.FindOpenSpawnPlace(obstacles, null, null, zones, (float)radius, start, distance, end, 50.0f,
            50.0f, ref position, ref target, system))
        {
            return;
        }

        arrival.Type = ArrivalMethod.Buzz;
        ships[0].Position = position;

        Vector back = position - target;

        back.Normalize();

        Vector right = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), back);

        right.Normalize();

        Vector upVector = Vector.Cross(back, right);

        upVector.Normalize();

        Matrix3 orientation = new Matrix3(right.X, upVector.X, back.X, right.Y, upVector.Y, back.Y, right.Z, upVector.Z, back.Z);

        foreach (NpcShipInfo ship in ships)
        {
            ship.Orientation = orientation;
        }

        Vector above = Vector.Cross(back, right);

        above.Normalize();
        ships[0].Position += above * 50.0f;
        AddFirstGoto(ships, target, 401.0f);
    }

    internal static void ArriveDock(SpawnLocation spawn, SystemInfo system, IReadOnlySet<ArrivalMethod> methods, MetaBehaviorRoute arrival, ReputationGroupId affiliation, List<NpcShipInfo> ships)
    {
        if (ships.Count != 1)
        {
            return;
        }

        ObjectTypeSet types =
        [
            methods.Contains(ArrivalMethod.DockingRing) ? ObjectType.DockingRing : ObjectType.None,
            methods.Contains(ArrivalMethod.JumpGate) ? ObjectType.JumpGate : ObjectType.None,
            methods.Contains(ArrivalMethod.Capital) ? ObjectType.Capital : ObjectType.None,
            methods.Contains(ArrivalMethod.Station) ? ObjectType.Station : ObjectType.None,
        ];

        if (spawn.Nearby)
        {
            types = types.Except(ObjectTypeSet.Gates).Except([ObjectType.DockingRing]);
        }

        VectorSet<uint> members = ships[0].Members;
        bool usable = true;
        float radius = 0.0f;
        bool nearOnly = false;

        if (members.Contains(ShipClasses.CanUseSmallMoors) || members.Contains(ShipClasses.CanUseMediumMoors) ||
            members.Contains(ShipClasses.CanUseLargeMoors))
        {
            radius = 4000.0f;
        }
        else if (members.Contains(ShipClasses.CanUseBerths) && !spawn.Nearby)
        {
            radius = NpcRanges.DockArrival;
            nearOnly = true;
        }
        else if (!spawn.Nearby && types.Overlaps(ObjectTypeSet.Gates))
        {
            radius = NpcRanges.DockArrival;
            nearOnly = true;
        }
        else
        {
            usable = false;
        }

        ref readonly Vector origin = ref spawn.Transform.Translation;
        float nearSquared = NpcRanges.DockArrival * NpcRanges.DockArrival;
        float farSquared = 3500.0f * 3500.0f;
        List<SpawnObstacle> obstacles = new();
        bool found = false;

        arrival.Home = ObjectId.None;
        for (int tries = 0; tries < 3 && !found && usable; tries++)
        {
            arrival.Home = system.PickDockTarget(members, affiliation, arrival.Home, origin, radius,
                types);
            if (!arrival.Home.IsValid)
            {
                continue;
            }

            Vector position = default;
            Matrix3 orientation = new Matrix3();

            SpaceObjects.GetLocation(arrival.Home, ref position, ref orientation);
            if (obstacles.Count == 0)
            {
                CollectObstacles(spawn, system, obstacles, true);
            }
            if (!SpawnPlaces.CheckObstacles(position, obstacles, true, false))
            {
                continue;
            }

            float distance = (position - origin).MagnitudeSquared();

            if (nearOnly ? distance > nearSquared : (spawn.Nearby ? distance > farSquared : distance < farSquared))
            {
                continue;
            }
            arrival.Type = ArrivalMethod.Object;
            found = true;
        }
    }

    internal static void ArriveLaunch(SpawnLocation spawn, SystemInfo system, SystemZone? zone, MetaBehaviorRoute arrival, List<NpcShipInfo> ships)
    {
        float range = spawn.ZoneKind != SpawnZoneKind.ZoneAhead ? 3750.0f : 0.0f;
        ObjectId entry = ObjectId.None;
        ObjectId exit = ObjectId.None;
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        LaneRingFinder.FindLaneSpawn(system, zone, spawn, ref entry, ref exit, ref position, ref orientation, range);
        if (entry == ObjectId.None)
        {
            return;
        }

        Vector entryPosition = default;
        Matrix3 entryOrientation = new Matrix3();

        SpaceObjects.GetLocation(entry, ref entryPosition, ref entryOrientation);
        if (!SpawnPlaces.CheckObstacles(entryPosition, spawn.Obstacles, true, false))
        {
            return;
        }

        arrival.Ring = entry;
        arrival.NextRing = exit;
        arrival.Type = ArrivalMethod.TradeLane;
        ships[0].Position = position;
        ships[0].Orientation = orientation;

        NpcInstantTradelaneDirective directive = new();
        directive.SetTarget(entry, exit);
        ships[0].Directives.Insert(0, directive);
    }

    internal static int PickObjectPoint(SystemPatrolPath path, ObjectId objectId, int min, int max, int fallbackPoint)
    {
        List<int> points = new();
        List<int> inside = new();

        path.GetObjectPoints(objectId, points);
        foreach (int index in points)
        {
            if (index >= min && index <= max)
            {
                inside.Add(index);
            }
        }

        int pick = GameRandom.Index(inside.Count);

        if (inside.Count != 0)
        {
            return inside[pick];
        }
        return points.Count != 0 ? points[^1] : fallbackPoint;
    }
}
