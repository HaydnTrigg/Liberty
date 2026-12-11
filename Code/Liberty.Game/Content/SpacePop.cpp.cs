
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.SpacePop_cpp;

public partial class SpacePop
{
    public SpacePop(uint id)
    {
        ContentModule.Current.g_space_pop_controller = id;
        Pub.Controller.SetHeartbeatInterval(ContentModule.Current.g_space_pop_controller, 3.0f);
    }

    public void populate_at(SystemInfo? system, PlayerShip? ship, in Vector position)
    {
        if (InObstacle(system.get_id(), position))
        {
            return;
        }

        List<SystemZone?> zones = new();
        List<SystemZone?> fields = new();
        List<SystemZone?> others = new();
        Transform place = new Transform(position);
        bool empty = false;
        GetZonesAt(system, place, zones, fields, others, ref empty);
        if (!empty)
        {
            populate_zones(system, ship, place, zones, fields);
        }
    }

    public void populate_lane(SystemInfo? system, TradeLane? lane, int index, PlayerShip? ship)
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();
        Pub.SpaceObj.GetLocation(lane.rings[index].ring, ref position, ref orientation);

        Vector previous = default;
        Matrix3 previous_orientation = new Matrix3();
        Pub.SpaceObj.GetLocation(lane.rings[index == 0 ? 1 : index - 1].ring, ref previous, ref previous_orientation);

        Vector direction = position - previous;
        direction.Normalize();
        populate_at(system, ship, direction * 1200.0f + position);
    }

    public void populate()
    {
        foreach (KeyValuePair<uint, MPlayer?> entry in ContentModule.Current.g_players)
        {
            PlayerShip? ship = entry.Value.ship;
            if (ship == null || ship.in_trade_lane())
            {
                continue;
            }

            SystemInfo? system = entry.Value.get_system();
            Transform place = ship.get_transform();
            Vector velocity = default;
            Vector angular = default;
            ship.get_motion(ref velocity, ref angular);

            List<SystemZone?> zones = new();
            List<SystemZone?> fields = new();
            List<SystemZone?> others = new();
            bool empty = false;
            GetZonesAt(system, place, zones, fields, others, ref empty);
            if (!empty)
            {
                if (!Pub.SinglePlayer())
                {
                    others.Clear();
                }
                populate_moving(system, ship, place, velocity, zones, fields, others);
            }
        }
    }

    public void populate_moving(SystemInfo? system, PlayerShip? ship, in Transform place, in Vector velocity, List<SystemZone?> zones, List<SystemZone?> fields, List<SystemZone?> others)
    {
        uint density = 0;
        foreach (SystemZone? zone in zones)
        {
            if (zone.population.get_density() > density)
            {
                density = zone.population.get_density();
            }
        }
        foreach (SystemZone? field_zone in fields)
        {
            uint field_share_density = (uint)FloatToLong(field_zone.population.get_density() * FIELD_SHARE);
            if (field_share_density > density)
            {
                density = field_share_density;
            }
        }

        float time = (float)Globals.GetGameTime();
        List<SpawnObstacle> obstacles = GetEncounterZones(system.get_id());
        if (!CheckObstacles(place.Translation, obstacles, true, false))
        {
            return;
        }

        int spawned = 0;
        for (int index = 0; index < zones.Count && spawned == 0; index++)
        {
            SpawnLocation location = new SpawnLocation(false, 0, ContentModule.Current.g_space_pop_controller, ship, place, velocity, obstacles);
            spawned = zones[index].population.spawn(location, time, 1.0f, density);
        }

        for (int index = 0; index < fields.Count && spawned == 0; index++)
        {
            SpawnLocation location = new SpawnLocation(false, 1, ContentModule.Current.g_space_pop_controller, ship, place, velocity, obstacles);
            spawned = fields[index].population.spawn(location, time, 1.0f, density);
        }

        for (int index = 0; index < others.Count && spawned == 0; index++)
        {
            ZonePopulation population = others[index].population;
            SpawnLocation location = new SpawnLocation(false, 2, ContentModule.Current.g_space_pop_controller, ship,
                new Transform(place.RotateTranslate(new Vector(0.0f, 0.0f, SPAWN_RANGE * -2.0f))), new Vector(0.0f, 0.0f, 0.0f),
                obstacles);
            uint ahead = (uint)FloatToLong(population.get_density() * AHEAD_SHARE);
            spawned = population.spawn(location, time, 1.0f, ahead);
        }
    }

    public void populate_zones(SystemInfo? system, PlayerShip? ship, in Transform place, List<SystemZone?> zones, List<SystemZone?> fields)
    {
        uint density = 0;
        foreach (SystemZone? zone in zones)
        {
            if (zone.population.get_density() > density)
            {
                density = zone.population.get_density();
            }
        }
        foreach (SystemZone? field_zone in fields)
        {
            uint field_share_density = (uint)FloatToLong(field_zone.population.get_density() * FIELD_SHARE);
            if (field_share_density > density)
            {
                density = field_share_density;
            }
        }

        int most = (int)density;
        if (!Pub.SinglePlayer())
        {
            most = (int)density - CountShipsInView(system, place, DENSITY_RANGE_MP, 0.0f, default);
        }

        List<float> zone_shares = new();
        List<float> field_shares = new();
        GetZoneShares(zones, fields, zone_shares, field_shares);

        float time = (float)Globals.GetGameTime();
        List<SpawnObstacle> obstacles = GetEncounterZones(system.get_id());
        if (!CheckObstacles(place.Translation, obstacles, true, false))
        {
            return;
        }

        int spawned = 0;
        Transform place_copy = place;
        void spawn_share(SystemZone? zone, float zone_share)
        {
            SpawnLocation location = new SpawnLocation(true, 0, ContentModule.Current.g_space_pop_controller, ship, place_copy, new Vector(0.0f, 0.0f, 0.0f), obstacles);
            float share = zone_share == 0.0f ? -1.0f : zone_share;
            float ships = most * share;
            if (ships <= 0.0f)
            {
                return;
            }
            if (ships < 1.0f)
            {
                ships = 1.0f;
            }

            uint max = (uint)FloatToInt(ships);
            int count = 0;
            int created;
            do
            {
                created = zone.population.spawn_ships(location, time, max);
                count += created;
                if (ship != null)
                {
                    ship.update(0.0f);
                }
            }
            while (created != 0 && count < ships);
            spawned += count;
        }

        for (uint i = 0; i < (uint)zones.Count && spawned < most; i++)
        {
            spawn_share(zones[(int)i], zone_shares[(int)i]);
        }
        for (uint i = 0; i < (uint)fields.Count && spawned < most; i++)
        {
            spawn_share(fields[(int)i], field_shares[(int)i]);
        }
    }

    public override void handle_message(int message, object? data)
    {
        switch (message)
        {
            case (int)CONTROLLER_MSG_HEARTBEAT:
                if (GetRandomPop())
                {
                    populate();
                }
                break;

            case (int)CONTROLLER_MSG_SYSTEM_ENTER:
                if (GetRandomPop())
                {
                    SystemEnterMessage enter = (SystemEnterMessage)data;
                    MPlayer? player = FindPlayer(enter.client);
                    if (player != null && player.ship != null && enter.fromSystem != 0)
                    {
                        populate_at(player.get_system(), player.ship, enter.position);
                    }
                }
                break;

            case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
                if (GetRandomPop())
                {
                    MPlayer? player = FindPlayer(((PlayerLaunchedMessage)data).client);
                    if (player == null || player.ship == null)
                    {
                        break;
                    }
                    Vector position = player.ship.get_position();
                    populate_at(player.get_system(), player.ship, position);
                }
                break;

            case (int)CONTROLLER_MSG_TRADELANE_ENTER:
            {
                TradelaneMessage enter = (TradelaneMessage)data;
                SystemInfo? system = GetSystemInfo(enter.system);
                if (system == null || system.find_ship(enter.ship) == null)
                {
                    break;
                }

                TradeLane? lane = null;
                if (!system.find_trade_lane(enter.ring1, ref lane))
                {
                    break;
                }

                uint entry = unchecked((uint)-1);
                uint target = unchecked((uint)-1);
                for (uint i = 0; i < (uint)lane.rings.Count; i++)
                {
                    if (lane.rings[(int)i].ring == enter.ring1)
                    {
                        entry = i;
                        if (target != unchecked((uint)-1))
                        {
                            break;
                        }
                    }
                    else if (lane.rings[(int)i].ring == enter.ring2)
                    {
                        target = i;
                        if (entry != unchecked((uint)-1))
                        {
                            break;
                        }
                    }
                }

                if (!GetRandomPop())
                {
                    break;
                }

                MPlayer? player = FindPlayerByShip(enter.ship);
                if (player == null)
                {
                    break;
                }

                PlayerShip? ship = player.ship;
                if (entry < target)
                {
                    if (GetTradelaneAttacks())
                    {
                        system.attack_trade_lane(ship, 1, (int)entry, ref lane);
                    }
                    int last = lane.rings.Count - 1;
                    populate_lane(system, lane, last, ship);
                }
                else
                {
                    if (GetTradelaneAttacks())
                    {
                        system.attack_trade_lane(ship, -1, (int)entry, ref lane);
                    }
                    int first = 0;
                    populate_lane(system, lane, first, ship);
                }
                break;
            }
        }
    }
}

public static partial class Globals
{
    public static void AddEncounterShip(PlayerShip? ship, NpcShipInfo? info)
    {
        if (!ContentModule.Current.g_att_clamp && !FindPlayerByShip(ship.get_id()).get_flags().HasFlag(PlayerFlags.ClampAttitudes))
        {
            return;
        }

        global::System.Span<uint> ids = stackalloc uint[64];
        uint count = 0;
        Pub.System.ScanObjects(ship.get_system().get_id(), ids, 64, new Vector(0.0f, 0.0f, 0.0f), -1.0f, OBJ_SHIPS, ref count);

        int rep = info.rep.@object.get_rep();
        for (uint i = 0; i < count; i++)
        {
            bool clamp = info.controller == ContentModule.Current.g_space_pop_controller;
            NpcShip? npc = ship.get_system().find_npc_ship(ids[(int)i]);
            if (npc != null)
            {
                clamp = npc.is_space_pop() != clamp;
            }
            else if (FindPlayerByShip(ids[(int)i]) == null)
            {
                continue;
            }

            if (clamp)
            {
                int other_rep = 0;
                float attitude = 0.0f;
                Pub.SpaceObj.GetRep(ids[(int)i], ref other_rep);
                Pub.Reputation.GetAttitude(rep, other_rep, ref attitude);
                if (attitude < HOSTILE_CLAMP)
                {
                    Pub.Reputation.SetAttitude(rep, other_rep, HOSTILE_CLAMP);
                }
                Pub.Reputation.GetAttitude(other_rep, rep, ref attitude);
                if (attitude < HOSTILE_CLAMP)
                {
                    Pub.Reputation.SetAttitude(other_rep, rep, HOSTILE_CLAMP);
                }
            }
        }
    }

    public static bool GetHostileClamp()
    {
        return ContentModule.Current.s_hostile_clamp_on;
    }

    public static void SetHostileClamp(bool on)
    {
        ContentModule.Current.s_hostile_clamp_on = on;
    }

    public static void SetRpopSolarDetection(bool detect)
    {
        if (Pub.SinglePlayer())
        {
            ContentModule.Current.s_rpop_solar_detection = detect;
        }
    }

    public static bool GetRpopSolarDetection()
    {
        return Pub.SinglePlayer() ? ContentModule.Current.s_rpop_solar_detection : true;
    }

    public static void SetRandomPop(bool on)
    {
        ContentModule.Current.s_random_pop = on;
    }

    public static bool GetRandomPop()
    {
        return ContentModule.Current.s_random_pop;
    }

    public static void SetTradelaneAttacks(bool on)
    {
        ContentModule.Current.s_tradelane_attacks = on;
    }

    public static bool GetTradelaneAttacks()
    {
        return ContentModule.Current.s_tradelane_attacks;
    }

    public static void AddEncounterZone(uint system, Vector position, float radius)
    {
        foreach (EncounterZone zone in ContentModule.Current.s_encounter_zones)
        {
            if (IsSameZone(zone, system, position, radius))
            {
                return;
            }
        }
        EncounterZone added = new();
        added.system = system;
        added.sphere = new SpawnObstacle(position, radius);
        ContentModule.Current.s_encounter_zones.Add(added);
    }

    public static void RemoveEncounterZone(uint system, Vector position, float radius)
    {
        int index = ContentModule.Current.s_encounter_zones.FindIndex(zone => IsSameZone(zone, system, position, radius));
        if (index >= 0)
        {
            ContentModule.Current.s_encounter_zones.RemoveAt(index);
        }
    }

    public static void ClearEncounterZones()
    {
        ContentModule.Current.s_encounter_zones.Clear();
    }

    public static void GetZonesAt(SystemInfo? system, in Transform place, List<SystemZone?> zones, List<SystemZone?> fields, List<SystemZone?> others, ref bool empty)
    {
        zones.Clear();
        fields.Clear();
        others.Clear();

        global::System.Span<uint> inside = stackalloc uint[20];
        uint inside_count = 0;
        Pub.System.InZones(system.get_id(), place.Translation, 10.0f, inside, 20, ref inside_count);

        int nearest = -1;
        float nearest_radius = -1.0f;
        for (uint i = 0; i < inside_count; i++)
        {
            SystemZone? zone = system.find_zone(inside[(int)i]);
            if (zone == null || zone.unpopulated)
            {
                continue;
            }

            if (zone.path != null)
            {
                zones.Add(zone);
                continue;
            }

            float radius = zone.trade_lane ? 0.0f : zone.get_radius();
            if (nearest_radius == -1.0f || nearest_radius > radius)
            {
                if (nearest != -1)
                {
                    inside[nearest] = 0;
                }
                nearest_radius = radius;
                nearest = (int)i;
            }
            else
            {
                inside[(int)i] = 0;
            }
        }

        if (nearest != -1)
        {
            SystemZone? nearest_zone = system.find_zone(inside[nearest]);
            zones.Insert(RandomIndex(zones.Count + 1), nearest_zone);
        }

        empty = false;
        foreach (SystemZone? zone in zones)
        {
            if (zone.population.density == 0)
            {
                empty = true;
                return;
            }
        }

        global::System.Span<uint> near_zones = stackalloc uint[20];
        uint near_count = 0;
        Pub.System.InZones(system.get_id(), place.Translation, 2000.0f, near_zones, 20, ref near_count);
        for (uint i = 0; i < near_count; i++)
        {
            if (IsListed(near_zones[(int)i], inside, inside_count))
            {
                continue;
            }

            SystemZone? zone = system.find_zone(near_zones[(int)i]);
            if (zone != null && !zone.unpopulated && zone.population.population_additive)
            {
                fields.Add(zone);
            }
        }

        global::System.Span<uint> view_zones = stackalloc uint[20];
        uint view_count = 0;
        Pub.System.InZones(system.get_id(), place, VIEW_FOV, VIEW_NEAR, 4000.0f, view_zones, 20, ref view_count);
        for (uint i = 0; i < view_count; i++)
        {
            if (IsListed(view_zones[(int)i], inside, inside_count) || IsListed(view_zones[(int)i], near_zones, near_count))
            {
                continue;
            }

            SystemZone? zone = system.find_zone(view_zones[(int)i]);
            if (zone != null && Pub.Zone.GetDistance(view_zones[(int)i], place.Translation) <= 4000.0f && !zone.unpopulated &&
                zone.population.population_additive)
            {
                others.Add(zone);
            }
        }
    }
}

internal static partial class SpacePop_cpp
{
    internal const float HOSTILE_CLAMP = -0.5900000333786011f;
    internal const float FIELD_SHARE = 0.6f;
    internal const float AHEAD_SHARE = 0.33f;
    internal const float SPAWN_RANGE = 2500.0f;
    internal const float VIEW_FOV = 1.2217305f;
    internal const float VIEW_NEAR = 0.9671219f;

    public partial class EncounterZone
    {
        public uint system;
        public SpawnObstacle sphere = new();
    }

    internal static bool IsSameZone(EncounterZone zone, uint system, in Vector position, float radius)
    {
        return zone.system == system && zone.sphere.position.Equal(position, 0.01f) &&
            global::System.Math.Abs(zone.sphere.radius - radius) < 1.0;
    }

    internal static List<SpawnObstacle> GetEncounterZones(uint system)
    {
        List<SpawnObstacle> spheres = new();
        foreach (EncounterZone zone in ContentModule.Current.s_encounter_zones)
        {
            if (zone.system == 0 || zone.system == system)
            {
                spheres.Add(zone.sphere.Clone());
            }
        }
        return spheres;
    }

    internal static bool InObstacle(uint system, in Vector position)
    {
        foreach (EncounterZone zone in ContentModule.Current.s_encounter_zones)
        {
            if ((zone.system == 0 || zone.system == system) &&
                (zone.sphere.position - position).Magnitude() < zone.sphere.radius)
            {
                return true;
            }
        }
        return false;
    }

    internal static bool IsListed(uint id, global::System.ReadOnlySpan<uint> list, uint count)
    {
        for (uint i = 0; i < count; i++)
        {
            if (list[(int)i] == id)
            {
                return true;
            }
        }
        return false;
    }

    internal static void GetZoneShares(List<SystemZone?> zones, List<SystemZone?> fields, List<float> zone_shares, List<float> field_shares)
    {
        float total = 0.0f;
        uint density = 0;
        foreach (SystemZone? zone in zones)
        {
            total += zone.population.repop_time;
            uint zone_density = zone.population.get_density();
            if (zone_density > density)
            {
                density = zone_density;
            }
        }
        foreach (SystemZone? field_zone in fields)
        {
            total += field_zone.population.repop_time;
            uint field_share_density = (uint)FloatToLong(field_zone.population.get_density() * FIELD_SHARE);
            if (field_share_density > density)
            {
                density = field_share_density;
            }
        }

        int count = zones.Count + fields.Count;
        float average = count == 0 ? 0.0f : total / count;

        List<float> shares = new();
        shares.EnsureCapacity(count);
        float sum = 0.0f;
        foreach (SystemZone? zone in zones)
        {
            float share = (float)density / zone.population.repop_time * average;
            shares.Add(share);
            sum += share;
        }
        foreach (SystemZone? field_zone in fields)
        {
            float share = (float)density / field_zone.population.repop_time * average;
            shares.Add(share);
            sum += share;
        }

        for (int i = 0; i < shares.Count; i++)
        {
            List<float> result = i < zones.Count ? zone_shares : field_shares;
            result.Add(sum == 0.0f ? 0.0f : shares[i] / sum);
        }
    }
}

public sealed partial class ContentModule
{
    internal bool s_tradelane_attacks = true;
    internal bool s_random_pop = true;
    internal bool s_hostile_clamp_on = true;
    internal bool s_rpop_solar_detection = true;
    internal readonly List<SpacePop_cpp.EncounterZone> s_encounter_zones = new();
}
