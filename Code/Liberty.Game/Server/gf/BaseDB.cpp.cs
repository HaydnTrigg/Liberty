
using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.BaseDB_cpp;

public partial class CharacterRecord
{
    public void send(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFUPDATECHAR(to, properties);
    }

    public void unsend(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFDESTROYCHARACTER(to, properties.room, properties.id);
    }

    public static void send_complete(uint to, uint room)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(to, room);
    }
}

public partial class BehaviorRecord
{
    public void send(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(to, behavior);
    }

    public void unsend(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(to, behavior.room, behavior.id);
    }

    public static void send_complete(uint to, uint room)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(to, room);
    }
}

public partial class AmbientScriptRecord
{
    public void send(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(to, properties);
    }

    public void unsend(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(to, properties.room, properties.id);
    }

    public static void send_complete(uint to, uint room)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(to, room);
    }
}

public partial class MissionComputerRecord
{
    public void send(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(to, properties);
    }

    public void unsend(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(to, properties.@base, properties.id);
    }

    public static void send_complete(uint to, uint @base)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(to, @base);
    }
}

public partial class NewsBroadcastRecord
{
    public void send(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(to, properties);
    }

    public void unsend(uint to)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(to, properties.@base, properties.id);
    }

    public static void send_complete(uint to, uint @base)
    {
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(to, @base);
    }
}

public partial class BaseRoom
{
    public void add_player(uint client)
    {
        PlayerData player = ServerModule.Current.Players[client];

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
        uint added = (uint)ServerModule.Current.behaviorIDs.alloc();
        record.behavior.id = added;
        behaviors.add(record, client, clients);
        return added;
    }

    public void remove_behavior(uint behavior)
    {
        behaviors.remove(behavior, clients);
        ServerModule.Current.behaviorIDs.free(behavior);
    }

    public uint add_ambient(AmbientScriptProperties properties, uint client)
    {
        AmbientScriptRecord record = new();
        record.properties.CopyFrom(properties);
        uint added = (uint)ServerModule.Current.ambientIDs.alloc();
        record.properties.id = added;
        ambients.add(record, client, clients);
        return added;
    }

    public void remove_ambient(uint ambient)
    {
        ambients.remove(ambient, clients);
        ServerModule.Current.ambientIDs.free(ambient);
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
            if (placement != null && string.Equals(placement, name, global::System.StringComparison.OrdinalIgnoreCase))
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
        rooms.Capacity = data.roomDataList.Count;
        foreach (RoomData? room in data.roomDataList)
        {
            rooms.Add(new BaseRoom(room.roomID, room));
        }
    }

    public void send_start_room(uint client)
    {
        uint room = data.startLocation;
        if (room == 0)
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 475, $"No start room in base {data.baseID}\n");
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

        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETSTARTROOM(client, id, room);
    }

    public MarketGoodInfo? get_market_good(uint good)
    {
        return data.market.GetValueOrDefault(good);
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
        uint added = (uint)ServerModule.Current.missionIDs.alloc();
        record.properties.id = added;
        missions.add(record, client, clients);
        return added;
    }

    public void remove_mission(uint mission)
    {
        missions.remove(mission, clients);
        ServerModule.Current.missionIDs.free(mission);
    }

    public void send_mission_acceptance(uint mission, bool accepted, FmtStr text, uint client)
    {
        MissionVendorAcceptance acceptance = new();
        acceptance.mission = mission;
        acceptance.@base = id;
        acceptance.accepted = accepted;
        acceptance.text.CopyFrom(text);
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(client, acceptance);
    }

    public uint add_news(NewsBroadcastProperties properties, uint client)
    {
        NewsBroadcastRecord record = new();
        record.properties.CopyFrom(properties);
        uint added = (uint)ServerModule.Current.newsIDs.alloc();
        record.properties.id = added;
        news.add(record, client, clients);
        return added;
    }

    public void remove_news(uint item)
    {
        news.remove(item, clients);
        ServerModule.Current.newsIDs.free(item);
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
        return ServerModule.Current.baseDB;
    }

    public void load()
    {
        BaseDataList? list = BaseDataList_get();

        bases.Capacity = list.baseDataList.Count;
        foreach (BaseData? data in list.baseDataList)
        {
            bases.Add(new BaseInfo(data));
        }

        foreach (BaseInfo @base in bases)
        {
            baseMap.TryAdd(@base.get_id(), @base);
            foreach (BaseRoom room in @base.get_rooms())
            {
                roomMap.TryAdd(room.get_id(), room);
            }
        }
    }

    public void shutdown()
    {
        baseMap.Clear();
        roomMap.Clear();
        characterMap.Clear();
        behaviorMap.Clear();
        missionMap.Clear();
        newsMap.Clear();
        ambientMap.Clear();
        bases.Clear();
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
        if (!baseMap.TryGetValue(@base, out BaseInfo? info))
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 674, $"Base {@base} is invalid\n");
            return null;
        }
        return info;
    }

    public BaseRoom? get_room(uint room)
    {
        if (!roomMap.TryGetValue(room, out BaseRoom? location))
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 685, $"Location {room} is invalid\n");
            return null;
        }
        return location;
    }

    public void enter_base(uint @base)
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

    public void exit_base(uint @base)
    {
        get_base(@base);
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
        characterMap.TryAdd(character, room);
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
        behaviorMap.TryAdd(added, room);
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
        missionMap.TryAdd(added, @base);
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
        newsMap.TryAdd(added, @base);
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
        ambientMap.TryAdd(added, room);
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
    public static void StartupBases()
    {
        BaseDB.get().load();
    }

    public static void UpdateBases()
    {
        BaseDB.get().update();
    }

    public static void ShutdownBases()
    {
        BaseDB.get().shutdown();
    }

    public static void RemoveClientFromBase(uint client)
    {
        PlayerData player = ServerModule.Current.Players[client];
        uint location = player.location;
        uint @base = player.@base;

        if ((@base & 0x3FFFFFFF) != 0)
        {
            if ((location & 0x3FFFFFFF) != 0)
            {
                BaseDB.get().exit_location(client, location);
            }
            BaseDB.get().exit_base(@base);
        }

        player.@base = 0;
        player.location = 0;
    }
}

public sealed partial class ServerModule
{
    internal readonly BaseDB baseDB = new();

    internal readonly BaseDB_cpp.IDAllocator characterIDs = new();
    internal readonly BaseDB_cpp.IDAllocator behaviorIDs = new();
    internal readonly BaseDB_cpp.IDAllocator ambientIDs = new();
    internal readonly BaseDB_cpp.IDAllocator missionIDs = new();
    internal readonly BaseDB_cpp.IDAllocator newsIDs = new();
}

internal static partial class BaseDB_cpp
{
    internal const string PLAYER_FIDGET_SCRIPT = "scripts\\extras\\player_fidget.thn";
    internal const int GOOD_COMMODITY = 0;
    internal const string CHARACTER_KIND = "npc character";
    internal const string BEHAVIOR_KIND = "behavior";
    internal const string MISSION_KIND = "mission vendor offer";
    internal const string NEWS_KIND = "news broadcast";
    internal const string AMBIENT_KIND = "ambient script";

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

    internal static uint AllocCharacterID()
    {
        int index = ServerModule.Current.characterIDs.alloc();
        return index < 0 ? unchecked((uint)-1) : (uint)index + 1;
    }

    internal static void FreeCharacterID(uint id)
    {
        ServerModule.Current.characterIDs.free(id - 1);
    }

    internal static int CountCommodities(BaseData? data, global::System.Func<MarketGoodInfo, bool> traded)
    {
        int count = 0;
        foreach (MarketGoodInfo info in data.market.Values)
        {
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
        foreach (MarketGoodInfo info in data.market.Values)
        {
            GoodInfo? good = GoodList.find_by_id(info.goodID);
            if (good != null && good.type == GOOD_COMMODITY && traded(info) && n < room)
            {
                goods[n++] = info.goodID;
            }
        }
        count = n;
    }

    internal static bool AddClient(List<uint> clients, uint client)
    {
        if (clients.Contains(client))
        {
            return false;
        }
        clients.Add(client);
        return true;
    }

    internal static void RemoveClient(List<uint> clients, uint client)
    {
        clients.Remove(client);
    }

    internal static T? FindPlace<T>(Dictionary<uint, T> places, uint id, string? kind) where T : class
    {
        if (!places.TryGetValue(id, out T? place))
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 161, $"Could not find {kind} {id}\n");
            return null;
        }
        return place;
    }

    internal static void ForgetPlace<T>(Dictionary<uint, T> places, uint id, string? kind)
    {
        if (!places.Remove(id))
        {
            SERVER_ERROR("Server/gf/BaseDB.cpp", 174, $"Could not find {kind} {id}\n");
        }
    }
}
