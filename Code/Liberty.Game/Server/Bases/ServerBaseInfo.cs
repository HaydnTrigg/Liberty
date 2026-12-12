using System.Collections.Generic;

namespace Liberty.Game.Server.Bases;

public class ServerBaseInfo
{
    public uint GetId()
    {
        return _id;
    }

    public global::System.Collections.Generic.List<BaseRoom> GetRooms()
    {
        return _rooms;
    }

    public bool HasClients()
    {
        return _clients.Count != 0;
    }

    public BaseData? Data;
    internal uint _id;
    internal global::System.Collections.Generic.List<BaseRoom> _rooms = new();
    internal RecordList<MissionComputerRecord> _missions = new();
    internal RecordList<NewsBroadcastRecord> _news = new();
    internal global::System.Collections.Generic.List<uint> _clients = new();

    public ServerBaseInfo(BaseData? data)
    {
        this.Data = data;
        _id = data.BaseId;
        _rooms.Capacity = data.RoomDataList.Count;
        foreach (RoomData? room in data.RoomDataList)
        {
            _rooms.Add(new BaseRoom(room.RoomId, room));
        }
    }

    public void SendStartRoom(uint client)
    {
        uint room = Data.StartLocation;
        if (room == 0)
        {
            GameLog.Error($"No start room in base {Data.BaseId}");
        }

        foreach (BaseRoom candidate in _rooms)
        {
            uint start = candidate.GetStartRoom();
            if (start != 0)
            {
                room = start;
                break;
            }
        }

        ServerModule.Current._client.SendSetStartRoom(client, _id, room);
    }

    public MarketGoodInfo? GetMarketGood(uint good)
    {
        return Data.Market.GetValueOrDefault(good);
    }

    public int GetMinInventory(uint good)
    {
        MarketGoodInfo? marketGood = GetMarketGood(good);
        return marketGood != null ? marketGood.Minimum : 0;
    }

    public float GetPrice(uint good)
    {
        MarketGoodInfo? marketGood = GetMarketGood(good);
        if (marketGood != null)
        {
            return marketGood.Price;
        }

        GoodInfo? nominal = GoodList.FindById(good);
        return nominal != null ? nominal.Price : 0.0f;
    }

    public int GetForSaleCount()
    {
        return BaseDatabase.CountCommodities(Data, MarketGoodInfo.IsSoldByBase);
    }

    public int GetInDemandCount()
    {
        return BaseDatabase.CountCommodities(Data, MarketGoodInfo.IsBoughtByBase);
    }

    public void GetForSale(global::System.Span<uint> goods, ref int count)
    {
        BaseDatabase.ListCommodities(Data, MarketGoodInfo.IsSoldByBase, goods, ref count);
    }

    public void GetInDemand(global::System.Span<uint> goods, ref int count)
    {
        BaseDatabase.ListCommodities(Data, MarketGoodInfo.IsBoughtByBase, goods, ref count);
    }

    public uint AddMission(MissionVendorProperties properties, uint client)
    {
        MissionComputerRecord record = new();
        record.Properties.CopyFrom(properties);
        uint added = (uint)ServerModule.Current._missionIds.Allocate();
        record.Properties.Id = added;
        _missions.Add(record, client, _clients);
        return added;
    }

    public void RemoveMission(uint mission)
    {
        _missions.Remove(mission, _clients);
        ServerModule.Current._missionIds.Free(mission);
    }

    public void SendMissionAcceptance(uint mission, bool accepted, FormattedText text, uint client)
    {
        MissionVendorAcceptance acceptance = new();
        acceptance.Mission = mission;
        acceptance.Base = _id;
        acceptance.Accepted = accepted;
        acceptance.Text.CopyFrom(text);
        ServerModule.Current._client.SendMissionVendorAcceptance(client, acceptance);
    }

    public uint AddNews(NewsBroadcastProperties properties, uint client)
    {
        NewsBroadcastRecord record = new();
        record.Properties.CopyFrom(properties);
        uint added = (uint)ServerModule.Current._newsIds.Allocate();
        record.Properties.Id = added;
        _news.Add(record, client, _clients);
        return added;
    }

    public void RemoveNews(uint item)
    {
        _news.Remove(item, _clients);
        ServerModule.Current._newsIds.Free(item);
    }

    public void AddClient(uint client)
    {
        if (BaseDatabase.AddClientId(_clients, client))
        {
            SendStartRoom(client);
            _missions.SendAll(client, _id);
            _news.SendAll(client, _id);
        }
    }

    public void RemoveClient(uint client)
    {
        BaseDatabase.RemoveClientId(_clients, client);
    }

    public void Update()
    {
        foreach (BaseRoom room in _rooms)
        {
            if (room.HasClients())
            {
                room.Update();
            }
        }
        _missions.Update(_clients);
        _news.Update(_clients);
    }
}
