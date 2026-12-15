using Liberty.Game.Server.Space;
using System.Collections.Generic;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Bases;

public class BaseDatabase
{
    internal global::System.Collections.Generic.List<ServerBaseInfo> _bases = new();
    internal global::System.Collections.Generic.SortedDictionary<BaseId, ServerBaseInfo> _baseMap = new();
    internal global::System.Collections.Generic.SortedDictionary<RoomId, BaseRoom> _roomMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> _characterRooms = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> _behaviorRooms = new();
    internal global::System.Collections.Generic.Dictionary<uint, ServerBaseInfo> _missionBases = new();
    internal global::System.Collections.Generic.Dictionary<uint, ServerBaseInfo> _newsBases = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> _ambientRooms = new();

    public static BaseDatabase Get()
    {
        return ServerModule.Current._baseDatabase;
    }

    public void Load()
    {
        BaseDataList list = BaseDataList.Required;

        _bases.Capacity = list.Bases.Count;
        foreach (BaseData data in list.Bases)
        {
            _bases.Add(new ServerBaseInfo(data));
        }

        foreach (ServerBaseInfo @base in _bases)
        {
            _baseMap.TryAdd(@base.GetId(), @base);
            foreach (BaseRoom room in @base.GetRooms())
            {
                _roomMap.TryAdd(room.GetId(), room);
            }
        }
    }

    public void Shutdown()
    {
        _baseMap.Clear();
        _roomMap.Clear();
        _characterRooms.Clear();
        _behaviorRooms.Clear();
        _missionBases.Clear();
        _newsBases.Clear();
        _ambientRooms.Clear();
        _bases.Clear();
    }

    public void Update()
    {
        foreach (ServerBaseInfo @base in _bases)
        {
            if (@base.HasClients())
            {
                @base.Update();
            }
        }
    }

    public ServerBaseInfo? GetBase(BaseId @base)
    {
        if (!_baseMap.TryGetValue(@base, out ServerBaseInfo? baseInfo))
        {
            GameLog.Error($"Base {@base} is invalid");
            return null;
        }
        return baseInfo;
    }

    public BaseRoom? GetRoom(RoomId room)
    {
        if (!_roomMap.TryGetValue(room, out BaseRoom? location))
        {
            GameLog.Error($"Location {room} is invalid");
            return null;
        }
        return location;
    }

    public void EnterBase(BaseId @base)
    {
        ServerBaseInfo? baseInfo = GetBase(@base);
        if (baseInfo != null)
        {
            foreach (BaseRoom room in baseInfo.GetRooms())
            {
                room.GetData().Load();
            }
        }
    }

    public void ExitBase(BaseId @base)
    {
        GetBase(@base);
    }

    public void EnterLocation(ClientId client, RoomId room)
    {
        BaseRoom? location = GetRoom(room);
        if (location != null)
        {
            location.AddPlayer(client);
        }
    }

    public void ExitLocation(ClientId client, RoomId room)
    {
        BaseRoom? location = GetRoom(room);
        if (location != null)
        {
            location.RemovePlayer(client);
        }
    }

    public void BaseInfoRequest(ClientId client, BaseId @base, bool enter)
    {
        ServerBaseInfo? baseInfo = GetBase(@base);
        if (baseInfo == null)
        {
            return;
        }

        if (enter)
        {
            baseInfo.AddClient(client);
        }
        else
        {
            baseInfo.RemoveClient(client);
        }
    }

    public void LocationInfoRequest(ClientId client, RoomId room, bool enter)
    {
        BaseRoom? location = GetRoom(room);
        if (location == null)
        {
            return;
        }

        if (enter)
        {
            location.AddClient(client);
        }
        else
        {
            location.RemoveClient(client);
        }
    }

    public uint AddCharacter(CharacterProperties properties, ClientId client)
    {
        BaseRoom? room = GetRoom(properties.Room);
        if (room == null)
        {
            return 0;
        }

        uint character = room.AddCharacter(properties, client);
        _characterRooms.TryAdd(character, room);
        return character;
    }

    public void RemoveCharacter(uint character)
    {
        BaseRoom? room = FindPlace(_characterRooms, character, CharacterKind);
        if (room != null)
        {
            room.RemoveCharacter(character);
        }
        ForgetPlace(_characterRooms, character, CharacterKind);
    }

    public void SetCharacterBehavior(uint character, uint behavior)
    {
        BaseRoom? room = FindPlace(_characterRooms, character, CharacterKind);
        if (room == null)
        {
            return;
        }

        CharacterRecord? record = room.FindCharacter(character);
        if (record != null)
        {
            record.Properties.Behavior = (int)behavior;
            record.Changed = true;
        }
    }

    public uint AddBehavior(ScriptBehavior behavior, ClientId client)
    {
        BaseRoom? room = GetRoom(behavior.Room);
        if (room == null)
        {
            return unchecked((uint)-1);
        }

        uint added = room.AddBehavior(behavior, client);
        _behaviorRooms.TryAdd(added, room);
        return added;
    }

    public void RemoveBehavior(uint behavior)
    {
        BaseRoom? room = FindPlace(_behaviorRooms, behavior, BehaviorKind);
        if (room != null)
        {
            room.RemoveBehavior(behavior);
        }
        ForgetPlace(_behaviorRooms, behavior, BehaviorKind);
    }

    public uint AddMission(MissionVendorProperties properties, ClientId client)
    {
        ServerBaseInfo? @base = GetBase(properties.Base);
        if (@base == null)
        {
            return unchecked((uint)-1);
        }

        uint added = @base.AddMission(properties, client);
        _missionBases.TryAdd(added, @base);
        return added;
    }

    public void RemoveMission(uint mission)
    {
        ServerBaseInfo? @base = FindPlace(_missionBases, mission, MissionKind);
        if (@base != null)
        {
            @base.RemoveMission(mission);
        }
        ForgetPlace(_missionBases, mission, MissionKind);
    }

    public void MissionAcceptance(uint mission, bool accepted, FormattedText text, ClientId client)
    {
        ServerBaseInfo? @base = FindPlace(_missionBases, mission, MissionKind);
        if (@base != null)
        {
            @base.SendMissionAcceptance(mission, accepted, text, client);
        }
    }

    public uint AddNews(NewsBroadcastProperties properties, ClientId client)
    {
        ServerBaseInfo? @base = GetBase(properties.Base);
        if (@base == null)
        {
            return unchecked((uint)-1);
        }

        uint added = @base.AddNews(properties, client);
        _newsBases.TryAdd(added, @base);
        return added;
    }

    public void RemoveNews(uint item)
    {
        ServerBaseInfo? @base = FindPlace(_newsBases, item, NewsKind);
        if (@base != null)
        {
            @base.RemoveNews(item);
        }
        ForgetPlace(_newsBases, item, NewsKind);
    }

    public uint AddAmbient(AmbientScriptProperties properties, ClientId client)
    {
        BaseRoom? room = GetRoom(properties.Room);
        if (room == null)
        {
            return unchecked((uint)-1);
        }

        uint added = room.AddAmbient(properties, client);
        _ambientRooms.TryAdd(added, room);
        return added;
    }

    public void RemoveAmbient(uint ambient)
    {
        BaseRoom? room = FindPlace(_ambientRooms, ambient, AmbientKind);
        if (room != null)
        {
            room.RemoveAmbient(ambient);
        }
        ForgetPlace(_ambientRooms, ambient, AmbientKind);
    }

    public static void StartupBases()
    {
        BaseDatabase.Get().Load();
    }

    public static void UpdateBases()
    {
        BaseDatabase.Get().Update();
    }

    public static void ShutdownBases()
    {
        BaseDatabase.Get().Shutdown();
    }

    public static void RemoveClientFromBase(ClientId client)
    {
        PlayerData player = ServerModule.Current.Players[client];
        RoomId location = player.Location;
        BaseId @base = player.Base;

        if (@base.IsValid)
        {
            if (location.IsValid)
            {
                BaseDatabase.Get().ExitLocation(client, location);
            }
            BaseDatabase.Get().ExitBase(@base);
        }

        player.Base = BaseId.None;
        player.Location = RoomId.None;
    }

    internal static bool AddClientId(List<ClientId> clients, ClientId client)
    {
        if (clients.Contains(client))
        {
            return false;
        }
        clients.Add(client);
        return true;
    }

    internal static void RemoveClientId(List<ClientId> clients, ClientId client)
    {
        clients.Remove(client);
    }

    internal const string PlayerFidgetScript = "scripts\\extras\\player_fidget.thn";

    internal const int CommodityType = 0;

    internal const string CharacterKind = "npc character";

    internal const string BehaviorKind = "behavior";

    internal const string MissionKind = "mission vendor offer";

    internal const string NewsKind = "news broadcast";

    internal const string AmbientKind = "ambient script";

    internal static uint AllocateCharacterId()
    {
        int index = ServerModule.Current._characterIds.Allocate();
        return index < 0 ? unchecked((uint)-1) : (uint)index + 1;
    }

    internal static void FreeCharacterId(uint id)
    {
        ServerModule.Current._characterIds.Free(id - 1);
    }

    internal static int CountCommodities(BaseData data, global::System.Func<MarketGoodInfo, bool> traded)
    {
        int count = 0;
        foreach (MarketGoodInfo marketGood in data.Market.Values)
        {
            GoodInfo? good = GoodList.FindById(marketGood.GoodId);
            if (good != null && good.Type == CommodityType && traded(marketGood))
            {
                count++;
            }
        }
        return count;
    }

    internal static void ListCommodities(BaseData data, global::System.Func<MarketGoodInfo, bool> traded, global::System.Span<GoodId> goods, ref int count)
    {
        int capacity = count;
        int listed = 0;
        foreach (MarketGoodInfo marketGood in data.Market.Values)
        {
            GoodInfo? good = GoodList.FindById(marketGood.GoodId);
            if (good != null && good.Type == CommodityType && traded(marketGood) && listed < capacity)
            {
                goods[listed++] = marketGood.GoodId;
            }
        }
        count = listed;
    }

    internal static T? FindPlace<T>(Dictionary<uint, T> places, uint id, string? kind) where T : class
    {
        if (!places.TryGetValue(id, out T? place))
        {
            GameLog.Error($"Could not find {kind} {id}");
            return null;
        }
        return place;
    }

    internal static void ForgetPlace<T>(Dictionary<uint, T> places, uint id, string? kind)
    {
        if (!places.Remove(id))
        {
            GameLog.Error($"Could not find {kind} {id}");
        }
    }
}
