
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SystemData_cpp;

public partial class SystemInfo
{
    public SystemInfo(uint id)
    {
        CommReferrable.Construct(this);
        system_id = id;
        use_count = 0;
        local_faction = 0;
        rpop_solar_detection = true;
        encounter_params = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public SystemZone? find_zone(uint zone)
    {
        StdMap<uint, SystemZone?>.Iterator it = zones.find(zone);
        return it != zones.end() ? it.Value.second : null;
    }

    public SystemZone? find_smallest_zone(in Vector position)
    {
        SystemZone? smallest = null;
        float smallest_radius = float.MaxValue;
        global::System.Span<uint> found = stackalloc uint[8];
        uint count = 0;

        Pub.System.InZones(system_id, position, 0.0f, found, 8, ref count);
        for (uint i = 0; i < count; i++)
        {
            SystemZone? zone = find_zone(found[(int)i]);
            if (zone != null)
            {
                float radius = zone.get_radius();
                if (radius < smallest_radius)
                {
                    smallest_radius = radius;
                    smallest = zone;
                }
            }
        }
        return smallest;
    }

    public void read_objects(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("Object"))
            {
                NpcPersonalityInfo info = new();
                info.system = this;
                while (ini.read_value())
                {
                    NpcPersonality.read_value(ini, info);
                }

                bool dockable;
                if (info.nickname.Length != 0 && info.@base == null)
                {
                    uint dock = 0;
                    Pub.SpaceObj.GetDockingTarget(Pub.GetNicknameId(info.nickname), ref dock);
                    dockable = dock != 0;
                }
                else
                {
                    dockable = info.@base != null;
                }

                if (info.nickname.Length != 0 && (info.state_graph != -1 || info.@base != null || dockable ||
                    info.rep_group != unchecked((uint)(-1)) || info.CommReferrable_state.msgIdPrefix.Length != 0))
                {
                    objects.push_back(new NpcPersonality(info));
                }

                info.Delete();
            }
            else if (ini.is_header("SystemInfo"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("rpop_solar_detection"))
                    {
                        rpop_solar_detection = ini.get_value_bool(0);
                    }
                }
            }
        }

        ini.reset();
    }

    public void load(INI_Reader? ini, bool full)
    {
        if (use_count++ != 0)
        {
            return;
        }

        using INI_Reader system_ini = new();
        if (ini == null)
        {
            ini = system_ini;
            Pub.BuildSystemReader(system_ini, system_id);
        }

        local_faction = 0;

        StdMap<uint, TradeLaneRingInfo> rings = new(() => new TradeLaneRingInfo());

        if (full)
        {
            encounter_params = new SystemEncounters();
        }

        while (ini.read_header())
        {
            if (ini.is_header("System") || ini.is_header("SystemInfo"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("local_faction"))
                    {
                        Pub.Reputation.GetReputationGroup(ref local_faction, ini.get_value_string());
                    }
                }
            }
            else if (full && ini.is_header("EncounterParameters"))
            {
                ini.read_value();
                ID_String nickname = new(ini.get_value_string());
                ini.read_value();
                string file = "";
                file = Text.Fit(ini.get_value_string(), 260 - 1);

                using INI_Reader encounter_ini = new();
                if (OpenDataIni(file, encounter_ini))
                {
                    encounter_params!.encounters[nickname.get_id()] = new Encounter(encounter_ini, nickname, system_id);
                }
            }
            else if (ini.is_header("Object"))
            {
                TradeLaneRingInfo ring = new();
                bool is_ring = false;
                bool is_gate = false;
                bool is_hole = false;
                uint goto_system = 0;
                uint goto_object = 0;

                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        ring.ring = Pub.GetNicknameId(ini.get_value_string(0));
                    }
                    else if (ini.is_value("pos"))
                    {
                        float z = ini.get_value_float(2);
                        float y = ini.get_value_float(1);
                        float x = ini.get_value_float(0);
                        ring.position = new Vector(x, y, z);
                    }
                    else if (ini.is_value("rotate"))
                    {
                        float z = ini.get_value_float(2);
                        float y = ini.get_value_float(1);
                        float x = ini.get_value_float(0);
                        ring.transform.Orientation = EulerMatrix(new Vector(x, y, z));
                    }
                    else if (ini.is_value("archetype"))
                    {
                        string? archetype = ini.get_value_string(0);
                        if (CRuntime.StrICmp("Trade_Lane_Ring", archetype) == 0)
                        {
                            is_ring = true;
                        }
                        else if (CRuntime.StrICmp("jumpgate", archetype) == 0)
                        {
                            is_gate = true;
                        }
                        else if (CRuntime.StrICmp("jumphole", archetype) == 0)
                        {
                            is_hole = true;
                        }
                        else
                        {
                            break;
                        }
                    }
                    else if (ini.is_value("prev_ring"))
                    {
                        ring.prev_ring = Pub.GetNicknameId(ini.get_value_string(0));
                    }
                    else if (ini.is_value("next_ring"))
                    {
                        ring.next_ring = Pub.GetNicknameId(ini.get_value_string(0));
                    }
                    else if (ini.is_value("goto"))
                    {
                        Pub.GetSystemID(ref goto_system, ini.get_value_string(0));
                        goto_object = Pub.GetNicknameId(ini.get_value_string(1));
                    }
                    else if (ini.is_value("reputation"))
                    {
                        Pub.Reputation.GetReputationGroup(ref ring.reputation, ini.get_value_string(0));
                    }
                }

                if (is_ring)
                {
                    rings.insert(new StdPair<uint, TradeLaneRingInfo>(ring.ring, ring));
                }

                if (is_gate || is_hole)
                {
                    SystemConnection connection = new();
                    connection.@object = ring.ring;
                    connection.type = is_gate ? 1u : 2u;
                    connection.position = ring.position;
                    connection.system = goto_system;
                    connection.destination = goto_object;
                    connections.push_back(connection);
                }
            }
        }

        StdVector<SystemPathLabel> points = new();
        SystemZoneReader reader = new(this, full, zone_list, points);

        Pub.System.EnumerateZones(system_id, reader);
        if (full)
        {
            encounter_params!.Delete();
            encounter_params = null;
        }

        zones.clear();
        foreach (SystemZone zone in zone_list)
        {
            zones[zone.zone] = zone;
        }

        build_paths(points);
        build_trade_lanes(rings);
        if (full)
        {
            foreach (SystemZone zone in zone_list)
            {
                if (zone.population.populated)
                {
                    zone.population.update_encounters();
                }
            }
        }
    }

    public void load(bool full)
    {
        load(null, full);
    }

    public void unload()
    {
        use_count--;
        if (use_count == 0)
        {
            connections.clear();
            zones.clear();
            zone_list.clear();
        }
    }

    public void activate()
    {
        using INI_Reader ini = new();

        Pub.BuildSystemReader(ini, system_id);
        read_objects(ini);
        if (Pub.SinglePlayer())
        {
            SetRpopSolarDetection(rpop_solar_detection);
        }
        ini.reset();
        load(ini, true);
        load_trade_lanes();
        foreach (NpcPersonality @object in objects)
        {
            @object.submit_state(true);
        }
    }

    public void deactivate()
    {
        despawn_all();
        foreach (NpcPersonality @object in objects)
        {
            @object.submit_state(false);
            @object.delete_rep();
        }

        objects.clear();
        solars.clear();
        far_solars.clear();
        if (Pub.SinglePlayer())
        {
            SetRpopSolarDetection(true);
        }
        unload();
    }

    public void get_zone_encounter(uint id, Encounter encounter)
    {
        Encounter copy = encounter_params!.get(id);
        encounter.CopyFrom(copy);
        copy.Delete();
    }

    public int build_paths(StdVector<SystemPathLabel> points)
    {
        Std.sort(points.begin(), points.end(), new SystemPathLabelLess().Invoke);
        patrol_paths.clear();
        while (!points.empty())
        {
            StdVector<SystemPathLabel>.Iterator first = points.begin();
            StdVector<SystemPathLabel>.Iterator last = first;
            uint label = first.Value.label.get_id();
            while (last != points.end() && last.Value.label.get_id() == label)
            {
                ++last;
            }

            int begin = first - points.begin();
            int end = begin + (last - first);
            patrol_paths.push_back(new SystemPatrolPath(points, begin, end, this));
            points.erase(first, last);
        }

        foreach (SystemPatrolPath path in patrol_paths)
        {
            StdVector<uint> path_zones = new();
            path.get_zones(path_zones);
            foreach (uint zone in path_zones)
            {
                find_zone(zone)!.set_path(path);
            }
        }

        global::System.Span<uint> objects = stackalloc uint[32];
        uint count = 0;
        Pub.System.ScanObjects(system_id, objects, 32, new Vector(0.0f, 0.0f, 0.0f), -1.0f,
            OBJ_DOCKING_RING | OBJ_STATION | OBJ_GATES | OBJ_CAPITAL | OBJ_MINING, ref count);

        float range = global::System.MathF.Sqrt(PATH_OBJECT_RANGE_SQUARED);
        global::System.Span<uint> zone_ids = stackalloc uint[75];
        for (uint i = 0; i < count; i++)
        {
            Vector position = default;
            Matrix3 orientation = default;
            uint zone_count = 0;

            Pub.SpaceObj.GetLocation(objects[(int)i], ref position, ref orientation);
            Pub.System.InZones(system_id, position, range, zone_ids, 75, ref zone_count);

            VectorSet<SystemPatrolPath?> paths = new();
            for (uint j = 0; j < zone_count; j++)
            {
                SystemZone? zone = find_zone(zone_ids[(int)j]);
                if (zone != null && zone.path != null)
                {
                    paths.insert(zone.get_path());
                }
            }

            foreach (SystemPatrolPath? path in paths)
            {
                path!.add_object(objects[(int)i], position);
            }
        }

        return patrol_paths.size();
    }
}

public static partial class Globals
{
    public static StdMap<uint, SystemInfo> GetSystemInfos()
    {
        return systems;
    }

    public static SystemInfo? GetSystemInfo(uint system)
    {
        StdMap<uint, SystemInfo>.Iterator it = systems.find(system);
        return it != systems.end() ? it.Value.second : null;
    }

    public static void ClearSystemInfos()
    {
        systems.clear();
    }

    public static void LoadSystemData(INI_Reader ini)
    {
        ClearSystemInfos();
        CreateSystemInfos();

        while (ini.read_header())
        {
            if (!ini.is_header("DynSysInfo"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    uint system = 0;
                    Pub.GetSystemID(ref system, ini.get_value_string());

                    SystemInfo? info = GetSystemInfo(system);
                    if (info != null)
                    {
                        info.load_dyn(ini);
                    }
                    break;
                }
            }
        }
    }

    public static void SaveSystemData(CFile? arg0)
    {
    }
}

internal static partial class SystemData_cpp
{
    internal static StdMap<uint, SystemInfo> systems = new();

    internal static void CreateSystemInfos()
    {
        uint system = 0;
        while (Pub.NextSystemID(ref system))
        {
            systems.insert(new StdPair<uint, SystemInfo>(system, new SystemInfo(system)));
        }
    }
}
