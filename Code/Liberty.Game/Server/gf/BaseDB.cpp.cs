
namespace Liberty.Game.Server;
using static Liberty.Game.Server.BaseDB_cpp;

public partial class CharacterRecord
{
    public void send(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFUPDATECHAR(to, properties);
    }

    public void unsend(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFDESTROYCHARACTER(to, properties.room, properties.id);
    }

    public static void send_complete(uint to, uint room)
    {
        pClient.Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(to, room);
    }
}

public partial class BehaviorRecord
{
    public void send(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(to, behavior);
    }

    public void unsend(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(to, behavior.room, behavior.id);
    }

    public static void send_complete(uint to, uint room)
    {
        pClient.Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(to, room);
    }
}

public partial class AmbientScriptRecord
{
    public void send(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(to, properties);
    }

    public void unsend(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(to, properties.room, properties.id);
    }

    public static void send_complete(uint to, uint room)
    {
        pClient.Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(to, room);
    }
}

public partial class MissionComputerRecord
{
    public void send(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(to, properties);
    }

    public void unsend(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(to, properties.@base, properties.id);
    }

    public static void send_complete(uint to, uint @base)
    {
        pClient.Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(to, @base);
    }
}

public partial class NewsBroadcastRecord
{
    public void send(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(to, properties);
    }

    public void unsend(uint to)
    {
        pClient.Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(to, properties.@base, properties.id);
    }

    public static void send_complete(uint to, uint @base)
    {
        pClient.Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(to, @base);
    }
}

public partial class BaseRoom
{
    public void add_player(uint client)
    {
        PlayerData player = Players[client];

        CharacterRecord record = new();
        CharacterProperties properties = record.properties;
        properties.id = AllocCharacterID();
        properties.client = client;
        properties.room = id;
        properties.individualName = 0;
        properties.affiliation = -1;
        properties.name = player.get_character_name();
        properties.costume = player.get_costume();
        properties.script = PLAYER_FIDGET_SCRIPT;
        properties.behavior = -1;
        properties.voice = CreateID(player.voice);
        properties.occupancy = 1;
        properties.posture = 0;

        characters.add(record, 0, clients);
    }

    public void remove_player(uint client)
    {
        foreach (CharacterRecord record in characters.get_records())
        {
            if (record.properties.client == client)
            {
                uint character = record.get_id();
                remove_character(character);
                return;
            }
        }
    }

    public uint add_character(CharacterProperties properties, uint client)
    {
        CharacterRecord record = new();
        record.properties.CopyFrom(properties);
        uint character = AllocCharacterID();
        record.properties.id = character;

        int posture = -1;
        if (properties.placement.Length != 0)
        {
            CharPlaceInfo? placement = get_placement(find_placement(properties.placement));
            if (placement != null)
            {
                posture = placement.posture;
            }
        }
        record.properties.occupancy = 0;
        record.properties.posture = posture;

        characters.add(record, client, clients);
        return character;
    }

    public void remove_character(uint character)
    {
        characters.remove(character, clients);
        FreeCharacterID(character);
    }

    public CharacterRecord? find_character(uint character)
    {
        return characters.find(character);
    }

    public uint add_behavior(ScriptBehavior behavior, uint client)
    {
        BehaviorRecord record = new();
        record.behavior.CopyFrom(behavior);
        uint added = (uint)behaviorIDs.alloc();
        record.behavior.id = added;
        behaviors.add(record, client, clients);
        return added;
    }

    public void remove_behavior(uint behavior)
    {
        behaviors.remove(behavior, clients);
        behaviorIDs.free(behavior);
    }

    public uint add_ambient(AmbientScriptProperties properties, uint client)
    {
        AmbientScriptRecord record = new();
        record.properties.CopyFrom(properties);
        uint added = (uint)ambientIDs.alloc();
        record.properties.id = added;
        ambients.add(record, client, clients);
        return added;
    }

    public void remove_ambient(uint ambient)
    {
        ambients.remove(ambient, clients);
        ambientIDs.free(ambient);
    }

    public uint get_start_room()
    {
        foreach (BehaviorRecord record in behaviors.get_records())
        {
            if (record.behavior.startRoom != 0)
            {
                return record.behavior.startRoom;
            }
        }
        return 0;
    }

    public int get_placement_count()
    {
        return data.placements.count();
    }

    public int find_placement(string? name)
    {
        for (int i = 0; i < get_placement_count(); i++)
        {
            string? placement = data.placements[i].name;
            if (placement != null && CRuntime.StrICmp(placement, name) == 0)
            {
                return i;
            }
        }
        return -1;
    }

    public CharPlaceInfo? get_placement(int index)
    {
        if (index < 0 || index >= get_placement_count())
        {
            return null;
        }
        return data.placements[index];
    }

    public void enumerate_placements(global::System.Action<int, INI_Reader?, object?>? callback, object? context)
    {
        data.enumerate_CharacterPlacement_ini(callback, context);
    }

    public uint get_character_on_placement(uint client, int index)
    {
        CharPlaceInfo? placement = get_placement(index);
        if (placement == null || placement.name == null)
        {
            return 0;
        }

        foreach (CharacterRecord record in characters.get_records())
        {
            string at = record.properties.placement;
            if (at.Length != 0 && CRuntime.StrICmp(at, placement.name) == 0 && record.is_for(client))
            {
                return record.get_id();
            }
        }
        return 0;
    }

    public void add_client(uint client)
    {
        if (AddClient(clients, client))
        {
            characters.send_all(client, id);
            behaviors.send_all(client, id);
            ambients.send_all(client, id);
        }
    }

    public void remove_client(uint client)
    {
        RemoveClient(clients, client);
    }

    public void update()
    {
        characters.update(clients);
        behaviors.update(clients);
        ambients.update(clients);
    }
}

public partial class BaseInfo
{
    public BaseInfo(BaseData? data)
    {
        this.data = data;
        id = data.baseID;
        rooms.reserve(data.roomDataList.size());
        foreach (RoomData? room in data.roomDataList)
        {
            rooms.emplace_back(new BaseRoom(room.roomID, room));
        }
    }

    public void send_start_room(uint client)
    {
        uint room = data.startLocation;
        if (room == 0)
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 475, "No start room in base %u\n", data.baseID);
        }

        foreach (BaseRoom r in rooms)
        {
            uint start = r.get_start_room();
            if (start != 0)
            {
                room = start;
                break;
            }
        }

        pClient.Send_FLPACKET_SERVER_SETSTARTROOM(client, id, room);
    }

    public MarketGoodInfo? get_market_good(uint good)
    {
        StdMap<uint, MarketGoodInfo>.Iterator it = data.market.find(good);
        return it != data.market.end() ? it.Value.second : null;
    }

    public int get_min_inventory(uint good)
    {
        MarketGoodInfo? info = get_market_good(good);
        return info != null ? info.minimum : 0;
    }

    public float get_price(uint good)
    {
        MarketGoodInfo? info = get_market_good(good);
        if (info != null)
        {
            return info.price;
        }

        GoodInfo? nominal = GoodList.find_by_id(good);
        return nominal != null ? nominal.price : 0.0f;
    }

    public bool is_in_demand(uint good)
    {
        MarketGoodInfo? info = get_market_good(good);
        return info != null && IsBoughtByBase(info);
    }

    public int get_num_for_sale()
    {
        return CountCommodities(data, IsSoldByBase);
    }

    public int get_num_in_demand()
    {
        return CountCommodities(data, IsBoughtByBase);
    }

    public void get_for_sale(global::System.Span<uint> goods, ref int count)
    {
        ListCommodities(data, IsSoldByBase, goods, ref count);
    }

    public void get_in_demand(global::System.Span<uint> goods, ref int count)
    {
        ListCommodities(data, IsBoughtByBase, goods, ref count);
    }

    public uint add_mission(MissionVendorProperties properties, uint client)
    {
        MissionComputerRecord record = new();
        record.properties.CopyFrom(properties);
        uint added = (uint)missionIDs.alloc();
        record.properties.id = added;
        missions.add(record, client, clients);
        return added;
    }

    public void remove_mission(uint mission)
    {
        missions.remove(mission, clients);
        missionIDs.free(mission);
    }

    public int get_mission_count(uint client)
    {
        return missions.count(client);
    }

    public void send_mission_acceptance(uint mission, bool accepted, FmtStr text, uint client)
    {
        MissionVendorAcceptance acceptance = new();
        acceptance.mission = mission;
        acceptance.@base = id;
        acceptance.accepted = accepted;
        acceptance.text.CopyFrom(text);
        pClient.Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(client, acceptance);
    }

    public uint add_news(NewsBroadcastProperties properties, uint client)
    {
        NewsBroadcastRecord record = new();
        record.properties.CopyFrom(properties);
        uint added = (uint)newsIDs.alloc();
        record.properties.id = added;
        news.add(record, client, clients);
        return added;
    }

    public void remove_news(uint item)
    {
        news.remove(item, clients);
        newsIDs.free(item);
    }

    public void add_client(uint client)
    {
        if (AddClient(clients, client))
        {
            send_start_room(client);
            missions.send_all(client, id);
            news.send_all(client, id);
        }
    }

    public void remove_client(uint client)
    {
        RemoveClient(clients, client);
    }

    public void update()
    {
        foreach (BaseRoom room in rooms)
        {
            if (room.has_clients())
            {
                room.update();
            }
        }
        missions.update(clients);
        news.update(clients);
    }
}

public partial class BaseDB
{
    public static BaseDB? get()
    {
        return baseDB;
    }

    public void load()
    {
        BaseDataList? list = BaseDataList_get();

        bases.reserve(list.baseDataList.size());
        foreach (BaseData? data in list.baseDataList)
        {
            bases.emplace_back(new BaseInfo(data));
        }

        foreach (BaseInfo @base in bases)
        {
            baseMap.emplace(@base.get_id(), @base);
            foreach (BaseRoom room in @base.get_rooms())
            {
                roomMap.emplace(room.get_id(), room);
            }
        }
    }

    public void shutdown()
    {
        baseMap.clear();
        roomMap.clear();
        characterMap.clear();
        behaviorMap.clear();
        missionMap.clear();
        newsMap.clear();
        ambientMap.clear();
        bases.clear();
    }

    public void update()
    {
        foreach (BaseInfo @base in bases)
        {
            if (@base.has_clients())
            {
                @base.update();
            }
        }
    }

    public BaseInfo? get_base(uint @base)
    {
        StdMap<uint, BaseInfo?>.Iterator it = baseMap.find(@base);
        if (it == baseMap.end())
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 674, "Base %u is invalid\n", @base);
            return null;
        }
        return it.Value.second;
    }

    public BaseRoom? get_room(uint room)
    {
        StdMap<uint, BaseRoom?>.Iterator it = roomMap.find(room);
        if (it == roomMap.end())
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 685, "Location %u is invalid\n", room);
            return null;
        }
        return it.Value.second;
    }

    public void enter_base(uint arg0, uint @base)
    {
        BaseInfo? info = get_base(@base);
        if (info != null)
        {
            foreach (BaseRoom room in info.get_rooms())
            {
                room.get_data().load();
            }
        }
    }

    public void exit_base(uint arg0, uint @base)
    {
        BaseInfo? info = get_base(@base);
        if (info != null)
        {
            foreach (BaseRoom room in info.get_rooms())
            {
                room.get_data().unload();
            }
        }
    }

    public void enter_location(uint client, uint room)
    {
        BaseRoom? location = get_room(room);
        if (location != null)
        {
            location.add_player(client);
        }
    }

    public void exit_location(uint client, uint room)
    {
        BaseRoom? location = get_room(room);
        if (location != null)
        {
            location.remove_player(client);
        }
    }

    public void base_info_request(uint client, uint @base, bool enter)
    {
        BaseInfo? info = get_base(@base);
        if (info == null)
        {
            return;
        }

        if (enter)
        {
            info.add_client(client);
        }
        else
        {
            info.remove_client(client);
        }
    }

    public void location_info_request(uint client, uint room, bool enter)
    {
        BaseRoom? location = get_room(room);
        if (location == null)
        {
            return;
        }

        if (enter)
        {
            location.add_client(client);
        }
        else
        {
            location.remove_client(client);
        }
    }

    public uint add_character(CharacterProperties properties, uint client)
    {
        BaseRoom? room = get_room(properties.room);
        if (room == null)
        {
            return 0;
        }

        uint character = room.add_character(properties, client);
        characterMap.emplace(character, room);
        return character;
    }

    public void remove_character(uint character)
    {
        BaseRoom? room = FindPlace(characterMap, character, CHARACTER_KIND);
        if (room != null)
        {
            room.remove_character(character);
        }
        ForgetPlace(characterMap, character, CHARACTER_KIND);
    }

    public void set_character_behavior(uint character, uint behavior)
    {
        BaseRoom? room = FindPlace(characterMap, character, CHARACTER_KIND);
        if (room == null)
        {
            return;
        }

        CharacterRecord? record = room.find_character(character);
        if (record != null)
        {
            record.properties.behavior = (int)behavior;
            record.changed = true;
        }
    }

    public uint add_behavior(ScriptBehavior behavior, uint client)
    {
        BaseRoom? room = get_room(behavior.room);
        if (room == null)
        {
            return unchecked((uint)-1);
        }

        uint added = room.add_behavior(behavior, client);
        behaviorMap.emplace(added, room);
        return added;
    }

    public void remove_behavior(uint behavior)
    {
        BaseRoom? room = FindPlace(behaviorMap, behavior, BEHAVIOR_KIND);
        if (room != null)
        {
            room.remove_behavior(behavior);
        }
        ForgetPlace(behaviorMap, behavior, BEHAVIOR_KIND);
    }

    public uint add_mission(MissionVendorProperties properties, uint client)
    {
        BaseInfo? @base = get_base(properties.@base);
        if (@base == null)
        {
            return unchecked((uint)-1);
        }

        uint added = @base.add_mission(properties, client);
        missionMap.emplace(added, @base);
        return added;
    }

    public void remove_mission(uint mission)
    {
        BaseInfo? @base = FindPlace(missionMap, mission, MISSION_KIND);
        if (@base != null)
        {
            @base.remove_mission(mission);
        }
        ForgetPlace(missionMap, mission, MISSION_KIND);
    }

    public int get_mission_count(uint @base, uint client)
    {
        BaseInfo? info = get_base(@base);
        return info != null ? info.get_mission_count(client) : 0;
    }

    public void mission_acceptance(uint mission, bool accepted, FmtStr text, uint client)
    {
        BaseInfo? @base = FindPlace(missionMap, mission, MISSION_KIND);
        if (@base != null)
        {
            @base.send_mission_acceptance(mission, accepted, text, client);
        }
    }

    public uint add_news(NewsBroadcastProperties properties, uint client)
    {
        BaseInfo? @base = get_base(properties.@base);
        if (@base == null)
        {
            return unchecked((uint)-1);
        }

        uint added = @base.add_news(properties, client);
        newsMap.emplace(added, @base);
        return added;
    }

    public void remove_news(uint item)
    {
        BaseInfo? @base = FindPlace(newsMap, item, NEWS_KIND);
        if (@base != null)
        {
            @base.remove_news(item);
        }
        ForgetPlace(newsMap, item, NEWS_KIND);
    }

    public uint add_ambient(AmbientScriptProperties properties, uint client)
    {
        BaseRoom? room = get_room(properties.room);
        if (room == null)
        {
            return unchecked((uint)-1);
        }

        uint added = room.add_ambient(properties, client);
        ambientMap.emplace(added, room);
        return added;
    }

    public void remove_ambient(uint ambient)
    {
        BaseRoom? room = FindPlace(ambientMap, ambient, AMBIENT_KIND);
        if (room != null)
        {
            room.remove_ambient(ambient);
        }
        ForgetPlace(ambientMap, ambient, AMBIENT_KIND);
    }
}

public static partial class Globals
{
    public static void StartupBases(uint arg0)
    {
        BaseDB.get().load();
    }

    public static void UpdateBases(float arg0)
    {
        BaseDB.get().update();
    }

    public static void ShutdownBases()
    {
        BaseDB.get().shutdown();
    }

    public static void RemoveClientFromBase(uint client)
    {
        PlayerData player = Players[client];
        uint location = player.location;
        uint @base = player.@base;

        if ((@base & 0x3FFFFFFF) != 0)
        {
            if ((location & 0x3FFFFFFF) != 0)
            {
                BaseDB.get().exit_location(client, location);
            }
            BaseDB.get().exit_base(client, @base);
        }

        player.@base = 0;
        player.location = 0;
    }
}

internal static partial class BaseDB_cpp
{
    internal static readonly string? PLAYER_FIDGET_SCRIPT = "scripts\\extras\\player_fidget.thn";
    internal const int GOOD_COMMODITY = 0;
    internal static readonly string? CHARACTER_KIND = "npc character";
    internal static readonly string? BEHAVIOR_KIND = "behavior";
    internal static readonly string? MISSION_KIND = "mission vendor offer";
    internal static readonly string? NEWS_KIND = "news broadcast";
    internal static readonly string? AMBIENT_KIND = "ambient script";

    public partial class IDAllocator
    {
        public int alloc()
        {
            for (uint step = 1; step < ID_COUNT; step++)
            {
                uint id = (last + step) % ID_COUNT;
                if (!used[(int)id])
                {
                    used[(int)id] = true;
                    last = id;
                    return (int)id;
                }
            }
            return -1;
        }

        public void free(uint id)
        {
            if (id < ID_COUNT)
            {
                used[(int)id] = false;
            }
        }

        private const uint ID_COUNT = 4096;
        private global::System.Collections.BitArray used = new((int)ID_COUNT);
        private uint last = 0;
    }

    internal static IDAllocator characterIDs = new();
    internal static IDAllocator behaviorIDs = new();
    internal static IDAllocator ambientIDs = new();
    internal static IDAllocator missionIDs = new();
    internal static IDAllocator newsIDs = new();

    internal static uint AllocCharacterID()
    {
        int index = characterIDs.alloc();
        return index < 0 ? unchecked((uint)-1) : (uint)index + 1;
    }

    internal static void FreeCharacterID(uint id)
    {
        characterIDs.free(id - 1);
    }

    internal static int CountCommodities(BaseData? data, global::System.Func<MarketGoodInfo, bool> traded)
    {
        int count = 0;
        foreach (ref StdPair<uint, MarketGoodInfo> entry in data.market)
        {
            MarketGoodInfo info = entry.second;
            GoodInfo? good = GoodList.find_by_id(info.goodID);
            if (good != null && good.type == GOOD_COMMODITY && traded(info))
            {
                count++;
            }
        }
        return count;
    }

    internal static void ListCommodities(BaseData? data, global::System.Func<MarketGoodInfo, bool> traded, global::System.Span<uint> goods, ref int count)
    {
        int room = count;
        int n = 0;
        foreach (ref StdPair<uint, MarketGoodInfo> entry in data.market)
        {
            MarketGoodInfo info = entry.second;
            GoodInfo? good = GoodList.find_by_id(info.goodID);
            if (good != null && good.type == GOOD_COMMODITY && traded(info) && n < room)
            {
                goods[n++] = info.goodID;
            }
        }
        count = n;
    }

    internal static bool AddClient(StdVector<uint> clients, uint client)
    {
        if (Std.find(clients.begin(), clients.end(), client) != clients.end())
        {
            return false;
        }
        clients.push_back(client);
        return true;
    }

    internal static void RemoveClient(StdVector<uint> clients, uint client)
    {
        StdVector<uint>.Iterator it = Std.find(clients.begin(), clients.end(), client);
        if (it != clients.end())
        {
            clients.erase(it);
        }
    }

    internal static BaseInfo? FindPlace(StdMap<uint, BaseInfo?> places, uint id, string? kind)
    {
        StdMap<uint, BaseInfo?>.Iterator it = places.find(id);
        if (it == places.end())
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 161, "Could not find %s %u\n", kind, id);
            return null;
        }
        return it.Value.second;
    }

    internal static BaseRoom? FindPlace(StdMap<uint, BaseRoom?> places, uint id, string? kind)
    {
        StdMap<uint, BaseRoom?>.Iterator it = places.find(id);
        if (it == places.end())
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 161, "Could not find %s %u\n", kind, id);
            return null;
        }
        return it.Value.second;
    }

    internal static void ForgetPlace(StdMap<uint, BaseInfo?> places, uint id, string? kind)
    {
        if (places.erase(id) == 0)
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 174, "Could not find %s %u\n", kind, id);
        }
    }

    internal static void ForgetPlace(StdMap<uint, BaseRoom?> places, uint id, string? kind)
    {
        if (places.erase(id) == 0)
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 174, "Could not find %s %u\n", kind, id);
        }
    }

    internal static BaseDB baseDB = new();
}
