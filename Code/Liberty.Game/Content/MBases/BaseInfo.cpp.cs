
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System;
using static Liberty.Game.Content.BaseInfo_cpp;

public partial class BaseInfo
{
    public BaseInfo(uint @base)
    {
        this.@base = @base;
        users = 0;
        local_faction = unchecked((uint)-1);
    }

    public SystemInfo? get_system()
    {
        uint system = 0;
        if (Pub.GetSystem(ref system, @base))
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
                        faction.missions.Add((mission, mission_weight));
                    }
                    else if (ini.is_value("npc"))
                    {
                        faction.npcs.AddUnique(CreateID(ini.get_value_string()));
                    }
                }

                factions.Add((faction, weight));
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

        INI_Reader reader = new();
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
                npcs.TryAdd(nickname.id, npc);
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
                        if (npcs.TryGetValue(CreateID(ini.get_value_string(0)), out NpcRecord? record))
                        {
                            fixture.npc = record;
                            if (Pub.GF.GetCharacterPlacementByName(mroom.room, ini.get_value_string(1), ref fixture.placement))
                            {
                                fixture.name = ini.get_value_string(2) ?? "";
                                fixture.type = ini.get_value_string(3) ?? "";
                                mroom.fixtures.Add(fixture);
                            }
                        }
                    }
                }

                if ((mroom.room & 0x3FFFFFFF) != 0)
                {
                    mrooms.Add(mroom);
                }
                else
                {
                    mroom.fixtures.Clear();
                }
            }
            else if (ini.is_header("mBase"))
            {
                break;
            }
        }

        foreach ((BaseFaction faction, float _) in factions)
        {
            foreach (uint npc in faction.npcs)
            {
                if (npcs.TryGetValue(npc, out NpcRecord? record))
                {
                    record.affiliation = faction.faction;
                }
            }
        }
    }

    public void unload()
    {
        if (--users == 0)
        {
            foreach (RoomInfo room in rooms.Values)
            {
                foreach (Character character in room.characters)
                {
                    character.Delete();
                }
            }
            rooms.Clear();
            foreach (MRoom mroom in mrooms)
            {
                mroom.fixtures.Clear();
            }
            mrooms.Clear();
            npcs.Clear();
        }
    }

    public void get_commodities_for_sale(List<GoodCount> goods)
    {
        int count = 0;
        Pub.Market.GetNumCommoditiesForSale(@base, ref count);
        if (count == 0)
        {
            goods.Clear();
            return;
        }

        uint[] list = new uint[count];
        Pub.Market.GetCommoditiesForSale(@base, list, ref count);
        for (int i = 0; i < count; i++)
        {
            goods.Add(new GoodCount(list[i], 1));
        }
    }

    public void get_commodities_in_demand(List<GoodCount> goods)
    {
        int count = 0;
        Pub.Market.GetNumCommoditiesInDemand(@base, ref count);
        if (count == 0)
        {
            goods.Clear();
            return;
        }

        uint[] list = new uint[count];
        Pub.Market.GetCommoditiesInDemand(@base, list, ref count);
        for (int i = 0; i < count; i++)
        {
            int min_inventory = 0;
            Pub.Market.GetMinInventory(@base, list[i], ref min_inventory);
            goods.Add(new GoodCount(list[i], (uint)min_inventory));
        }
    }

    public BaseFaction? find_faction(uint faction)
    {
        foreach ((BaseFaction entry, float _) in factions)
        {
            if (entry.faction == faction)
            {
                return entry;
            }
        }
        return null;
    }

    public RoomInfo? find_room(uint location)
    {
        return rooms.GetValueOrDefault(location);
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
        SortedDictionary<uint, BaseInfo> base_infos = ContentModule.Current.s_base_infos;
        foreach (BaseInfo info in base_infos.Values)
        {
            info.Delete();
        }
        base_infos.Clear();
    }

    public static void LoadBaseInfos()
    {
        ClearBaseInfos();
        CreateBaseInfos();
    }

    public static BaseInfo? FindBaseInfo(uint @base)
    {
        return ContentModule.Current.s_base_infos.GetValueOrDefault(@base);
    }
}

internal static partial class BaseInfo_cpp
{
    internal const float DEFAULT_FACTION_WEIGHT = -1.0f;
    internal const float DEFAULT_MISSION_WEIGHT = 1.0f;

    internal static void FindMBase(INI_Reader ini, uint @base)
    {
        if (!OpenDataIni("missions\\mBases.ini", ini))
        {
            return;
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
                if (ini.is_value("nickname") && string.Equals(nickname, ini.get_value_string(), StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }
    }

    internal static void CreateBaseInfos()
    {
        uint @base = 0;
        while (Pub.NextBaseID(ref @base))
        {
            ContentModule.Current.s_base_infos.TryAdd(@base, new BaseInfo(@base));
        }

        INI_Reader ini = new();
        if (OpenDataIni("missions\\mBases.ini", ini))
        {
            ini.read_header();
        }

        while (!ini.is_end() && ini.is_header("mBase"))
        {
            ini.read_value();
            if (Pub.GetBaseID(ref @base, ini.get_value_string()))
            {
                if (ContentModule.Current.s_base_infos.TryGetValue(@base, out BaseInfo? info))
                {
                    info.read_mbase(ini);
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

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, BaseInfo> s_base_infos = new();
}
