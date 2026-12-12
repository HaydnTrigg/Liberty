using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Systems;

public class SystemInfo : ICommReferrable
{
    public TradeLane? FindLane(uint ring)
    {
        return LanesByRing.GetValueOrDefault(ring);
    }

    public uint GetId()
    {
        return SystemId;
    }

    public uint SystemId;

    public int UseCount;

    public List<SystemPatrolPath> PatrolPaths = new();

    public List<SystemZone> ZoneList = new();

    public Dictionary<uint, SystemZone?> Zones = new();

    public List<NpcPersonality> NpcObjects = new();

    public List<uint> SpawnedSolars = new();

    public List<uint> FarSolars = new();

    public VectorSet<ContentPlayer?> Players = new();

    public List<NpcShip?> Ships = new();

    public List<TradeLane> Lanes = new();

    public Dictionary<uint, TradeLane?> LanesByRing = new();

    public List<SystemConnection> Connections = new();

    public bool RpopSolarDetection;

    public SystemEncounters? EncounterParameters;

    public CommReferrableState CommReferrableState { get; } = new();

    public SystemInfo(uint id)
    {
        SystemId = id;
        UseCount = 0;
        RpopSolarDetection = true;
        EncounterParameters = null;
    }

    public SystemZone? FindZone(uint zone)
    {
        return Zones.GetValueOrDefault(zone);
    }

    public SystemZone? FindSmallestZone(in Vector position)
    {
        SystemZone? smallest = null;
        float smallestRadius = float.MaxValue;
        global::System.Span<uint> found = stackalloc uint[8];
        uint count = 0;

        StarSystems.InZones(SystemId, position, 0.0f, found, 8, ref count);
        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            SystemZone? zone = FindZone(found[(int)zoneIndex]);
            if (zone != null)
            {
                float radius = zone.GetRadius();
                if (radius < smallestRadius)
                {
                    smallestRadius = radius;
                    smallest = zone;
                }
            }
        }
        return smallest;
    }

    public void ReadObjects(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Object"))
            {
                NpcPersonalityInfo info = new();
                info.System = this;
                while (ini.ReadValue())
                {
                    NpcPersonality.ReadValue(ini, info);
                }

                bool dockable;
                if (info.Nickname.Length != 0 && info.Base == null)
                {
                    uint dock = 0;
                    SpaceObjects.GetDockingTarget(GameApi.GetNicknameId(info.Nickname), ref dock);
                    dockable = dock != 0;
                }
                else
                {
                    dockable = info.Base != null;
                }

                if (info.Nickname.Length != 0 && (info.StateGraph != -1 || info.Base != null || dockable ||
                    info.ReputationGroup != unchecked((uint)(-1)) || info.CommReferrableState.MessageIdPrefix.Length != 0))
                {
                    NpcObjects.Add(new NpcPersonality(info));
                }

                info.Delete();
            }
            else if (ini.IsHeader("SystemInfo"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("rpop_solar_detection"))
                    {
                        RpopSolarDetection = ini.GetValueBool(0);
                    }
                }
            }
        }

        ini.Reset();
    }

    public void Load(IniFileReader? ini, bool full)
    {
        if (UseCount++ != 0)
        {
            return;
        }

        IniFileReader systemIni = new();
        if (ini == null)
        {
            ini = systemIni;
            GameApi.BuildSystemReader(systemIni, SystemId);
        }

        SortedDictionary<uint, TradeLaneRingInfo> rings = new();

        if (full)
        {
            EncounterParameters = new SystemEncounters();
        }

        while (ini.ReadHeader())
        {
            if (full && ini.IsHeader("EncounterParameters"))
            {
                ini.ReadValue();
                IdString nickname = new(ini.GetValueString());
                ini.ReadValue();
                string file = "";
                file = ini.GetValueString()!;

                IniFileReader encounterIni = new();
                if (ContentData.OpenIni(file, encounterIni))
                {
                    EncounterParameters!.Encounters[nickname.GetId()] = new Encounter(encounterIni, SystemId);
                }
            }
            else if (ini.IsHeader("Object"))
            {
                TradeLaneRingInfo ring = new();
                bool isRing = false;
                bool isGate = false;
                bool isHole = false;
                uint gotoSystem = 0;
                uint gotoObject = 0;

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        ring.RingId = GameApi.GetNicknameId(ini.GetValueString(0));
                    }
                    else if (ini.IsValue("pos"))
                    {
                        float z = ini.GetValueFloat(2);
                        float y = ini.GetValueFloat(1);
                        float x = ini.GetValueFloat(0);
                        ring.Position = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("rotate"))
                    {
                        float z = ini.GetValueFloat(2);
                        float y = ini.GetValueFloat(1);
                        float x = ini.GetValueFloat(0);
                        ring.Transform.Orientation = OrientationMatrices.FromEulerAngles(new Vector(x, y, z));
                    }
                    else if (ini.IsValue("archetype"))
                    {
                        string? archetype = ini.GetValueString(0);
                        if (string.Equals("Trade_Lane_Ring", archetype, StringComparison.OrdinalIgnoreCase))
                        {
                            isRing = true;
                        }
                        else if (string.Equals("jumpgate", archetype, StringComparison.OrdinalIgnoreCase))
                        {
                            isGate = true;
                        }
                        else if (string.Equals("jumphole", archetype, StringComparison.OrdinalIgnoreCase))
                        {
                            isHole = true;
                        }
                        else
                        {
                            break;
                        }
                    }
                    else if (ini.IsValue("prev_ring"))
                    {
                        ring.PreviousRing = GameApi.GetNicknameId(ini.GetValueString(0));
                    }
                    else if (ini.IsValue("next_ring"))
                    {
                        ring.NextRing = GameApi.GetNicknameId(ini.GetValueString(0));
                    }
                    else if (ini.IsValue("goto"))
                    {
                        GameApi.GetSystemId(ref gotoSystem, ini.GetValueString(0));
                        gotoObject = GameApi.GetNicknameId(ini.GetValueString(1));
                    }
                }

                if (isRing)
                {
                    rings.TryAdd(ring.RingId, ring);
                }

                if (isGate || isHole)
                {
                    SystemConnection connection = new();
                    connection.Object = ring.RingId;
                    connection.Type = isGate ? 1u : 2u;
                    connection.Position = ring.Position;
                    connection.System = gotoSystem;
                    connection.Destination = gotoObject;
                    Connections.Add(connection);
                }
            }
        }

        List<SystemPathLabel> points = new();
        SystemZoneReader reader = new(this, full, ZoneList, points);

        StarSystems.EnumerateZones(SystemId, reader);
        if (full)
        {
            EncounterParameters!.Delete();
            EncounterParameters = null;
        }

        Zones.Clear();
        foreach (SystemZone zone in ZoneList)
        {
            Zones[zone.Zone] = zone;
        }

        BuildPaths(points);
        BuildTradeLanes(rings);
        if (full)
        {
            foreach (SystemZone zone in ZoneList)
            {
                if (zone.Population.Populated)
                {
                    zone.Population.UpdateZoneEncounters();
                }
            }
        }
    }

    public void Load(bool full)
    {
        Load(null, full);
    }

    public void Unload()
    {
        UseCount--;
        if (UseCount == 0)
        {
            Connections.Clear();
            Zones.Clear();
            ZoneList.Clear();
        }
    }

    public void Activate()
    {
        IniFileReader ini = new();

        GameApi.BuildSystemReader(ini, SystemId);
        ReadObjects(ini);
        if (GameApi.SinglePlayer())
        {
            SpacePop.SetRpopSolarDetection(RpopSolarDetection);
        }
        ini.Reset();
        Load(ini, true);
        LoadTradeLanes();
        foreach (NpcPersonality personality in NpcObjects)
        {
            personality.SubmitState(true);
        }
    }

    public void Deactivate()
    {
        DespawnAll();
        foreach (NpcPersonality personality in NpcObjects)
        {
            personality.SubmitState(false);
            personality.DeleteReputation();
        }

        NpcObjects.Clear();
        SpawnedSolars.Clear();
        FarSolars.Clear();
        if (GameApi.SinglePlayer())
        {
            SpacePop.SetRpopSolarDetection(true);
        }
        Unload();
    }

    public void GetZoneEncounter(uint id, Encounter encounter)
    {
        Encounter copy = EncounterParameters!.Get(id);
        encounter.CopyFrom(copy);
        copy.Delete();
    }

    public void BuildPaths(List<SystemPathLabel> points)
    {
        points.SortAsVisualCpp(new SystemPathLabelLess().Invoke);
        PatrolPaths.Clear();
        while (points.Count != 0)
        {
            uint label = points[0].Label.GetId();
            int end = 1;
            while (end < points.Count && points[end].Label.GetId() == label)
            {
                ++end;
            }

            PatrolPaths.Add(new SystemPatrolPath(points, 0, end, this));
            points.RemoveRange(0, end);
        }

        foreach (SystemPatrolPath path in PatrolPaths)
        {
            List<uint> pathZones = new();
            path.GetZones(pathZones);
            foreach (uint zone in pathZones)
            {
                FindZone(zone)!.SetPath(path);
            }
        }

        global::System.Span<uint> objects = stackalloc uint[32];
        uint count = 0;
        StarSystems.ScanObjects(SystemId, objects, 32, new Vector(0.0f, 0.0f, 0.0f), -1.0f,
            ObjectType.DockingRing | ObjectType.Station | ObjectType.Gates | ObjectType.Capital | ObjectType.Mining, ref count);

        float range = global::System.MathF.Sqrt(PatrolPathObject.PathObjectRangeSquared);
        global::System.Span<uint> zoneIds = stackalloc uint[75];
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            Vector position = default;
            Matrix3 orientation = default;
            uint zoneCount = 0;

            SpaceObjects.GetLocation(objects[(int)objectIndex], ref position, ref orientation);
            StarSystems.InZones(SystemId, position, range, zoneIds, 75, ref zoneCount);

            VectorSet<SystemPatrolPath?> paths = new();
            for (uint zoneIndex = 0; zoneIndex < zoneCount; zoneIndex++)
            {
                SystemZone? zone = FindZone(zoneIds[(int)zoneIndex]);
                if (zone != null && zone.Path != null)
                {
                    paths.AddUnique(zone.GetPath());
                }
            }

            foreach (SystemPatrolPath? path in paths)
            {
                path!.AddObject(objects[(int)objectIndex], position);
            }
        }
    }

    public static SortedDictionary<uint, SystemInfo> GetAll()
    {
        return ContentModule.Current._systems;
    }

    public static SystemInfo? Get(uint system)
    {
        return ContentModule.Current._systems.GetValueOrDefault(system);
    }

    public static void ClearAll()
    {
        ContentModule.Current._systems.Clear();
    }

    public static void LoadAll()
    {
        ClearAll();
        CreateAll();
    }

    internal static void CreateAll()
    {
        uint system = 0;
        while (GameApi.NextSystemId(ref system))
        {
            ContentModule.Current._systems.TryAdd(system, new SystemInfo(system));
        }
    }

    public List<TradeLane> GetTradeLanes()
    {
        return Lanes;
    }

    public void BuildTradeLanes(SortedDictionary<uint, TradeLaneRingInfo> rings)
    {
        Lanes.Clear();

        while (rings.Count != 0)
        {
            (uint key, TradeLaneRingInfo start) = rings.First();
            TradeLane lane = new();

            lane.Rings.Add(MakeLaneRing(start));
            lane.Orientation.Orientation = start.Transform.Orientation;
            if (NicknameId.IsNull(start.PreviousRing))
            {
                lane.Start = start.Position;
            }
            if (NicknameId.IsNull(start.NextRing))
            {
                lane.End = start.Position;
            }

            uint first = start.RingId;
            uint previousRing = start.PreviousRing;
            uint next = start.NextRing;
            rings.Remove(key);

            uint id = first;
            while (rings.Remove(previousRing, out TradeLaneRingInfo? previous))
            {
                TradeLaneRing made = MakeLaneRing(previous);
                lane.Rings.Insert(lane.FindRing(id), made);
                if (NicknameId.IsNull(previous.PreviousRing))
                {
                    lane.Start = previous.Position;
                }
                id = previousRing;
                previousRing = previous.PreviousRing;
            }

            id = first;
            while (rings.Remove(next, out TradeLaneRingInfo? following))
            {
                TradeLaneRing made = MakeLaneRing(following);
                lane.Rings.Insert(lane.FindRing(id) + 1, made);
                if (NicknameId.IsNull(following.NextRing))
                {
                    lane.End = following.Position;
                }
                id = next;
                next = following.NextRing;
            }

            Lanes.Add(lane);
        }
    }

    public void LoadTradeLanes()
    {
        Lanes.Clear();

        global::System.Span<uint> found = stackalloc uint[128];
        uint count = 0;

        StarSystems.ScanObjects(SystemId, found, 128, new Vector(0.0f, 0.0f, 0.0f), -1.0f, ObjectType.TradelaneRing, ref count);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (found[(int)objectIndex] == 0)
            {
                continue;
            }

            TradeLaneRings rings = new();
            Vector position = default;
            Matrix3 orientation = default;

            SpaceObjects.GetLocation(found[(int)objectIndex], ref position, ref orientation);
            rings.Add(new TradeLaneRing(found[(int)objectIndex], position, new Transform(orientation, new Vector(0.0f, 0.0f, 0.0f))));

            uint next = 0;
            uint previous = 0;

            SpaceObjects.GetTradelaneNextAndPrevious(found[(int)objectIndex], ref next, ref previous);
            while (next != 0)
            {
                Vector nextPosition = default;
                Matrix3 nextOrientation = default;

                SpaceObjects.GetLocation(next, ref nextPosition, ref nextOrientation);
                rings.Add(new TradeLaneRing(next, nextPosition, new Transform(nextOrientation, new Vector(0.0f, 0.0f, 0.0f))));

                uint foundIndex;
                for (foundIndex = objectIndex; foundIndex < count; foundIndex++)
                {
                    if (found[(int)foundIndex] == next)
                    {
                        found[(int)foundIndex] = 0;
                        break;
                    }
                }
                if (foundIndex == count)
                {
                    for (int earlierIndex = (int)objectIndex - 1; earlierIndex >= 0; earlierIndex--)
                    {
                        if (found[earlierIndex] == next)
                        {
                            found[earlierIndex] = 0;
                        }
                    }
                }

                uint ring = next;
                if (!SpaceObjects.GetTradelaneNextAndPrevious(ring, ref next, ref previous))
                {
                    break;
                }
            }

            SpaceObjects.GetTradelaneNextAndPrevious(found[(int)objectIndex], ref next, ref previous);
            while (previous != 0)
            {
                Vector previousPosition = default;
                Matrix3 previousOrientation = default;

                SpaceObjects.GetLocation(previous, ref previousPosition, ref previousOrientation);
                rings.Insert(0, new TradeLaneRing(previous, previousPosition, new Transform(previousOrientation, new Vector(0.0f, 0.0f, 0.0f))));

                for (int earlierIndex = (int)objectIndex - 1; earlierIndex >= 0; earlierIndex--)
                {
                    if (found[earlierIndex] == previous)
                    {
                        found[earlierIndex] = 0;
                    }
                }
                for (uint foundIndex = objectIndex; foundIndex < count; foundIndex++)
                {
                    if (found[(int)foundIndex] == previous)
                    {
                        found[(int)foundIndex] = 0;
                        break;
                    }
                }

                uint ring = previous;
                if (!SpaceObjects.GetTradelaneNextAndPrevious(ring, ref next, ref previous))
                {
                    break;
                }
            }

            TradeLane lane = new();
            lane.Rings.CopyFrom(rings);
            lane.Start = rings[0].Position;
            lane.Orientation = rings[0].Transform;
            lane.End = rings[^1].Position;
            Lanes.Add(lane);
        }

        foreach (TradeLane lane in Lanes)
        {
            uint affiliation = unchecked((uint)(-1));
            float chance = 0.0f;

            for (uint ringIndex = 0; ringIndex < (uint)lane.Rings.Count; ringIndex++)
            {
                TradeLaneRing ring = lane.Rings[(int)ringIndex];
                LanesByRing[ring.Ring] = lane;

                int reputation = -1;
                SpaceObjects.GetSolarReputation(ring.Ring, ref reputation);
                Reputations.GetAffiliation(reputation, ref affiliation);

                TradeLaneTarget target = new();
                target.RingIndex = (int)ringIndex;
                FindAttackZones(ring.Position, affiliation, target);

                float weight = 0.0f;
                foreach ((SystemZone? _, float zoneWeight) in target.Zones)
                {
                    if (zoneWeight > weight)
                    {
                        weight = zoneWeight;
                    }
                }
                if (weight > chance)
                {
                    chance = weight;
                }

                if (target.Zones.Count != 0)
                {
                    lane.Targets.Add((target, weight));
                }
            }

            lane.AttackChance = chance;
        }
    }

    public void FindAttackZones(in Vector position, uint affiliation, TradeLaneTarget target)
    {
        List<SystemZone?> zonesAt = new();
        List<SystemZone?> fields = new();
        List<SystemZone?> others = new();
        bool empty = false;

        SpacePop.GetZonesAt(this, new Transform(position), zonesAt, fields, others, ref empty);

        foreach (List<SystemZone?> zones in new List<SystemZone?>[] { zonesAt, fields })
        {
            foreach (SystemZone? zone in zones)
            {
                if (zone!.Path == null)
                {
                    continue;
                }

                if (Factions.GetHostileToShare(zone.GetPopulation()!, affiliation) > 0.0f)
                {
                    float weight = zone.GetAttackWeight();
                    if (weight > 0.0f)
                    {
                        target.Zones.Add((zone, weight));
                    }
                }
            }
        }
    }

    public int GetLaneDirection(uint origin, uint destination)
    {
        TradeLane? lane = origin != 0 && destination != 0 ? FindLane(origin) : null;
        if (lane == null)
        {
            return 0;
        }

        int first = lane.FindRing(origin);
        int second = lane.FindRing(destination);
        return first != lane.Rings.Count && second == first + 1 ? 1 : -1;
    }

    public bool GetTradeLane(uint ring, List<TradeLaneRing> rings)
    {
        if (!LanesByRing.TryGetValue(ring, out TradeLane? lane))
        {
            return false;
        }

        TradeLaneRings.CopyRings(lane!.Rings, rings);
        return true;
    }

    public bool FindTradeLane(uint ring, ref TradeLane? lane)
    {
        if (!LanesByRing.TryGetValue(ring, out lane))
        {
            lane = null;
            return false;
        }
        return true;
    }

    public void FindLanes(in Vector position, float radius, VectorSet<TradeLane?> found)
    {
        found.Clear();

        float radiusSquared = radius * radius;
        foreach (TradeLane lane in Lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || SpawnPlaces.GetSegmentDistance(position, lane.Start, lane.End, ref nearest) < radiusSquared)
            {
                found.AddUnique(lane);
            }
        }
    }

    public void FindLaneRings(in Vector position, float radius, VectorSet<TradeLaneRings> found)
    {
        found.Clear();

        float radiusSquared = radius * radius;
        foreach (TradeLane lane in Lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || SpawnPlaces.GetSegmentDistance(position, lane.Start, lane.End, ref nearest) < radiusSquared)
            {
                found.AddUnique(lane.Rings.Clone());
            }
        }
    }

    public bool GetNearestLaneShip(int direction, uint ring, in Vector position, ref float distance)
    {
        TradeLane? lane = FindLane(ring);
        if (lane == null)
        {
            return false;
        }

        List<uint> laneShips = direction == 1 ? lane.ForwardShips : lane.BackwardShips;
        if (laneShips.Count == 0)
        {
            return false;
        }

        float nearest = -1.0f;
        Vector nearestPosition = default;
        foreach (uint ship in laneShips)
        {
            Vector shipPosition = default;
            Matrix3 orientation = default;
            SpaceObjects.GetLocation(ship, ref shipPosition, ref orientation);

            float squared = (position - shipPosition).MagnitudeSquared();
            if (nearest == -1.0f || squared < nearest)
            {
                nearest = squared;
                nearestPosition = shipPosition;
            }
        }

        nearest = global::System.MathF.Sqrt(nearest);
        distance = nearest;

        float along = Vector.Dot(position - nearestPosition, lane.Orientation.Orientation.GetK());
        if (direction == 1 ? along < 0.0f : along > 0.0f)
        {
            distance = -nearest;
        }
        return true;
    }

    public float GetLaneIdleTime(int direction, uint ring)
    {
        TradeLane? lane = FindLane(ring);
        if (lane == null)
        {
            return -1.0f;
        }

        float time = direction == 1 ? lane.ForwardTime : lane.BackwardTime;
        if (time != -1.0f)
        {
            return (float)(GameSupport.GetGameTime() - time);
        }
        return -1.0f;
    }

    public void EnterTradeLane(uint ring, int direction, uint ship)
    {
        TradeLane? lane = FindLane(ring);
        if (lane == null)
        {
            return;
        }

        if (direction == 1)
        {
            lane.ForwardShips.Add(ship);
        }
        else
        {
            lane.BackwardShips.Add(ship);
        }
    }

    public void LeaveTradeLane(uint ship, uint ring)
    {
        int first;
        int last;
        if (ring != 0)
        {
            TradeLane? ringLane = FindLane(ring);
            if (ringLane == null)
            {
                return;
            }

            first = Lanes.IndexOf(ringLane);
            last = first + 1;
        }
        else
        {
            first = 0;
            last = Lanes.Count;
        }

        bool removed = false;
        for (int index = first; index != last; ++index)
        {
            TradeLane lane = Lanes[index];
            if (lane.ForwardShips.Remove(ship))
            {
                lane.ForwardTime = (float)GameSupport.GetGameTime();
                removed = true;
                continue;
            }

            if (!removed && lane.BackwardShips.Remove(ship))
            {
                lane.BackwardTime = (float)GameSupport.GetGameTime();
                removed = true;
            }
        }
    }

    public void AttackTradeLane(PlayerShip? ship, int direction, int index, ref TradeLane? lane)
    {
        if (ContentPlayer.FindByShip(ship!.GetId())!.GetFlags().HasFlag(PlayerFlags.NoTradeLaneAttacks))
        {
            return;
        }

        if (!(GameSupport.GetGameTime() - lane!.AttackTime > 180.0 || lane.AttackTime == 0.0f))
        {
            return;
        }

        lane.AttackTime = (float)GameSupport.GetGameTime();
        if (!GameRandom.Chance(lane.AttackChance))
        {
            return;
        }

        foreach (TradeLaneRing ring in lane.Rings)
        {
            float health = 0;
            SpaceObjects.GetRelativeHealth(ring.Ring, ref health);
            if (health == 0.0f)
            {
                return;
            }
        }

        WeightedVector<TradeLaneTarget> targets = lane.Targets.Clone();
        TradeLaneTarget? target = null;
        while (targets.Count != 0 && target == null)
        {
            int pick = targets.Pick();
            TradeLaneTarget candidate = targets[pick].value;
            if ((direction == 1 && candidate.RingIndex > index + 1) || (direction == -1 && candidate.RingIndex < index - 1))
            {
                float nearest = 0;
                if (!IsNearPlayer(lane.Rings[candidate.RingIndex].Position, LaneAttackPlayerRange, ref nearest))
                {
                    target = candidate;
                    continue;
                }
            }
            targets.RemoveAt(pick);
        }

        if (target == null)
        {
            return;
        }

        SystemZone? zone = target.Zones[target.Zones.Pick()].value;
        WeightedVector<Encounter> zoneEncounters = zone!.Population.Encounters;

        uint startRing = lane.Rings[target.RingIndex].Ring;
        int reputation = 0;
        uint affiliation = 0;
        SpaceObjects.GetSolarReputation(startRing, ref reputation);
        Reputations.GetAffiliation(reputation, ref affiliation);

        List<uint> encounters = new(zoneEncounters.Count);
        for (uint zoneEncounterIndex = 0; zoneEncounterIndex < (uint)zoneEncounters.Count; zoneEncounterIndex++)
        {
            WeightedVector<uint> factions = [];
            GetHostileFactions(zoneEncounters[(int)zoneEncounterIndex].value.Factions, affiliation, factions);
            if (factions.Count != 0)
            {
                encounters.Add(zoneEncounterIndex);
            }
        }

        if (encounters.Count == 0)
        {
            return;
        }

        int count = encounters.Count;
        Encounter encounter = zoneEncounters[(int)encounters[GameRandom.Next(count)]].value;
        EncounterFormation formation = encounter.Formations[0];
        WeightedVector<uint> hostile = new();
        GetHostileFactions(formation.Factions, affiliation, hostile);

        RandomEncounterParameters? parameters = RandomEncounterParameters.Create(3);

        TradeLaneAttackParameters laneParameters = (TradeLaneAttackParameters)parameters!;
        laneParameters.TargetRing = startRing;
        parameters!.TargetShip = startRing;
        parameters.Target = startRing;
        laneParameters.Direction = direction;
        laneParameters.Zone = zone;
        int picked = hostile.Pick();
        if (picked == -1)
        {
            return;
        }
        parameters.Faction = (int)hostile[picked].value;
        parameters.System = this;

        Vector offset = new Vector(0.0f, 0.0f, (float)(1400 * direction));
        parameters.Spawns.Add((offset, 80.0f));
        parameters.Encounters = 1;
        parameters.Client = ContentModule.Current._spacePopController;

        for (int encounterIndex = 0; encounterIndex < parameters.Encounters; encounterIndex++)
        {
            RandomEncounterParameters.ShipGroup group = new();

            if (!formation.FormationByClass.IsEmpty())
            {
                FactionProperties.Find(formation.Faction)!.GetFormation(formation.FormationByClass.Id, ref group.Name.Id);
            }
            else
            {
                group.Name.Id = formation.Formation.Id;
            }

            group.Formation = Formation.Find(group.Name.Id);
            group.MinShips = 0;
            group.MaxShips = 0;
            foreach (FormationShip ships in formation.Ships)
            {
                group.MinShips += ships.MinCount;
                group.MaxShips += ships.MaxCount;
                group.Choices.Add((new VectorSet<uint>(ships.Classes), 1.0f));
            }

            parameters.Groups.Add((group, 1.0f));
        }

        parameters.Spawn(false);
    }

    internal const float LaneAttackPlayerRange = 5000.0f;

    internal static void GetHostileFactions(WeightedVector<uint> factions, uint affiliation, WeightedVector<uint> hostile)
    {
        WeightedVector<uint> all = factions.Clone();

        hostile.Clear();
        foreach ((uint value, float weight) faction in all)
        {
            if (Factions.GetAttitude(faction.value, affiliation) == Attitude.Hostile)
            {
                hostile.Add(faction);
            }
        }
    }

    internal static TradeLaneRing MakeLaneRing(TradeLaneRingInfo info)
    {
        return new TradeLaneRing(info.RingId, info.Position, info.Transform);
    }

    public void CollectDockTargets(VectorSet<uint> classes, int reputation, uint affiliation, uint exclude, in Vector position, float radius, ObjectType type, List<uint> targets)
    {
        global::System.Span<uint> found = stackalloc uint[32];
        uint count = 0;

        StarSystems.ScanObjects(SystemId, found, 32, position, radius, type, ref count);
        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            if (found[(int)objectIndex] == exclude || GateLocks.IsDockDenied(found[(int)objectIndex]))
            {
                continue;
            }

            ObjectType objectType = ObjectType.None;
            SpaceObjects.GetType(found[(int)objectIndex], ref objectType);
            if (!DockPoints.CanDockWith(classes, reputation, affiliation, 0, found[(int)objectIndex]))
            {
                continue;
            }

            if ((objectType & ObjectType.Gates) == 0)
            {
                uint faction = reputation != -1 ? (uint)reputation : affiliation;
                if (!DockPoints.IsDockedAtFactionBase(faction, found[(int)objectIndex]))
                {
                    continue;
                }

                uint dock = 0;
                SpaceObjects.GetDockingTarget(found[(int)objectIndex], ref dock);
                if (dock != 0)
                {
                    targets.Add(found[(int)objectIndex]);
                }
                continue;
            }

            targets.Add(found[(int)objectIndex]);
        }
    }

    public uint PickDockTarget(VectorSet<uint> classes, int reputation, uint affiliation, uint exclude, in Vector position, float radius, ObjectType type)
    {
        List<uint> targets = new();
        CollectDockTargets(classes, reputation, affiliation, exclude, position, radius, type, targets);

        int count = targets.Count;
        if (count == 0)
        {
            return 0;
        }
        return targets[GameRandom.Next(count)];
    }

    public uint PickTarget(VectorSet<uint> classes, int reputation, uint affiliation, uint exclude, SystemPatrolPath path, int min, int max, float minDistanceSquared, ObjectType type)
    {
        VectorSet<PatrolPathObject> entries = new();
        path.Collect(entries, min, max, type);

        List<uint> targets = new(entries.Count);
        foreach (PatrolPathObject entry in entries)
        {
            uint objectId = entry.Object;
            if (objectId == exclude)
            {
                continue;
            }

            float distance = 0.0f;
            if (exclude != 0)
            {
                Vector from = default;
                Vector destination = default;
                Matrix3 orientation = default;
                SpaceObjects.GetLocation(exclude, ref from, ref orientation);
                SpaceObjects.GetLocation(objectId, ref destination, ref orientation);
                distance = (destination - from).MagnitudeSquared();
            }

            if (!(distance >= minDistanceSquared))
            {
                continue;
            }

            ObjectType objectType = ObjectType.None;
            if (IsDockTarget(classes, reputation, affiliation, objectId, ref objectType))
            {
                targets.Add(objectId);
            }
        }

        if (targets.Count == 0)
        {
            return 0;
        }

        int count = targets.Count;
        return targets[GameRandom.Next(count)];
    }

    public void SendComm(uint sender, uint receiver, uint line, uint voice, uint name, Costume? costume, float delay)
    {
        VoiceLines.SendNpcComm(sender, receiver, [line], voice, name, costume, 0, delay, true);
    }

    public void CancelComm(uint comm)
    {
        foreach (NpcShip? ship in Ships)
        {
            ship!.CancelComm(comm);
        }

        foreach (NpcPersonality personality in NpcObjects)
        {
            personality.CancelComm(comm);
        }

        foreach (ContentPlayer? player in Players)
        {
            if (player!.Ship != null)
            {
                player.Ship.CancelComm(comm);
            }
        }
    }

    public void AddPlayer(ContentPlayer? player)
    {
        Players.AddUnique(player);
    }

    public void DespawnAll()
    {
        foreach (ContentPlayer? player in Players)
        {
            if (player!.Ship != null)
            {
                return;
            }
        }

        List<NpcShip?> shipList = new(Ships);
        foreach (NpcShip? ship in shipList)
        {
            ship!.Destroy();
        }

        DestroySolars();
    }

    public void RemovePlayer(ContentPlayer? player)
    {
        Players.Remove(player);
        if (GameApi.SinglePlayer())
        {
            DespawnAll();
        }
    }

    public void PlayerChanged()
    {
        if (GameApi.SinglePlayer())
        {
            DespawnAll();
        }
    }

    public VectorSet<ContentPlayer?> GetPlayers()
    {
        return Players;
    }

    public bool IsNearPlayer(in Vector position, float radius, ref float nearestDistanceSquared)
    {
        float radiusSquared = radius * radius;
        bool nearPlayer = false;

        nearestDistanceSquared = -1.0f;
        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc == null)
            {
                continue;
            }

            float distance = (position - npc.GetPosition()).MagnitudeSquared();
            nearPlayer = distance <= radiusSquared;
            if (nearPlayer)
            {
                nearestDistanceSquared = -1.0f;
                break;
            }

            if (nearestDistanceSquared == -1.0f || distance < nearestDistanceSquared)
            {
                nearestDistanceSquared = distance;
            }
        }

        return nearPlayer;
    }

    public void GetPlayersNear(in Vector position, float radius, List<ContentPlayer?> nearby)
    {
        nearby.Clear();

        float radiusSquared = radius * radius;
        foreach (ContentPlayer? player in Players)
        {
            if (player!.HasShip() && (position - player.GetShip()!.GetPosition()).MagnitudeSquared() <= radiusSquared)
            {
                nearby.Add(player);
            }
        }
    }

    public bool IsSeenByPlayer(in Vector position, float range, float angle)
    {
        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc != null && NpcGroups.IsInView(position, npc.GetTransform(), range, angle))
            {
                return true;
            }
        }
        return false;
    }

    public bool IsNearPlayerLaneEnd(in Vector position, float radius)
    {
        float radiusSquared = radius * radius;

        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc == null || !npc.InTradeLane())
            {
                continue;
            }

            uint first = 0;
            uint last = 0;
            Vector ring = default;
            Matrix3 orientation = default;

            npc.GetLaneRings(ref first, ref last);
            SpaceObjects.GetLocation(last, ref ring, ref orientation);
            if ((position - ring).MagnitudeSquared() <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    public bool IsNearPlayerLane(in Vector position, float radius)
    {
        float radiusSquared = radius * radius;

        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc == null || !npc.InTradeLane())
            {
                continue;
            }

            uint first = 0;
            uint last = 0;
            Vector start = default;
            Vector end = default;
            Vector nearest = default;
            Matrix3 orientation = default;

            npc.GetLaneRings(ref first, ref last);
            SpaceObjects.GetLocation(first, ref start, ref orientation);
            SpaceObjects.GetLocation(last, ref end, ref orientation);
            if (SpawnPlaces.GetSegmentDistance(position, start, end, ref nearest) <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    public bool IsPlayerTarget(uint ship)
    {
        if (!GameApi.SinglePlayer())
        {
            return false;
        }

        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc != null)
            {
                uint target = 0;
                SpaceObjects.GetTarget(npc.GetId(), ref target);
                if (target == ship)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool CreateShip(NpcShipInfo info, uint queue, out NpcShip? ship)
    {
        NpcShipInfo shipInfo = info.Clone();
        shipInfo.System = this;

        if (!NicknameId.IsNull(queue))
        {
            bool queued = ShipQueue.QueueNpcShip(shipInfo, queue, out ship);
            shipInfo.Delete();
            return queued;
        }

        NpcShip created = new NpcShip(shipInfo);
        ship = created;
        Ships.Add(created);

        ControlledObject? createdObject = created;
        ContentMessage.Send(ObjectIds.All, ContentMessage.NpcCreated, createdObject);
        shipInfo.Delete();
        return false;
    }

    public void CreateShips(List<NpcShipInfo> infos, uint queue, List<NpcShip?>? created)
    {
        foreach (NpcShipInfo info in infos)
        {
            bool queued = CreateShip(info, queue, out NpcShip? ship);
            if (queued && info.Controller == ContentModule.Current._spacePopController)
            {
                return;
            }

            if (created != null && ship != null)
            {
                created.Add(ship);
            }
        }
    }

    public void JumpIn(NpcShip? ship, uint gate)
    {
        AddShip(ship);
        SpaceObjects.JumpIn(ship!.GetId(), gate);
    }

    public NpcDirectives? FindShip(uint id)
    {
        foreach (ContentPlayer? player in Players)
        {
            NpcDirectives? npc = player!.Ship;
            if (npc != null && npc.Id == id)
            {
                return npc;
            }
        }
        return FindNpcShip(id);
    }

    public NpcShip? FindNpcShip(uint id)
    {
        foreach (NpcShip? ship in Ships)
        {
            if (ship!.Id == id)
            {
                return ship;
            }
        }
        return null;
    }

    public NpcShip? FindNpcShip(string nickname)
    {
        foreach (NpcShip? ship in Ships)
        {
            string name = ship!.Nickname;
            if (nickname == name)
            {
                return ship;
            }
        }
        return null;
    }

    public ControlledObject? FindObject(uint id)
    {
        ControlledObject? found = FindShip(id);
        if (found == null)
        {
            foreach (NpcPersonality npc in NpcObjects)
            {
                if (npc.Id == id)
                {
                    found = npc;
                }
            }
        }
        return found;
    }

    public uint FindObjectId(string nickname, uint mission)
    {
        if (nickname.Length == 0)
        {
            return 0;
        }

        if (nickname == PlayerShip.ScriptNickname)
        {
            ContentPlayer? player = ContentPlayer.FindByMission(mission);
            if (player == null && GameApi.SinglePlayer() && ContentModule.Current._players.Count != 0)
            {
                player = ContentModule.Current._players.First().Value;
            }
            return player != null && player.Ship != null ? player.Ship.Id : 0;
        }

        NpcShip? ship = FindNpcShip(nickname);
        if (ship != null)
        {
            return ship.GetId();
        }

        uint id = GameApi.GetNicknameId(nickname);
        return ShipAttitudes.IsSolar(id) ? id : 0;
    }

    public void SetShipsVoices(bool voicesOn)
    {
        foreach (NpcShip? ship in Ships)
        {
            ship!.SetQuiet(!voicesOn);
        }
    }

    public float GetShipDespawnRate(NpcShip? ship)
    {
        if (ship!.InTradeLane())
        {
            return -1.0f;
        }

        Vector position = ship.GetPosition();
        float nearest = 0;
        if (IsNearPlayer(position, 2500.0f, ref nearest))
        {
            return -1.0f;
        }
        if (GameApi.SinglePlayer() && IsSeenByPlayer(position, 4000.0f, 70.0f))
        {
            return -1.0f;
        }
        if (IsNearPlayerLaneEnd(position, 4000.0f) || IsNearPlayerLane(position, 2500.0f))
        {
            return -1.0f;
        }
        return GetDespawnRate(nearest);
    }

    public void UpdateShips(float delta)
    {
        if (Ships.Count == 0)
        {
            return;
        }

        List<NpcShip?> despawn = new();

        foreach (NpcShip? ship in Ships)
        {
            if (NpcDirectives.IsFollower(ship))
            {
                ResetDespawnTimer(ship);
                continue;
            }
            if (ship!.GetDespawnTime() == NoDespawnTime)
            {
                continue;
            }

            float rate = GetShipDespawnRate(ship) * delta;
            if (rate < 0.0f)
            {
                ResetDespawnTimer(ship);
                continue;
            }
            if (!CountDownDespawnTimer(ship, rate) || IsPlayerTarget(ship.Id))
            {
                continue;
            }

            if (ship.Leader == -1)
            {
                despawn.Add(ship);
                continue;
            }

            List<NpcDirectives?> group = NpcGroups.CollectFollowers(ship.GetLeaderId());

            bool seen = false;
            foreach (NpcDirectives? member in group)
            {
                if (ContentPlayer.FindByShip(member!.GetId()) != null || IsPlayerTarget(member.Id))
                {
                    seen = true;
                    break;
                }
            }

            if (!seen)
            {
                foreach (NpcDirectives? member in group)
                {
                    despawn.Add((NpcShip?)member);
                }
            }
        }

        foreach (NpcShip? ship in despawn)
        {
            ship!.Destroy();
        }
    }

    public void RemoveShip(uint id, bool destroy)
    {
        for (int index = 0; index < Ships.Count; index++)
        {
            NpcShip ship = Ships[index]!;
            if (ship.Id == id)
            {
                if (destroy)
                {
                    ship.Delete();
                }
                Ships.RemoveAt(index);
                return;
            }
        }
    }

    public void AddShip(NpcShip? ship)
    {
        Ships.Add(ship);
        ship!.SetSystem(this);
    }

    public void AddSolar(uint solar)
    {
        SpawnedSolars.Add(solar);
    }

    public void RemoveSolar(uint solar)
    {
        if (SpawnedSolars.Remove(solar))
        {
            int reputation = 0;
            if (SpaceObjects.GetReputation(solar, ref reputation))
            {
                Reputations.Free(reputation);
            }
        }

        FarSolars.Remove(solar);
    }

    public void SetFarSolar(uint solar, bool add)
    {
        if (add)
        {
            if (!FarSolars.Contains(solar))
            {
                FarSolars.Add(solar);
            }
        }
        else
        {
            FarSolars.Remove(solar);
        }
    }

    public List<uint> GetSolars()
    {
        return SpawnedSolars;
    }

    public void DestroySolars()
    {
        List<uint> solarList = new(SpawnedSolars);
        foreach (uint solar in solarList)
        {
            SpaceObjects.Destroy(solar, DestroyType.Vanish);
            RemoveSolar(solar);
        }
    }

    public void DespawnFarSolars()
    {
        if (FarSolars.Count == 0)
        {
            return;
        }

        List<uint> distant = new();
        foreach (uint solar in FarSolars)
        {
            Vector position = default;
            Matrix3 orientation = default;
            float nearest = 0;

            SpaceObjects.GetLocation(solar, ref position, ref orientation);
            if (!IsNearPlayer(position, SolarDespawnRange, ref nearest))
            {
                distant.Add(solar);
            }
        }

        foreach (uint solar in distant)
        {
            SpaceObjects.Destroy(solar, DestroyType.Vanish);
            RemoveSolar(solar);
        }
    }

    internal const float NoDespawnTime = -1.0f;
    internal const float SolarDespawnRange = 10000.0f;

    internal static bool IsDockTarget(VectorSet<uint> classes, int reputation, uint affiliation, uint objectId, ref ObjectType objectType)
    {
        if (GateLocks.IsDockDenied(objectId))
        {
            return false;
        }

        SpaceObjects.GetType(objectId, ref objectType);
        if (!DockPoints.CanDockWith(classes, reputation, affiliation, 0, objectId))
        {
            return false;
        }

        if ((objectType & ObjectType.Gates) == 0)
        {
            uint faction = reputation != -1 ? (uint)reputation : affiliation;
            if (!DockPoints.IsDockedAtFactionBase(faction, objectId))
            {
                return false;
            }
        }
        return true;
    }

    internal static float GetDespawnRate(float nearestDistanceSquared)
    {
        if (nearestDistanceSquared > 6250000.0f)
        {
            float rate = (float)((global::System.Math.Sqrt(nearestDistanceSquared) - 2500.0) * 0.01 + 1.0);
            return rate > 15.0f ? 15.0f : rate;
        }
        return 15.0f;
    }

    internal static void ResetDespawnTimer(NpcShip? ship)
    {
        if (ship!.DespawnTimer < ship.DespawnTime)
        {
            ship.SetDespawnTimer(ship.DespawnTime);
        }
    }

    internal static bool CountDownDespawnTimer(NpcShip? ship, float rate)
    {
        if (ship!.DespawnTimer < 0.0f)
        {
            return false;
        }

        ship.SetDespawnTimer(ship.DespawnTimer - rate);
        if (ship.DespawnTimer < 0.0f)
        {
            ship.SetDespawnTimer(0.0f);
            return true;
        }
        return false;
    }
}
