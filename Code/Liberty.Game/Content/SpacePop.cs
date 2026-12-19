using System;
using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using Liberty.Platform;

namespace Liberty.Game.Content;

public class SpacePop : ContentObject
{
    public const string Name = "SpacePop";

    public SpacePop(uint id)
    {
        ContentModule.Current._spacePopController = id;
        Controllers.SetHeartbeatInterval(ContentModule.Current._spacePopController, 3.0f);
    }

    public void PopulateAt(SystemInfo system, PlayerShip? ship, in Vector position)
    {
        if (InObstacle(system.GetId(), position))
        {
            return;
        }

        List<SystemZone> zones = new();
        List<SystemZone> fields = new();
        List<SystemZone> zonesAhead = new();
        Transform place = new Transform(position);
        bool empty = false;
        GetZonesAt(system, place, zones, fields, zonesAhead, ref empty);
        if (!empty)
        {
            PopulateZones(system, ship, place, zones, fields);
        }
    }

    public void PopulateLane(SystemInfo system, TradeLane lane, int ringIndex, PlayerShip? ship)
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        SpaceObjects.GetLocation(lane.Rings[ringIndex].Ring, ref position, ref orientation);

        Vector previous = default;
        Matrix3 previousOrientation = new Matrix3();
        SpaceObjects.GetLocation(lane.Rings[ringIndex == 0 ? 1 : ringIndex - 1].Ring, ref previous, ref previousOrientation);

        Vector direction = position - previous;
        direction.Normalize();
        PopulateAt(system, ship, direction * 1200.0f + position);
    }

    public void Populate()
    {
        foreach (KeyValuePair<ClientId, ContentPlayer> entry in ContentModule.Current._players)
        {
            PlayerShip? ship = entry.Value.Ship;
            if (ship == null || ship.InTradeLane())
            {
                continue;
            }

            SystemInfo system = entry.Value.RequiredSystem;
            Transform place = ship.GetTransform();
            Vector velocity = default;
            Vector angularVelocity = default;
            ship.GetMotion(ref velocity, ref angularVelocity);

            List<SystemZone> zones = new();
            List<SystemZone> fields = new();
            List<SystemZone> zonesAhead = new();
            bool empty = false;
            GetZonesAt(system, place, zones, fields, zonesAhead, ref empty);
            if (!empty)
            {
                if (!GameApi.SinglePlayer())
                {
                    zonesAhead.Clear();
                }
                PopulateMoving(system, ship, place, velocity, zones, fields, zonesAhead);
            }
        }
    }

    public void PopulateMoving(SystemInfo system, PlayerShip ship, in Transform place, in Vector velocity, List<SystemZone> zones, List<SystemZone> fields, List<SystemZone> zonesAhead)
    {
        uint density = 0;
        foreach (SystemZone zone in zones)
        {
            if (zone.Population.Density > density)
            {
                density = zone.Population.Density;
            }
        }
        foreach (SystemZone fieldZone in fields)
        {
            uint fieldShareDensity = (uint)FloatToLong(fieldZone.Population.Density * FieldShare);
            if (fieldShareDensity > density)
            {
                density = fieldShareDensity;
            }
        }

        float time = (float)GameSupport.GetGameTime();
        List<SpawnObstacle> obstacles = GetEncounterZones(system.GetId());
        if (!SpawnPlaces.CheckObstacles(place.Translation, obstacles, true, false))
        {
            return;
        }

        int spawned = 0;
        for (int index = 0; index < zones.Count && spawned == 0; index++)
        {
            SpawnLocation location = new SpawnLocation(false, SpawnZoneKind.Zone, ContentModule.Current._spacePopController, ship, place, velocity, obstacles);
            spawned = zones[index].Population.Spawn(location, time, 1.0f, density);
        }

        for (int index = 0; index < fields.Count && spawned == 0; index++)
        {
            SpawnLocation location = new SpawnLocation(false, SpawnZoneKind.Field, ContentModule.Current._spacePopController, ship, place, velocity, obstacles);
            spawned = fields[index].Population.Spawn(location, time, 1.0f, density);
        }

        for (int index = 0; index < zonesAhead.Count && spawned == 0; index++)
        {
            ZonePopulation population = zonesAhead[index].Population;
            SpawnLocation location = new SpawnLocation(false, SpawnZoneKind.ZoneAhead, ContentModule.Current._spacePopController, ship,
                new Transform(place.RotateTranslate(new Vector(0.0f, 0.0f, SpawnRange * -2.0f))), new Vector(0.0f, 0.0f, 0.0f),
                obstacles);
            uint aheadDensity = (uint)FloatToLong(population.Density * AheadShare);
            spawned = population.Spawn(location, time, 1.0f, aheadDensity);
        }
    }

    public void PopulateZones(SystemInfo system, PlayerShip? ship, in Transform place, List<SystemZone> zones, List<SystemZone> fields)
    {
        uint density = 0;
        foreach (SystemZone zone in zones)
        {
            if (zone.Population.Density > density)
            {
                density = zone.Population.Density;
            }
        }
        foreach (SystemZone fieldZone in fields)
        {
            uint fieldShareDensity = (uint)FloatToLong(fieldZone.Population.Density * FieldShare);
            if (fieldShareDensity > density)
            {
                density = fieldShareDensity;
            }
        }

        int most = (int)density;
        if (!GameApi.SinglePlayer())
        {
            most = (int)density - NpcGroups.CountShipsInView(system, place, NpcRanges.DensityMultiplayer, 0.0f, default);
        }

        List<float> zoneShares = new();
        List<float> fieldShares = new();
        GetZoneShares(zones, fields, zoneShares, fieldShares);

        float time = (float)GameSupport.GetGameTime();
        List<SpawnObstacle> obstacles = GetEncounterZones(system.GetId());
        if (!SpawnPlaces.CheckObstacles(place.Translation, obstacles, true, false))
        {
            return;
        }

        int spawned = 0;
        Transform placeCopy = place;
        void SpawnShare(SystemZone zone, float zoneShare)
        {
            SpawnLocation location = new SpawnLocation(true, SpawnZoneKind.Zone, ContentModule.Current._spacePopController, ship, placeCopy, new Vector(0.0f, 0.0f, 0.0f), obstacles);
            float share = zoneShare == 0.0f ? -1.0f : zoneShare;
            float ships = most * share;
            if (ships <= 0.0f)
            {
                return;
            }
            if (ships < 1.0f)
            {
                ships = 1.0f;
            }

            uint maximumShips = (uint)FloatToInt(ships);
            int count = 0;
            int created;
            do
            {
                created = zone.Population.SpawnShips(location, time, maximumShips);
                count += created;
                if (ship != null)
                {
                    ship.Update(0.0f);
                }
            }
            while (created != 0 && count < ships);
            spawned += count;
        }

        for (uint zoneIndex = 0; zoneIndex < (uint)zones.Count && spawned < most; zoneIndex++)
        {
            SpawnShare(zones[(int)zoneIndex], zoneShares[(int)zoneIndex]);
        }
        for (uint fieldIndex = 0; fieldIndex < (uint)fields.Count && spawned < most; fieldIndex++)
        {
            SpawnShare(fields[(int)fieldIndex], fieldShares[(int)fieldIndex]);
        }
    }

    public override void HandleMessage(ControllerMessage message)
    {
        switch (message)
        {
            case HeartbeatMessage:
                if (Populating())
                {
                    Populate();
                }
                break;

            case SystemEnterMessage enter:
                if (Populating())
                {
                    ContentPlayer? player = ContentPlayer.Find(enter.Client);
                    if (player != null && player.Ship != null && enter.FromSystem != SystemId.None)
                    {
                        PopulateAt(player.RequiredSystem, player.Ship, enter.Position);
                    }
                }
                break;

            case PlayerLaunchedMessage launched:
                if (Populating())
                {
                    ContentPlayer? player = ContentPlayer.Find(launched.Client);
                    if (player == null || player.Ship == null)
                    {
                        break;
                    }
                    Vector position = player.Ship.GetPosition();
                    PopulateAt(player.RequiredSystem, player.Ship, position);
                }
                break;

            case TradelaneEnterMessage enter:
            {
                SystemInfo? system = SystemInfo.Get(enter.System);
                if (system == null || system.FindShip(enter.Ship) == null)
                {
                    break;
                }

                TradeLane? lane = null;
                if (!system.FindTradeLane(enter.FirstRing, ref lane))
                {
                    break;
                }

                uint entryIndex = unchecked((uint)-1);
                uint targetIndex = unchecked((uint)-1);
                for (uint ringIndex = 0; ringIndex < (uint)lane.Rings.Count; ringIndex++)
                {
                    if (lane.Rings[(int)ringIndex].Ring == enter.FirstRing)
                    {
                        entryIndex = ringIndex;
                        if (targetIndex != unchecked((uint)-1))
                        {
                            break;
                        }
                    }
                    else if (lane.Rings[(int)ringIndex].Ring == enter.SecondRing)
                    {
                        targetIndex = ringIndex;
                        if (entryIndex != unchecked((uint)-1))
                        {
                            break;
                        }
                    }
                }

                if (!Populating())
                {
                    break;
                }

                ContentPlayer? player = ContentPlayer.FindByShip(enter.Ship);
                if (player == null)
                {
                    break;
                }

                PlayerShip? ship = player.Ship;
                if (entryIndex < targetIndex)
                {
                    if (GetTradelaneAttacks())
                    {
                        system.AttackTradeLane(player.RequiredShip, PathDirection.Forward, (int)entryIndex, lane);
                    }
                    int last = lane.Rings.Count - 1;
                    PopulateLane(system, lane, last, ship);
                }
                else
                {
                    if (GetTradelaneAttacks())
                    {
                        system.AttackTradeLane(player.RequiredShip, PathDirection.Backward, (int)entryIndex, lane);
                    }
                    int first = 0;
                    PopulateLane(system, lane, first, ship);
                }
                break;
            }
        }
    }

    public static void AddEncounterShip(PlayerShip ship, NpcShipInfo info)
    {
        if (!ContentModule.Current._attackClamp && !ContentPlayer.RequireByShip(ship.GetId()).ClampAttitudes)
        {
            return;
        }

        const int MaxObjects = 64;
        Span<ObjectId> ids = stackalloc ObjectId[MaxObjects];
        uint count = 0;
        StarSystems.ScanObjects(ship.RequiredSystem.GetId(), ids, MaxObjects, new Vector(0.0f, 0.0f, 0.0f), -1.0f, ObjectTypeSet.Ships, ref count);

        int reputation = info.Reputation.Required.GetReputation();
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            bool clamp = info.Controller == ContentModule.Current._spacePopController;
            NpcShip? npc = ship.RequiredSystem.FindNpcShip(ids[(int)objectIndex]);
            if (npc != null)
            {
                clamp = npc.IsSpacePop() != clamp;
            }
            else if (ContentPlayer.FindByShip(ids[(int)objectIndex]) == null)
            {
                continue;
            }

            if (clamp)
            {
                int otherReputation = 0;
                float attitude = 0.0f;
                SpaceObjects.GetReputation(ids[(int)objectIndex], ref otherReputation);
                Reputations.GetAttitude(reputation, otherReputation, ref attitude);
                if (attitude < HostileClamp)
                {
                    Reputations.SetAttitude(reputation, otherReputation, HostileClamp);
                }
                Reputations.GetAttitude(otherReputation, reputation, ref attitude);
                if (attitude < HostileClamp)
                {
                    Reputations.SetAttitude(otherReputation, reputation, HostileClamp);
                }
            }
        }
    }

    public static bool GetHostileClamp()
    {
        return ContentModule.Current._hostileClampOn;
    }

    public static void SetHostileClamp(bool enabled)
    {
        ContentModule.Current._hostileClampOn = enabled;
    }

    public static void SetRpopSolarDetection(bool detect)
    {
        if (GameApi.SinglePlayer())
        {
            ContentModule.Current._randomPopSolarDetection = detect;
        }
    }

    public static bool GetRpopSolarDetection()
    {
        return GameApi.SinglePlayer() ? ContentModule.Current._randomPopSolarDetection : true;
    }

    public static void SetRandomPopulation(bool enabled)
    {
        ContentModule.Current._randomPop = enabled;
    }

    private static readonly bool s_populationAllowed = Settings.GetValue("Content", "RandomPopulation") != "0";

    private static bool Populating() => s_populationAllowed && GetRandomPopulation();

    public static bool GetRandomPopulation()
    {
        return ContentModule.Current._randomPop;
    }

    public static void SetTradelaneAttacks(bool enabled)
    {
        ContentModule.Current._tradelaneAttacks = enabled;
    }

    public static bool GetTradelaneAttacks()
    {
        return ContentModule.Current._tradelaneAttacks;
    }

    public static void AddEncounterZone(SystemId system, Vector position, float radius)
    {
        foreach (EncounterZone zone in ContentModule.Current._encounterZones)
        {
            if (IsSameZone(zone, system, position, radius))
            {
                return;
            }
        }
        EncounterZone added = new();
        added.System = system;
        added.Sphere = new SpawnObstacle(position, radius);
        ContentModule.Current._encounterZones.Add(added);
    }

    public static void RemoveEncounterZone(SystemId system, Vector position, float radius)
    {
        int index = ContentModule.Current._encounterZones.FindIndex(zone => IsSameZone(zone, system, position, radius));
        if (index >= 0)
        {
            ContentModule.Current._encounterZones.RemoveAt(index);
        }
    }

    public static void ClearEncounterZones()
    {
        ContentModule.Current._encounterZones.Clear();
    }

    public static void GetZonesAt(SystemInfo system, in Transform place, List<SystemZone> zones, List<SystemZone> fields, List<SystemZone> zonesAhead, ref bool empty)
    {
        zones.Clear();
        fields.Clear();
        zonesAhead.Clear();

        const int MaxZones = 20;
        Span<uint> inside = stackalloc uint[MaxZones];
        uint insideCount = 0;
        StarSystems.InZones(system.GetId(), place.Translation, 10.0f, inside, MaxZones, ref insideCount);

        int smallestIndex = -1;
        float smallestRadius = -1.0f;
        for (uint insideZoneIndex = 0; insideZoneIndex < insideCount; insideZoneIndex++)
        {
            SystemZone? zone = system.FindZone(inside[(int)insideZoneIndex]);
            if (zone == null || zone.Unpopulated)
            {
                continue;
            }

            if (zone.Path != null)
            {
                zones.Add(zone);
                continue;
            }

            float radius = zone.IsTradeLane ? 0.0f : zone.GetRadius();
            if (smallestRadius == -1.0f || smallestRadius > radius)
            {
                if (smallestIndex != -1)
                {
                    inside[smallestIndex] = 0;
                }
                smallestRadius = radius;
                smallestIndex = (int)insideZoneIndex;
            }
            else
            {
                inside[(int)insideZoneIndex] = 0;
            }
        }

        if (smallestIndex != -1)
        {
            SystemZone smallestZone = system.RequireZone(inside[smallestIndex]);
            zones.Insert(GameRandom.Index(zones.Count + 1), smallestZone);
        }

        empty = false;
        foreach (SystemZone zone in zones)
        {
            if (zone.Population.Density == 0)
            {
                empty = true;
                return;
            }
        }
        Span<uint> nearZones = stackalloc uint[MaxZones];
        uint nearCount = 0;
        StarSystems.InZones(system.GetId(), place.Translation, 2000.0f, nearZones, MaxZones, ref nearCount);
        for (uint nearZoneIndex = 0; nearZoneIndex < nearCount; nearZoneIndex++)
        {
            if (IsListed(nearZones[(int)nearZoneIndex], inside, insideCount))
            {
                continue;
            }

            SystemZone? zone = system.FindZone(nearZones[(int)nearZoneIndex]);
            if (zone != null && !zone.Unpopulated && zone.Population.PopulationAdditive)
            {
                fields.Add(zone);
            }
        }
        Span<uint> viewZones = stackalloc uint[MaxZones];
        uint viewCount = 0;
        StarSystems.InZones(system.GetId(), place, ViewFov, ViewNear, 4000.0f, viewZones, MaxZones, ref viewCount);
        for (uint viewZoneIndex = 0; viewZoneIndex < viewCount; viewZoneIndex++)
        {
            if (IsListed(viewZones[(int)viewZoneIndex], inside, insideCount) || IsListed(viewZones[(int)viewZoneIndex], nearZones, nearCount))
            {
                continue;
            }

            SystemZone? zone = system.FindZone(viewZones[(int)viewZoneIndex]);
            if (zone != null && Zones.GetDistance(viewZones[(int)viewZoneIndex], place.Translation) <= 4000.0f && !zone.Unpopulated &&
                zone.Population.PopulationAdditive)
            {
                zonesAhead.Add(zone);
            }
        }
    }

    private const float HostileClamp = -0.5900000333786011f;
    private const float FieldShare = 0.6f;
    private const float AheadShare = 0.33f;
    private const float SpawnRange = 2500.0f;
    private const float ViewFov = 1.2217305f;
    private const float ViewNear = 0.9671219f;

    public class EncounterZone
    {
        public SystemId System;
        public SpawnObstacle Sphere = new();
    }

    private static bool IsSameZone(EncounterZone zone, SystemId system, in Vector position, float radius)
    {
        return zone.System == system && zone.Sphere.Position.Equal(position, 0.01f) &&
            Math.Abs(zone.Sphere.Radius - radius) < 1.0;
    }

    private static List<SpawnObstacle> GetEncounterZones(SystemId system)
    {
        List<SpawnObstacle> spheres = new();
        foreach (EncounterZone zone in ContentModule.Current._encounterZones)
        {
            if (zone.System == SystemId.None || zone.System == system)
            {
                spheres.Add(zone.Sphere.Clone());
            }
        }
        return spheres;
    }

    private static bool InObstacle(SystemId system, in Vector position)
    {
        foreach (EncounterZone zone in ContentModule.Current._encounterZones)
        {
            if ((zone.System == SystemId.None || zone.System == system) &&
                (zone.Sphere.Position - position).Magnitude() < zone.Sphere.Radius)
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsListed(uint id, ReadOnlySpan<uint> list, uint count)
    {
        for (uint entryIndex = 0; entryIndex < count; entryIndex++)
        {
            if (list[(int)entryIndex] == id)
            {
                return true;
            }
        }
        return false;
    }

    private static void GetZoneShares(List<SystemZone> zones, List<SystemZone> fields, List<float> zoneShares, List<float> fieldShares)
    {
        float total = 0.0f;
        uint density = 0;
        foreach (SystemZone zone in zones)
        {
            total += zone.Population.RepopulationTime;
            uint zoneDensity = zone.Population.Density;
            if (zoneDensity > density)
            {
                density = zoneDensity;
            }
        }
        foreach (SystemZone fieldZone in fields)
        {
            total += fieldZone.Population.RepopulationTime;
            uint fieldShareDensity = (uint)FloatToLong(fieldZone.Population.Density * FieldShare);
            if (fieldShareDensity > density)
            {
                density = fieldShareDensity;
            }
        }

        int count = zones.Count + fields.Count;
        float average = count == 0 ? 0.0f : total / count;

        List<float> shares = new();
        shares.EnsureCapacity(count);
        float sum = 0.0f;
        foreach (SystemZone zone in zones)
        {
            float share = (float)density / zone.Population.RepopulationTime * average;
            shares.Add(share);
            sum += share;
        }
        foreach (SystemZone fieldZone in fields)
        {
            float share = (float)density / fieldZone.Population.RepopulationTime * average;
            shares.Add(share);
            sum += share;
        }

        for (int shareIndex = 0; shareIndex < shares.Count; shareIndex++)
        {
            List<float> result = shareIndex < zones.Count ? zoneShares : fieldShares;
            result.Add(sum == 0.0f ? 0.0f : shares[shareIndex] / sum);
        }
    }
}
