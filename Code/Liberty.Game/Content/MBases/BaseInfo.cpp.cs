
namespace Liberty.Game.Content;
using static Liberty.Game.Content.BaseInfo_cpp;

public partial class BaseInfo
{
    public BaseInfo(uint @base)
    {
        CommReferrable.Construct(this);
        this.@base = @base;
        difficulty = 10;
        users = 0;
        local_faction = unchecked((uint)-1);
    }

    public SystemInfo? get_system()
    {
        uint system = 0;
        if (Pub.GetSystem(ref system, @base) == 0)
        {
            return GetSystemInfo(system);
        }
        return null;
    }

    public void read_mbase(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("local_faction"))
            {
                Pub.Reputation.GetReputationGroup(ref local_faction, ini.get_value_string());
            }
            else if (ini.is_value("diff"))
            {
                difficulty = ini.get_value_int(0);
            }
            else
            {
                ((CommReferrable)this).read_comm_ini_data(ini);
            }
        }

        while (ini.read_header())
        {
            if (ini.is_header("BaseFaction"))
            {
                BaseFaction faction = new();
                float weight = DEFAULT_FACTION_WEIGHT;

                while (ini.read_value())
                {
                    if (ini.is_value("faction"))
                    {
                        Pub.Reputation.GetReputationGroup(ref faction.faction, ini.get_value_string());
                    }
                    else if (ini.is_value("weight"))
                    {
                        weight = ini.get_value_float(0);
                    }
                    else if (ini.is_value("mission_type"))
                    {
                        NpcMission mission = new();
                        mission.set_type("DestroyMission");
                        mission.min_difficulty = ini.get_value_float(1);
                        mission.max_difficulty = ini.get_value_float(2);

                        float mission_weight = !ini.is_value_empty(3) ? ini.get_value_float(3) : DEFAULT_MISSION_WEIGHT;
                        if (AreMissionOffersOn())
                        {
                            faction.missions.push_back(new StdPair<NpcMission, float>(mission, mission_weight));
                        }
                    }
                    else if (ini.is_value("npc"))
                    {
                        faction.npcs.insert(CreateID(ini.get_value_string()));
                    }
                }

                factions.push_back(new StdPair<BaseFaction, float>(faction, weight));
            }
            else if (ini.is_header("mBase"))
            {
                break;
            }
        }
    }

    public void load(INI_Reader? ini)
    {
        if (users++ != 0)
        {
            return;
        }

        using INI_Reader reader = new();
        if (ini == null)
        {
            FindMBase(reader, @base);
            ini = reader;
        }

        while (ini.read_header())
        {
            if (ini.is_header("MVendor"))
            {
                read_vendor(ini);
            }
            else if (ini.is_header("GF_NPC"))
            {
                NpcRecord npc = new();
                ID_String nickname = new();
                ReadNpc(ref nickname, npc, ini, @base);
                npcs.insert(new StdPair<uint, NpcRecord>(nickname.id, npc));
            }
            else if (ini.is_header("mRoom"))
            {
                MRoom mroom = new();
                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        mroom.room = Pub.GF.FindLocation(@base, ini.get_value_string());
                    }
                    else if (ini.is_value("character_density"))
                    {
                        mroom.density = ini.get_value_int(0);
                    }
                    else if (ini.is_value("fixture"))
                    {
                        Fixture fixture = new();
                        StdMap<uint, NpcRecord>.Iterator it = npcs.find(CreateID(ini.get_value_string(0)));
                        if (it != npcs.end())
                        {
                            fixture.npc = it.Value.second;
                            if (Pub.GF.GetCharacterPlacementByName(mroom.room, ini.get_value_string(1), ref fixture.placement) == 0)
                            {
                                fixture.name = ini.get_value_string(2) ?? "";
                                fixture.type = ini.get_value_string(3) ?? "";
                                mroom.fixtures.add(fixture);
                            }
                        }
                        ((IRefCounted)fixture).Release();
                    }
                }

                if ((mroom.room & 0x3FFFFFFF) != 0)
                {
                    mrooms.push_back(mroom);
                }
                else
                {
                    mroom.Delete();
                }
            }
            else if (ini.is_header("mBase"))
            {
                break;
            }
        }

        foreach (ref StdPair<BaseFaction, float> faction in factions)
        {
            foreach (uint npc in faction.first.npcs)
            {
                StdMap<uint, NpcRecord>.Iterator it = npcs.find(npc);
                if (it != npcs.end())
                {
                    it.Value.second.affiliation = faction.first.faction;
                }
            }
        }
    }

    public void unload()
    {
        if (--users == 0)
        {
            foreach (ref StdPair<uint, RoomInfo> room in rooms)
            {
                foreach (Character character in room.second.characters)
                {
                    character.Delete();
                }
            }
            rooms.clear();
            foreach (MRoom mroom in mrooms)
            {
                mroom.Delete();
            }
            mrooms.clear();
            npcs.clear();
        }
    }

    public void get_commodities_for_sale(StdVector<StdPair<uint, uint>> goods)
    {
        int count = 0;
        Pub.Market.GetNumCommoditiesForSale(@base, ref count);
        if (count == 0)
        {
            goods.clear();
            return;
        }

        StdVector<uint> list = new(count);
        Pub.Market.GetCommoditiesForSale(@base, list.data(), ref count);
        goods.reserve(count);
        for (int i = 0; i < count; i++)
        {
            goods.push_back(new StdPair<uint, uint>(list[i], 1));
        }
    }

    public void get_commodities_in_demand(StdVector<StdPair<uint, uint>> goods)
    {
        int count = 0;
        Pub.Market.GetNumCommoditiesInDemand(@base, ref count);
        if (count == 0)
        {
            goods.clear();
            return;
        }

        StdVector<uint> list = new(count);
        Pub.Market.GetCommoditiesInDemand(@base, list.data(), ref count);
        goods.reserve(count);
        for (int i = 0; i < count; i++)
        {
            int min_inventory = 0;
            Pub.Market.GetMinInventory(@base, list[i], ref min_inventory);
            goods.push_back(new StdPair<uint, uint>(list[i], (uint)min_inventory));
        }
    }

    public BaseFaction? find_faction(uint faction)
    {
        foreach (ref StdPair<BaseFaction, float> entry in factions)
        {
            if (entry.first.faction == faction)
            {
                return entry.first;
            }
        }
        return null;
    }

    public RoomInfo? find_room(uint location)
    {
        StdMap<uint, RoomInfo>.Iterator it = rooms.find(location);
        return it != rooms.end() ? it.Value.second : null;
    }

    public int get_room_density(uint room)
    {
        foreach (MRoom mroom in mrooms)
        {
            if (mroom.room == room)
            {
                return mroom.density;
            }
        }
        return 0;
    }

    public uint find_dock_object(ref Vector position)
    {
        DockObjectFinder finder = new(@base, ref position);
        Pub.System.EnumerateObjects(get_system()!.get_id(), finder);
        position = finder.position;
        return finder.@object;
    }
}

public static partial class Globals
{
    public static void ClearBaseInfos()
    {
        foreach (ref StdPair<uint, BaseInfo> info in s_base_infos)
        {
            info.second.Delete();
        }
        s_base_infos.clear();
    }

    public static void LoadBaseInfos(INI_Reader ini)
    {
        ClearBaseInfos();
        CreateBaseInfos();

        while (ini.read_header())
        {
            if (!ini.is_header("DynBaseInfo"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    uint @base = 0;
                    Pub.GetBaseID(ref @base, ini.get_value_string());
                    BaseInfo? info = FindBaseInfo(@base);
                    if (info != null)
                    {
                        info.load_dyn(ini);
                    }
                    break;
                }
            }
        }
    }

    public static void SaveBaseInfos(CFile? file)
    {
    }

    public static BaseInfo? FindBaseInfo(uint @base)
    {
        StdMap<uint, BaseInfo>.Iterator it = s_base_infos.find(@base);
        return it != s_base_infos.end() ? it.Value.second : null;
    }
}

internal static partial class BaseInfo_cpp
{
    internal static StdMap<uint, BaseInfo> s_base_infos = new();
    internal const float DEFAULT_FACTION_WEIGHT = -1.0f;
    internal const float DEFAULT_MISSION_WEIGHT = 1.0f;

    internal static bool FindMBase(INI_Reader ini, uint @base)
    {
        if (!OpenDataIni("missions\\mBases.ini", ini))
        {
            return false;
        }

        string nickname = "";
        Pub.GetBaseNickname(ref nickname, 64u, @base);
        while (ini.read_header())
        {
            if (!ini.is_header("MBase"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("nickname") && CRuntime.StrICmp(nickname, ini.get_value_string()) == 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal static void CreateBaseInfos()
    {
        uint @base = 0;
        while (Pub.NextBaseID(ref @base))
        {
            s_base_infos.try_emplace(@base, new BaseInfo(@base));
        }

        using INI_Reader ini = new();
        if (OpenDataIni("missions\\mBases.ini", ini))
        {
            ini.read_header();
        }

        while (!ini.is_end() && ini.is_header("mBase"))
        {
            ini.read_value();
            if (Pub.GetBaseID(ref @base, ini.get_value_string()) == 0)
            {
                StdMap<uint, BaseInfo>.Iterator it = s_base_infos.find(@base);
                if (it != s_base_infos.end())
                {
                    it.Value.second.read_mbase(ini);
                    continue;
                }
            }
            while (ini.read_header() && !ini.is_header("mBase"))
            {
            }
        }
    }

    public partial class DockObjectFinder : Pub.System.SysObjEnumerator
    {
        public DockObjectFinder(uint @base, ref Vector position)
        {
            this.@base = @base;
            @object = 0;
            this.position = position;
        }

        public override bool Invoke(Pub.System.SysObj obj)
        {
            if (obj.dockWith != @base)
            {
                return true;
            }
            @object = Pub.GetNicknameId(obj.nickname);
            position = obj.position;
            return false;
        }

        public uint @base;
        public uint @object;
        public Vector position;
    }
}
