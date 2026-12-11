
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using static Liberty.Game.Content.TradeLanes_cpp;

public partial class TradeLaneRings
{
    public bool Equals(TradeLaneRings? other)
    {
        return other != null && Count > 0 && other.Count > 0 && this[0].ring == other[0].ring;
    }
}

public partial class SystemInfo
{
    public List<TradeLane> get_trade_lanes()
    {
        return lanes;
    }

    public void build_trade_lanes(SortedDictionary<uint, TradeLaneRingInfo> rings)
    {
        lanes.Clear();

        while (rings.Count != 0)
        {
            (uint key, TradeLaneRingInfo start) = rings.First();
            TradeLane lane = new();

            lane.rings.Add(MakeLaneRing(start));
            lane.orientation.Orientation = start.transform.Orientation;
            if (IsNullID(start.prev_ring))
            {
                lane.start = start.position;
            }
            if (IsNullID(start.next_ring))
            {
                lane.end = start.position;
            }

            uint first = start.ring;
            uint prev = start.prev_ring;
            uint next = start.next_ring;
            rings.Remove(key);

            uint id = first;
            while (rings.Remove(prev, out TradeLaneRingInfo? previous))
            {
                TradeLaneRing made = MakeLaneRing(previous);
                lane.rings.Insert(lane.find_ring(id), made);
                if (IsNullID(previous.prev_ring))
                {
                    lane.start = previous.position;
                }
                id = prev;
                prev = previous.prev_ring;
            }

            id = first;
            while (rings.Remove(next, out TradeLaneRingInfo? following))
            {
                TradeLaneRing made = MakeLaneRing(following);
                lane.rings.Insert(lane.find_ring(id) + 1, made);
                if (IsNullID(following.next_ring))
                {
                    lane.end = following.position;
                }
                id = next;
                next = following.next_ring;
            }

            lanes.Add(lane);
        }
    }

    public void load_trade_lanes()
    {
        lanes.Clear();

        global::System.Span<uint> found = stackalloc uint[128];
        uint count = 0;

        Pub.System.ScanObjects(system_id, found, 128, new Vector(0.0f, 0.0f, 0.0f), -1.0f, OBJ_TRADELANE_RING, ref count);
        for (uint i = 0; i < count; i++)
        {
            if (found[(int)i] == 0)
            {
                continue;
            }

            TradeLaneRings rings = new();
            Vector position = default;
            Matrix3 orientation = default;

            Pub.SpaceObj.GetLocation(found[(int)i], ref position, ref orientation);
            rings.Add(new TradeLaneRing(found[(int)i], position, new Transform(orientation, new Vector(0.0f, 0.0f, 0.0f))));

            uint next = 0;
            uint prev = 0;

            Pub.SpaceObj.GetTradelaneNextAndPrev(found[(int)i], ref next, ref prev);
            while (next != 0)
            {
                Vector next_position = default;
                Matrix3 next_orientation = default;

                Pub.SpaceObj.GetLocation(next, ref next_position, ref next_orientation);
                rings.Add(new TradeLaneRing(next, next_position, new Transform(next_orientation, new Vector(0.0f, 0.0f, 0.0f))));

                uint j;
                for (j = i; j < count; j++)
                {
                    if (found[(int)j] == next)
                    {
                        found[(int)j] = 0;
                        break;
                    }
                }
                if (j == count)
                {
                    for (int k = (int)i - 1; k >= 0; k--)
                    {
                        if (found[k] == next)
                        {
                            found[k] = 0;
                        }
                    }
                }

                uint ring = next;
                if (!Pub.SpaceObj.GetTradelaneNextAndPrev(ring, ref next, ref prev))
                {
                    break;
                }
            }

            Pub.SpaceObj.GetTradelaneNextAndPrev(found[(int)i], ref next, ref prev);
            while (prev != 0)
            {
                Vector prev_position = default;
                Matrix3 prev_orientation = default;

                Pub.SpaceObj.GetLocation(prev, ref prev_position, ref prev_orientation);
                rings.Insert(0, new TradeLaneRing(prev, prev_position, new Transform(prev_orientation, new Vector(0.0f, 0.0f, 0.0f))));

                for (int k = (int)i - 1; k >= 0; k--)
                {
                    if (found[k] == prev)
                    {
                        found[k] = 0;
                    }
                }
                for (uint j = i; j < count; j++)
                {
                    if (found[(int)j] == prev)
                    {
                        found[(int)j] = 0;
                        break;
                    }
                }

                uint ring = prev;
                if (!Pub.SpaceObj.GetTradelaneNextAndPrev(ring, ref next, ref prev))
                {
                    break;
                }
            }

            TradeLane lane = new();
            lane.rings.CopyFrom(rings);
            lane.start = rings[0].position;
            lane.orientation = rings[0].transform;
            lane.end = rings[^1].position;
            lanes.Add(lane);
        }

        foreach (TradeLane lane in lanes)
        {
            uint affiliation = unchecked((uint)(-1));
            float chance = 0.0f;

            for (uint i = 0; i < (uint)lane.rings.Count; i++)
            {
                TradeLaneRing ring = lane.rings[(int)i];
                lane_index[ring.ring] = lane;

                int rep = -1;
                Pub.SpaceObj.GetSolarRep(ring.ring, ref rep);
                Pub.Reputation.GetAffiliation(rep, ref affiliation);

                TradeLaneTarget target = new();
                target.ring = (int)i;
                find_attack_zones(ring.position, affiliation, target);

                float weight = 0.0f;
                foreach ((SystemZone? _, float zone_weight) in target.zones)
                {
                    if (zone_weight > weight)
                    {
                        weight = zone_weight;
                    }
                }
                if (weight > chance)
                {
                    chance = weight;
                }

                if (target.zones.Count != 0)
                {
                    lane.targets.Add((target, weight));
                }
            }

            lane.attack_chance = chance;
        }
    }

    public void find_attack_zones(in Vector position, uint affiliation, TradeLaneTarget target)
    {
        List<SystemZone?> zones_at = new();
        List<SystemZone?> fields = new();
        List<SystemZone?> others = new();
        bool empty = false;

        GetZonesAt(this, new Transform(position), zones_at, fields, others, ref empty);

        foreach (List<SystemZone?> list in new List<SystemZone?>[] { zones_at, fields })
        {
            foreach (SystemZone? zone in list)
            {
                if (zone!.path == null)
                {
                    continue;
                }

                if (GetHostileToShare(zone.get_population()!, affiliation) > 0.0f)
                {
                    float weight = zone.get_attack_weight();
                    if (weight > 0.0f)
                    {
                        target.zones.Add((zone, weight));
                    }
                }
            }
        }
    }

    public int get_lane_direction(uint from, uint to)
    {
        TradeLane? lane = from != 0 && to != 0 ? find_lane(from) : null;
        if (lane == null)
        {
            return 0;
        }

        int first = lane.find_ring(from);
        int second = lane.find_ring(to);
        return first != lane.rings.Count && second == first + 1 ? 1 : -1;
    }

    public bool get_trade_lane(uint ring, List<TradeLaneRing> rings)
    {
        if (!lane_index.TryGetValue(ring, out TradeLane? lane))
        {
            return false;
        }

        TradeLaneRings.CopyRings(lane!.rings, rings);
        return true;
    }

    public bool find_trade_lane(uint ring, ref TradeLane? lane)
    {
        if (!lane_index.TryGetValue(ring, out lane))
        {
            lane = null;
            return false;
        }
        return true;
    }

    public void find_lanes(in Vector pos, float radius, VectorSet<TradeLane?> found)
    {
        found.Clear();

        float radius_squared = radius * radius;
        foreach (TradeLane lane in lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, ref nearest) < radius_squared)
            {
                found.AddUnique(lane);
            }
        }
    }

    public void find_lane_rings(in Vector pos, float radius, VectorSet<TradeLaneRings> found)
    {
        found.Clear();

        float radius_squared = radius * radius;
        foreach (TradeLane lane in lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, ref nearest) < radius_squared)
            {
                found.AddUnique(lane.rings.Clone());
            }
        }
    }

    public bool get_nearest_lane_ship(int direction, uint ring, in Vector position, ref float distance)
    {
        TradeLane? lane = find_lane(ring);
        if (lane == null)
        {
            return false;
        }

        List<uint> lane_ships = direction == 1 ? lane.forward : lane.backward;
        if (lane_ships.Count == 0)
        {
            return false;
        }

        float nearest = -1.0f;
        Vector nearest_position = default;
        foreach (uint ship in lane_ships)
        {
            Vector ship_position = default;
            Matrix3 orientation = default;
            Pub.SpaceObj.GetLocation(ship, ref ship_position, ref orientation);

            float squared = (position - ship_position).MagnitudeSquared();
            if (nearest == -1.0f || squared < nearest)
            {
                nearest = squared;
                nearest_position = ship_position;
            }
        }

        nearest = global::System.MathF.Sqrt(nearest);
        distance = nearest;

        float along = Vector.Dot(position - nearest_position, lane.orientation.Orientation.GetK());
        if (direction == 1 ? along < 0.0f : along > 0.0f)
        {
            distance = -nearest;
        }
        return true;
    }

    public float get_lane_idle_time(int direction, uint ring)
    {
        TradeLane? lane = find_lane(ring);
        if (lane == null)
        {
            return -1.0f;
        }

        float time = direction == 1 ? lane.forward_time : lane.backward_time;
        if (time != -1.0f)
        {
            return (float)(Globals.GetGameTime() - time);
        }
        return -1.0f;
    }

    public void enter_trade_lane(uint ring, int direction, uint ship)
    {
        TradeLane? lane = find_lane(ring);
        if (lane == null)
        {
            return;
        }

        if (direction == 1)
        {
            lane.forward.Add(ship);
        }
        else
        {
            lane.backward.Add(ship);
        }
    }

    public void leave_trade_lane(uint ship, uint ring)
    {
        int first;
        int last;
        if (ring != 0)
        {
            TradeLane? ring_lane = find_lane(ring);
            if (ring_lane == null)
            {
                return;
            }

            first = lanes.IndexOf(ring_lane);
            last = first + 1;
        }
        else
        {
            first = 0;
            last = lanes.Count;
        }

        bool removed = false;
        for (int index = first; index != last; ++index)
        {
            TradeLane lane = lanes[index];
            if (lane.forward.Remove(ship))
            {
                lane.forward_time = (float)Globals.GetGameTime();
                removed = true;
                continue;
            }

            if (!removed && lane.backward.Remove(ship))
            {
                lane.backward_time = (float)Globals.GetGameTime();
                removed = true;
            }
        }
    }

    public void attack_trade_lane(PlayerShip? ship, int direction, int index, ref TradeLane? lane)
    {
        if (FindPlayerByShip(ship!.get_id())!.get_flags().HasFlag(PlayerFlags.NoTradeLaneAttacks))
        {
            return;
        }

        if (!(Globals.GetGameTime() - lane!.attack_time > 180.0 || lane.attack_time == 0.0f))
        {
            return;
        }

        lane.attack_time = (float)Globals.GetGameTime();
        if (!RandomChance(lane.attack_chance))
        {
            return;
        }

        foreach (TradeLaneRing ring in lane.rings)
        {
            float health = 0;
            Pub.SpaceObj.GetRelativeHealth(ring.ring, ref health);
            if (health == 0.0f)
            {
                return;
            }
        }

        weighted_vector<TradeLaneTarget> targets = lane.targets.Clone();
        TradeLaneTarget? target = null;
        while (targets.Count != 0 && target == null)
        {
            int pick = targets.Pick();
            TradeLaneTarget candidate = targets[pick].value;
            if ((direction == 1 && candidate.ring > index + 1) || (direction == -1 && candidate.ring < index - 1))
            {
                float nearest = 0;
                if (!is_near_player(lane.rings[candidate.ring].position, LANE_ATTACK_PLAYER_RANGE, ref nearest))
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

        SystemZone? zone = target.zones[target.zones.Pick()].value;
        weighted_vector<Encounter> zone_encounters = zone!.population.encounters;

        uint start_ring = lane.rings[target.ring].ring;
        int rep = 0;
        uint affiliation = 0;
        Pub.SpaceObj.GetSolarRep(start_ring, ref rep);
        Pub.Reputation.GetAffiliation(rep, ref affiliation);

        List<uint> encounters = new(zone_encounters.Count);
        for (uint i = 0; i < (uint)zone_encounters.Count; i++)
        {
            weighted_vector<uint> factions = [];
            GetHostileFactions(zone_encounters[(int)i].value.factions, affiliation, factions);
            if (factions.Count != 0)
            {
                encounters.Add(i);
            }
        }

        if (encounters.Count == 0)
        {
            return;
        }

        int count = encounters.Count;
        Encounter encounter = zone_encounters[(int)encounters[GameRandom.Next(count)]].value;
        EncounterFormation formation = encounter.formations[0];
        weighted_vector<uint> hostile = new();
        GetHostileFactions(formation.factions, affiliation, hostile);

        RandomEncounterParams? @params = CreateEncounterParams(3);

        TLParams lane_params = (TLParams)@params!;
        lane_params.target_lane = start_ring;
        @params!.target_ship = start_ring;
        @params.target = start_ring;
        lane_params.direction = direction;
        lane_params.zone = zone;
        int picked = hostile.Pick();
        if (picked == -1)
        {
            return;
        }
        @params.faction = (int)hostile[picked].value;
        @params.system = this;

        Vector offset = new Vector(0.0f, 0.0f, (float)(1400 * direction));
        @params.spawns.Add((offset, 80.0f));
        @params.encounters = 1;
        @params.client = ContentModule.Current.g_space_pop_controller;

        for (int n = 0; n < @params.encounters; n++)
        {
            RandomEncounterParams.ShipGroup group = new();

            if (!formation.formation_by_class.IsEmpty())
            {
                FindFactionProps(formation.faction)!.get_formation(formation.formation_by_class.id, ref group.name.id);
            }
            else
            {
                group.name.id = formation.formation.id;
            }

            group.formation = FindFormation(group.name.id);
            group.min_ships = 0;
            group.max_ships = 0;
            foreach (FormationShip ships in formation.ships)
            {
                group.min_ships += ships.lowest;
                group.max_ships += ships.highest;
                group.choices.Add((new VectorSet<uint>(ships.classes), 1.0f));
            }

            @params.groups.Add((group, 1.0f));
        }

        @params.spawn(false);
    }
}

internal static partial class TradeLanes_cpp
{
    internal const float LANE_ATTACK_PLAYER_RANGE = 5000.0f;

    internal static void GetHostileFactions(weighted_vector<uint> factions, uint affiliation, weighted_vector<uint> hostile)
    {
        weighted_vector<uint> all = factions.Clone();

        hostile.Clear();
        foreach ((uint value, float weight) faction in all)
        {
            if (GetAttitude(faction.value, affiliation) == Attitude.Hostile)
            {
                hostile.Add(faction);
            }
        }
    }

    internal static TradeLaneRing MakeLaneRing(TradeLaneRingInfo info)
    {
        return new TradeLaneRing(info.ring, info.position, info.transform);
    }
}
