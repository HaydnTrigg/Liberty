
namespace Liberty.Game.Common;

public partial class BaseData
{
    public uint get_base_id()
    {
        return baseID;
    }

    public StdList<RoomData?>? get_const_room_data_list()
    {
        return roomDataList;
    }

    public StdMap<uint, MarketGoodInfo>? get_market()
    {
        return market;
    }

    public float get_price_variance()
    {
        return priceVariance;
    }

    public StdList<RoomData?>? get_room_data_list()
    {
        return roomDataList;
    }

    public float get_ship_repair_cost()
    {
        return shipRepairCost;
    }

    public uint get_start_location()
    {
        return startLocation;
    }

    public uint baseID;
    public uint startLocation;
    public float priceVariance;
    public float shipRepairCost;
    public StdMap<uint, MarketGoodInfo> market = new(() => new MarketGoodInfo());
    public StdList<RoomData?> roomDataList = new();
}
