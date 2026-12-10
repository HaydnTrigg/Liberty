
namespace Liberty.Game.Content;
using static Liberty.Game.Content.TradeLanes_cpp;

public partial class TradeLaneRings
{
    public bool Equal(TradeLaneRings other)
    {
        return !empty() && !other.empty() && front().ring == other.front().ring;
    }
}

public partial class SystemInfo
{
    public StdVector<TradeLane> get_trade_lanes()
    {
        return lanes;
    }

    public int build_trade_lanes(StdMap<uint, TradeLaneRingInfo> rings)
    {
        lanes.clear();

        while (!rings.empty())
        {
            StdMap<uint, TradeLaneRingInfo>.Iterator it = rings.begin();
            TradeLane lane = new();

            lane.rings.push_back(MakeLaneRing(it.Value.second));
            lane.orientation.Orientation = it.Value.second.transform.Orientation;
            if (IsNullID(it.Value.second.prev_ring))
            {
                lane.start = it.Value.second.position;
            }
            if (IsNullID(it.Value.second.next_ring))
            {
                lane.end = it.Value.second.position;
            }

            uint first = it.Value.second.ring;
            uint prev = it.Value.second.prev_ring;
            uint next = it.Value.second.next_ring;
            rings.erase(it);

            uint id = first;
            for (StdMap<uint, TradeLaneRingInfo>.Iterator previous = rings.find(prev); previous != rings.end();
                previous = rings.find(prev))
            {
                TradeLaneRing made = MakeLaneRing(previous.Value.second);
                StdVector<TradeLaneRing>.Iterator before = lane.find_ring(id);
                lane.rings.insert(before, made);
                if (IsNullID(previous.Value.second.prev_ring))
                {
                    lane.start = previous.Value.second.position;
                }
                id = prev;
                prev = previous.Value.second.prev_ring;
                rings.erase(previous);
            }

            id = first;
            for (StdMap<uint, TradeLaneRingInfo>.Iterator following = rings.find(next); following != rings.end();
                following = rings.find(next))
            {
                TradeLaneRing made = MakeLaneRing(following.Value.second);
                StdVector<TradeLaneRing>.Iterator behind = lane.find_ring(id) + 1;
                lane.rings.insert(behind, made);
                if (IsNullID(following.Value.second.next_ring))
                {
                    lane.end = following.Value.second.position;
                }
                id = next;
                next = following.Value.second.next_ring;
                rings.erase(following);
            }

            lanes.push_back(lane);
        }

        return lanes.size();
    }

    public int load_trade_lanes()
    {
        lanes.clear();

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
            rings.push_back(new TradeLaneRing(found[(int)i], position, new Transform(orientation, new Vector(0.0f, 0.0f, 0.0f))));

            uint next = 0;
            uint prev = 0;

            Pub.SpaceObj.GetTradelaneNextAndPrev(found[(int)i], ref next, ref prev);
            while (next != 0)
            {
                Vector next_position = default;
                Matrix3 next_orientation = default;

                Pub.SpaceObj.GetLocation(next, ref next_position, ref next_orientation);
                rings.push_back(new TradeLaneRing(next, next_position, new Transform(next_orientation, new Vector(0.0f, 0.0f, 0.0f))));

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
                if (Pub.SpaceObj.GetTradelaneNextAndPrev(ring, ref next, ref prev) != 0)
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
                rings.insert(rings.begin(), new TradeLaneRing(prev, prev_position, new Transform(prev_orientation, new Vector(0.0f, 0.0f, 0.0f))));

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
                if (Pub.SpaceObj.GetTradelaneNextAndPrev(ring, ref next, ref prev) != 0)
                {
                    break;
                }
            }

            TradeLane lane = new();
            lane.rings.CopyFrom(rings);
            lane.start = rings.front().position;
            lane.orientation = rings.front().transform;
            lane.end = rings.back().position;
            lanes.push_back(lane);
        }

        foreach (TradeLane lane in lanes)
        {
            uint affiliation = unchecked((uint)(-1));
            float chance = 0.0f;

            for (uint i = 0; i < (uint)lane.rings.size(); i++)
            {
                TradeLaneRing ring = lane.rings[(int)i];
                lane_index[ring.ring] = lane;

                int rep = -1;
                Pub.SpaceObj.GetSolarRep(ring.ring, ref rep);
                Pub.Reputation.GetAffiliation(rep, ref affiliation);

                TradeLaneTarget target = new();
                target.ring = (int)i;
                find_attack_zones(ring.ring, ring.position, affiliation, target);

                float weight = 0.0f;
                foreach (ref StdPair<SystemZone?, float> zone in target.zones)
                {
                    if (zone.second > weight)
                    {
                        weight = zone.second;
                    }
                }
                if (weight > chance)
                {
                    chance = weight;
                }

                if (!target.zones.empty())
                {
                    lane.targets.push_back(new StdPair<TradeLaneTarget, float>(target, weight));
                }
            }

            lane.attack_chance = chance;
        }

        return lanes.size();
    }

    public void find_attack_zones(uint ring, in Vector position, uint affiliation, TradeLaneTarget target)
    {
        StdVector<SystemZone?> zones_at = new();
        StdVector<SystemZone?> fields = new();
        StdVector<SystemZone?> others = new();
        bool empty = false;

        GetZonesAt(this, new Transform(position), zones_at, fields, others, ref empty);

        foreach (StdVector<SystemZone?> list in new StdVector<SystemZone?>[] { zones_at, fields })
        {
            foreach (SystemZone? zone in list)
            {
                if (zone!.path == null)
                {
                    continue;
                }

                float hostile = 0;
                float hostile_to = 0;
                GetHostileShares(zone.get_population()!, affiliation, ref hostile, ref hostile_to);
                if (hostile_to > 0.0f)
                {
                    float weight = zone.get_attack_weight();
                    if (weight > 0.0f)
                    {
                        target.zones.push_back(new StdPair<SystemZone?, float>(zone, weight));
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

        StdVector<TradeLaneRing>.Iterator first = lane.find_ring(from);
        StdVector<TradeLaneRing>.Iterator second = lane.find_ring(to);
        return first != lane.rings.end() && second == first + 1 ? 1 : -1;
    }

    public bool get_trade_lane(uint ring, StdVector<TradeLaneRing> rings)
    {
        StdMap<uint, TradeLane?>.Iterator it = lane_index.find(ring);
        if (it == lane_index.end())
        {
            return false;
        }

        rings.CopyFromDeep(it.Value.second!.rings);
        return true;
    }

    public bool find_trade_lane(uint ring, ref TradeLane? lane)
    {
        StdMap<uint, TradeLane?>.Iterator it = lane_index.find(ring);
        if (it == lane_index.end())
        {
            lane = null;
            return false;
        }

        lane = it.Value.second;
        return true;
    }

    public void find_lanes(in Vector pos, float radius, VectorSet<TradeLane?> found)
    {
        found.clear();

        float radius_squared = radius * radius;
        foreach (TradeLane lane in lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, ref nearest) < radius_squared)
            {
                found.insert(lane);
            }
        }
    }

    public void find_lane_rings(in Vector pos, float radius, VectorSet<TradeLaneRings> found)
    {
        found.clear();

        float radius_squared = radius * radius;
        foreach (TradeLane lane in lanes)
        {
            Vector nearest = default;
            if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, ref nearest) < radius_squared)
            {
                found.insert(lane.rings.Clone());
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

        StdVector<uint> lane_ships = direction == 1 ? lane.forward : lane.backward;
        if (lane_ships.empty())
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
            lane.forward.push_back(ship);
        }
        else
        {
            lane.backward.push_back(ship);
        }
    }

    public void leave_trade_lane(uint ship, uint ring)
    {
        StdVector<TradeLane>.Iterator lane;
        StdVector<TradeLane>.Iterator last;
        if (ring != 0)
        {
            TradeLane? ring_lane = find_lane(ring);
            if (ring_lane == null)
            {
                return;
            }

            lane = Std.find(lanes.begin(), lanes.end(), ring_lane);
            last = lane + 1;
        }
        else
        {
            lane = lanes.begin();
            last = lanes.end();
        }

        bool removed = false;
        for (; lane != last; ++lane)
        {
            StdVector<uint>.Iterator it = Std.find(lane.Value.forward.begin(), lane.Value.forward.end(), ship);
            if (it != lane.Value.forward.end())
            {
                lane.Value.forward.erase(it);
                lane.Value.forward_time = (float)Globals.GetGameTime();
                removed = true;
                continue;
            }

            if (!removed)
            {
                it = Std.find(lane.Value.backward.begin(), lane.Value.backward.end(), ship);
                if (it != lane.Value.backward.end())
                {
                    lane.Value.backward.erase(it);
                    lane.Value.backward_time = (float)Globals.GetGameTime();
                    removed = true;
                }
            }
        }
    }

    public void attack_trade_lane(PlayerShip? ship, int direction, int index, ref TradeLane? lane)
    {
        if ((FindPlayerByShip(ship!.get_id())!.get_flags() & 8) != 0)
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
        while (!targets.empty() && target == null)
        {
            StdVector<StdPair<TradeLaneTarget, float>>.Iterator pick = targets.Pick();
            if ((direction == 1 && pick.Value.first.ring > index + 1) || (direction == -1 && pick.Value.first.ring < index - 1))
            {
                float nearest = 0;
                if (!is_near_player(lane.rings[pick.Value.first.ring].position, LANE_ATTACK_PLAYER_RANGE, ref nearest))
                {
                    target = pick.Value.first;
                    continue;
                }
            }
            targets.erase(pick);
        }

        if (target == null)
        {
            return;
        }

        SystemZone? zone = target.zones.Pick().Value.first;
        weighted_vector<Encounter> zone_encounters = zone!.population.encounters;

        uint start_ring = lane.rings[target.ring].ring;
        int rep = 0;
        uint affiliation = 0;
        Pub.SpaceObj.GetSolarRep(start_ring, ref rep);
        Pub.Reputation.GetAffiliation(rep, ref affiliation);

        StdVector<uint> encounters = new();
        encounters.reserve(zone_encounters.size());
        for (uint i = 0; i < (uint)zone_encounters.size(); i++)
        {
            weighted_vector<uint> factions = new();
            GetHostileFactions(zone_encounters[(int)i].first.factions, affiliation, factions);
            if (!factions.empty())
            {
                encounters.push_back(i);
            }
        }

        if (encounters.empty())
        {
            return;
        }

        int count = encounters.size();
        Encounter encounter = zone_encounters[(int)encounters[CRuntime.rand() * count / 0x8000]].first;
        EncounterFormation formation = encounter.formations.front();
        weighted_vector<uint> hostile = new();
        GetHostileFactions(formation.factions, affiliation, hostile);

        using global::Liberty.Game.Runtime.ComPtr<RandomEncounterParams> @params = new();
        CreateEncounterParams(3, ref @params.Out());

        TLParams lane_params = (TLParams)@params.ptr!;
        lane_params.target_lane = start_ring;
        @params.ptr!.target_ship = start_ring;
        @params.ptr.target = start_ring;
        lane_params.direction = direction;
        lane_params.zone = zone;
        StdVector<StdPair<uint, float>>.Iterator picked = hostile.Pick();
        if (picked == hostile.end())
        {
            return;
        }
        @params.ptr.faction = (int)picked.Value.first;
        @params.ptr.system = this;

        Vector offset = new Vector(0.0f, 0.0f, (float)(1400 * direction));
        @params.ptr.spawns.push_back(new StdPair<Vector, float>(offset, 80.0f));
        @params.ptr.encounters = 1;
        @params.ptr.client = g_space_pop_controller;

        for (int n = 0; n < @params.ptr.encounters; n++)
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
                VectorSet<uint> classes = new();
                classes.CopyFrom(ships.classes);
                group.choices.push_back(new StdPair<VectorSet<uint>, float>(classes, 1.0f));
            }

            @params.ptr.groups.push_back(new StdPair<RandomEncounterParams.ShipGroup, float>(group, 1.0f));
        }

        @params.ptr.spawn(false);
    }
}

internal static partial class TradeLanes_cpp
{
    internal const float LANE_ATTACK_PLAYER_RANGE = 5000.0f;

    internal static void GetHostileFactions(weighted_vector<uint> factions, uint affiliation, weighted_vector<uint> hostile)
    {
        weighted_vector<uint> all = factions.Clone();

        hostile.clear();
        foreach (ref StdPair<uint, float> faction in all)
        {
            if ((GetAttitude(faction.first, affiliation) & ATTITUDE_FLAG_HOSTILE) != 0)
            {
                hostile.push_back(faction);
            }
        }
    }

    internal static TradeLaneRing MakeLaneRing(TradeLaneRingInfo info)
    {
        return new TradeLaneRing(info.ring, info.position, info.transform, info.reputation);
    }
}
