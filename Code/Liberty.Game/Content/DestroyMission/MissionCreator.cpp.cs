
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionCreator_cpp;

public partial class DestroyMissionInfo
{
    protected override void Destruct()
    {
        if (objective_zone != 0)
        {
            s_objective_zones.remove(objective_zone);
        }
        foreach (RefPtr<EncounterDesc> encounter in encounters)
        {
            encounter.Delete();
        }
        base.Destruct();
    }

    public override void save(CFile? file)
    {
        base.save(file);
        CFile.fprintf(file!, "enemy_group = %u\n", enemy_group);
        CFile.fprintf(file!, "dest_sys = %u\n", system);

        string z = CRuntime.LegacyFormatG(objective_position.Z);
        string y = CRuntime.LegacyFormatG(objective_position.Y);
        string x = CRuntime.LegacyFormatG(objective_position.X);
        CFile.fprintf(file!, "objective_pos = %s,%s,%s\n", x, y, z);
        CFile.fprintf(file!, "objective_zone = %u\n", objective_zone);
        CFile.fprintf(file!, "random_seed = %u\n", random_seed);
        CFile.fprintf(file!, "\n");
    }

    public override void read_value(INI_Reader ini)
    {
        base.read_value(ini);

        if (ini.is_value("enemy_group"))
        {
            enemy_group = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("dest_sys"))
        {
            system = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("objective_pos"))
        {
            objective_position.X = ini.get_value_float(0);
            objective_position.Y = ini.get_value_float(1);
            objective_position.Z = ini.get_value_float(2);
        }
        else if (ini.is_value("objective_zone"))
        {
            objective_zone = (uint)ini.get_value_int(0);
            s_objective_zones.insert(objective_zone);
        }
        else if (ini.is_value("random_seed"))
        {
            random_seed = (uint)ini.get_value_int(0);
        }
    }
}

public partial class DestroyMissionCreator
{
    private void new_info()
    {
        info.release();
        info.@object = new DestroyMissionInfo();
    }

    private int finish()
    {
        VignetteParams @params = new();
        @params.offer_group = info.@object!.offer_group;
        @params.enemy_group = info.@object.enemy_group;
        @params.reward = info.@object.reward;
        @params.rep_reward = info.@object.rep_reward;
        @params.rep_hit = info.@object.rep_hit;
        @params.offer_base = info.@object.offer_base;
        @params.difficulty = info.@object.difficulty;
        @params.zone = info.@object.objective_zone;
        @params.position = info.@object.objective_position;
        @params.player = info.@object.player;
        @params.system = info.@object.system;

        RefPtr<EncounterDesc> encounter = new();

        CRuntime.srand(info.@object.random_seed);
        if (g_vignette_generator!.create(@params, encounter, info.@object.tree_path))
        {
            info.@object.encounters.push_back(new RefPtr<EncounterDesc>(encounter.@object));
            info.@object.text.CopyFrom(encounter.@object!.title);
        }

        int result = info.@object.encounters.empty() ? 2 : 0;
        encounter.Delete();
        return result;
    }

    public override bool load(INI_Reader ini, ref Pub.Controller.CreateParms? parms, uint player)
    {
        bool loaded = false;
        INI_Reader.State position = new();

        ini.get_state(position);
        ini.reset();

        new_info();
        info.@object!.player = player;

        while (ini.read_header())
        {
            if (ini.is_header("RandomMission"))
            {
                while (ini.read_value())
                {
                    info.@object.read_value(ini);
                }
                loaded = finish() == 0;
            }
        }

        ini.set_state(position);
        parms = info.@object;
        return loaded;
    }

    public override void describe(Pub.Controller.CreateParms? parms, MissionVendorOfferDescription description)
    {
        DestroyMissionInfo? offer = (DestroyMissionInfo?)parms;

        description.@base = offer!.offer_base;
        description.type = offer.encounters.front().@object!.mission_type + 1;

        description.text0.begin_mad_lib(IDS_OFFER_SYSTEM);
        description.text0.append_system(info.@object!.system);
        description.text0.end_mad_lib();

        uint name = 0;
        description.text1.begin_mad_lib(IDS_OFFER_FACTION);
        Pub.Reputation.GetGroupName(offer.offer_group, ref name);
        description.text1.append_string(name);
        description.text1.end_mad_lib();

        description.text2.CopyFrom(offer.text);
        description.reward = (uint)offer.reward;
        description.client = offer.player;
    }

    private bool is_blocked(uint from, uint to, uint player)
    {
        if (from == to)
        {
            return false;
        }
        if (from == 0 || to == 0 || player == 0)
        {
            return true;
        }

        VectorSet<uint> locked = new();
        GetLockedGates(player, locked);

        uint system = from;
        while (system != to)
        {
            uint gate = GetNextJump(system, to, info.@object!.jump_pref);
            if (gate == 0 || locked.contains(gate))
            {
                return true;
            }
            GetJumpDestination(system, gate, ref system);
        }

        return false;
    }

    public override bool accept(Pub.Controller.CreateParms? parms, FmtStr text, ref int reason)
    {
        uint system = 0;
        Pub.GetSystem(ref system, info.@object!.offer_base);

        if (system != info.@object.system && is_blocked(system, info.@object.system, info.@object.player))
        {
            text.begin_mad_lib(IDS_UNREACHABLE);
            text.end_mad_lib();
            reason = REASON_UNREACHABLE;
            return false;
        }

        return true;
    }

    private void find_zones(SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= 0.0f)
        {
            return;
        }

        global::System.Span<uint> found = stackalloc uint[(int)MAX_ZONES];
        uint count = 0;
        Pub.System.InZones(system!.get_id(), position, TRAVEL_SPEED * range, found, MAX_ZONES, ref count);

        for (uint i = 0; i < count; i++)
        {
            SystemZone? zone = system.find_zone(found[(int)i]);
            if (zone != null && (zone.lawful_missions || zone.unlawful_missions))
            {
                zones.insert(found[(int)i]);
            }
        }
    }

    private void find_lane_zones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= LANE_TIME)
        {
            return;
        }

        VectorSet<TradeLane?> lanes = new();
        system!.find_lanes(position, TRAVEL_SPEED * range, lanes);

        foreach (TradeLane? lane in lanes)
        {
            float start_distance = (lane!.start - position).MagnitudeSquared();
            float end_distance = (lane.end - position).MagnitudeSquared();

            float distance;
            Vector exit;
            if (start_distance < end_distance)
            {
                distance = global::System.MathF.Sqrt(start_distance);
                exit = lane.end;
            }
            else
            {
                distance = global::System.MathF.Sqrt(end_distance);
                exit = lane.start;
            }

            if (distance > 0.0f)
            {
                float left = range - distance / TRAVEL_SPEED - LANE_TIME;
                if (left > 0.0f)
                {
                    find_reachable_zones(player, system, exit, left, zones);
                }
            }
        }
    }

    private void find_gate_zones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        if (range <= JUMP_TIME)
        {
            return;
        }

        uint preference = (uint)FindFactionProps(info.@object!.offer_group)!.jump_preference;

        foreach (SystemConnection connection in system!.connections)
        {
            float distance = (position - connection.position).Magnitude();
            if (distance <= 0.0f || (preference != 0 && preference != connection.type))
            {
                continue;
            }

            float left = range - distance / TRAVEL_SPEED - JUMP_TIME;
            if (left <= 0.0f || IsGateLocked(player, connection.destination))
            {
                continue;
            }

            SystemInfo? destination = GetSystemInfo(connection.system);
            LoadPendingSystem(destination!.get_id());

            foreach (SystemConnection gate in destination.connections)
            {
                if (gate.@object == connection.destination)
                {
                    ref Vector exit = ref gate.position;
                    if (exit.X != NO_POSITION && exit.Y != NO_POSITION && exit.Z != NO_POSITION)
                    {
                        find_reachable_zones(player, destination, exit, left, zones);
                    }
                    break;
                }
            }
        }
    }

    private void find_reachable_zones(uint player, SystemInfo? system, in Vector position, float range, VectorSet<uint> zones)
    {
        range -= ZONE_TIME;
        find_zones(system, position, range, zones);
        find_lane_zones(player, system, position, range, zones);
        find_gate_zones(player, system, position, range, zones);
    }

    private uint find_objective_zone(uint player, SystemInfo? system, in Vector position, float range)
    {
        LoadPendingSystem(system!.get_id());

        VectorSet<uint> zones = new();
        find_reachable_zones(player, system, position, range, zones);

        for (StdVector<uint>.Iterator it = zones.begin(); it != zones.end();)
        {
            SystemZone? zone = GetSystemInfo(Pub.Zone.GetSystem(it.Value))!.find_zone(it.Value);
            int legality = FindFactionProps(info.@object!.offer_group)!.legality;

            if (!s_objective_zones.contains(it.Value) &&
                ((legality == LEGALITY_LAWFUL && zone!.lawful_missions) || (legality == LEGALITY_UNLAWFUL && zone!.unlawful_missions)))
            {
                ++it;
            }
            else
            {
                it = zones.erase(it);
            }
        }

        if (zones.empty())
        {
            return 0;
        }

        uint zone2 = RandomElement(ref zones).Value;
        if (is_blocked(system.get_id(), Pub.Zone.GetSystem(zone2), player))
        {
            return 0;
        }
        return zone2;
    }

    private uint find_enemy_group(SystemInfo? system, in Vector position, uint group)
    {
        LoadPendingSystem(system!.get_id());

        VectorSet<uint> groups = new();
        weighted_vector<uint>? population = null;

        global::System.Span<uint> found = stackalloc uint[(int)MAX_ZONES];
        uint count = 0;
        Pub.System.InZones(system.get_id(), position, ENEMY_RADIUS, found, MAX_ZONES, ref count);
        for (uint i = 0; i < count; i++)
        {
            Pub.Zone.GetPopulation(found[(int)i], ref population);
            AddEnemyGroups(population, group, groups);
        }

        if (groups.empty())
        {
            ZoneList list = new();
            Pub.System.EnumerateZones(system.get_id(), list);
            foreach (uint zone in list.zones)
            {
                Pub.Zone.GetPopulation(zone, ref population);
                AddEnemyGroups(population, group, groups);
            }
        }

        return groups.empty() ? NO_FACTION : RandomElement(ref groups).Value;
    }

    public override int create(in MissionParams @params, ref Pub.Controller.CreateParms? parms)
    {
        int result = 3;

        new_info();
        info.@object!.random_seed = (uint)CRuntime.rand();
        CRuntime.srand(info.@object.random_seed);

        info.@object.player = @params.client;
        info.@object.offer_base = @params.@base;
        info.@object.offer_group = @params.faction;
        info.@object.difficulty = @params.difficulty;
        info.@object.reward = GetMissionReward(info.@object.difficulty);
        info.@object.rep_reward = REP_REWARD;
        info.@object.rep_hit = REP_HIT;

        Vector position = default;
        FindBaseInfo(info.@object.offer_base)!.find_dock_object(ref position);

        SystemInfo? system = FindPlayer(info.@object.player)!.get_system();
        LoadPendingSystem(system!.get_id());

        float range = BASE_RANGE;
        if (!Pub.SinglePlayer())
        {
            int others = FindPlayer(info.@object.player)!.get_system()!.get_players().size() - 1;
            range = others * RANGE_PER_PLAYER + BASE_RANGE;
            if (range > MAX_RANGE)
            {
                range = MAX_RANGE;
            }
        }

        uint zone = find_objective_zone(info.@object.player, system, position, range);
        if (zone != 0)
        {
            s_objective_zones.insert(zone);

            info.@object.system = Pub.Zone.GetSystem(zone);
            SystemInfo? destination = GetSystemInfo(info.@object.system);
            info.@object.objective_zone = zone;
            info.@object.objective_position = Pub.Zone.GetPos(zone);

            info.@object.enemy_group = find_enemy_group(destination, info.@object.objective_position, info.@object.offer_group);
            if (info.@object.enemy_group == NO_FACTION)
            {
                uint base_system = 0;
                Pub.GetSystem(ref base_system, info.@object.offer_base);
                SystemInfo? home = GetSystemInfo(base_system);
                if (home != null)
                {
                    info.@object.enemy_group = find_enemy_group(home, new Vector(0.0f, 0.0f, 0.0f), info.@object.offer_group);
                }
            }

            result = info.@object.enemy_group != NO_FACTION ? finish() : 1;
        }

        parms = info.@object;
        return result;
    }
}

internal static partial class MissionCreator_cpp
{
    internal const float TRAVEL_SPEED = 300.0f;
    internal const float ZONE_TIME = 10.0f;
    internal const float LANE_TIME = 10.0f;
    internal const float JUMP_TIME = 45.0f;
    internal const float BASE_RANGE = 90.0f;
    internal const float RANGE_PER_PLAYER = 30.0f;
    internal const float MAX_RANGE = 300.0f;
    internal const float ENEMY_RADIUS = 7500.0f;
    internal const float REP_ENEMY = -0.2f;
    internal const uint SKIPPED_FACTION = 25320;
    internal const float REP_REWARD = 0.15f;
    internal const float REP_HIT = -0.15f;
    internal const uint NO_FACTION = 4294967295;
    internal const float NO_POSITION = 1e10f;
    internal const uint IDS_OFFER_SYSTEM = 1844;
    internal const uint IDS_OFFER_FACTION = 1834;
    internal const uint IDS_UNREACHABLE = 1856;
    internal const int REASON_UNREACHABLE = 2;
    internal const uint MAX_ZONES = 256;
    internal const int LEGALITY_LAWFUL = 1;
    internal const int LEGALITY_UNLAWFUL = 2;
    internal static VectorSet<uint> s_objective_zones = new();

    internal static void AddEnemyGroups(weighted_vector<uint>? population, uint group, VectorSet<uint> groups)
    {
        for (StdVector<StdPair<uint, float>>.Iterator it = population!.begin(); it != population.end(); ++it)
        {
            if (it.Value.first == SKIPPED_FACTION)
            {
                continue;
            }

            float reputation = 0;
            Pub.Reputation.GetReputation(group, it.Value.first, ref reputation);
            if (reputation <= REP_ENEMY)
            {
                groups.insert(it.Value.first);
            }
        }
    }

    public partial class ZoneList : Pub.System.ZoneEnumerator
    {
        public override void zone(uint id, INI_Reader ini)
        {
            zones.push_back(id);
        }

        public StdVector<uint> zones = new();
    }
}
