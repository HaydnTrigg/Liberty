
namespace Liberty.Client;
using static Liberty.Client.LocationMarket_cpp;

public partial class LocationMarket
{
    public LocationMarketGood? find_good(uint good)
    {
        var it = goods.find(good);
        if (it == goods.end())
        {
            return null;
        }
        return it.Value.second;
    }

    public void init(float variance, BaseData? @base)
    {
        foreach (GoodInfo? info in GoodList_get()!.goods)
        {
            LocationMarketGood good = new();
            MarketGoodInfo? entry = GetMarketGood(@base, info!.goodID);
            if (entry != null)
            {
                good.info.CopyFrom(entry);
            }
            else
            {
                good.info.goodID = info.goodID;
                good.info.price = info.price;
                good.info.minimum = 0;
                good.info.stock = 0;
                good.info.transType = (TransactionType)0;
            }
            good.count = 0;
            if (good.info.minimum != 0 && good.info.stock > 0)
            {
                good.count = UNLIMITED_COUNT;
            }
            good.price_scale = RandRange(1.0f - variance, 1.0f + variance);
            goods[info.goodID].CopyFrom(good);
        }
    }

    public int find_goods(StdList<LocationMarketGood?> list, int category)
    {
        int count = 0;
        foreach (ref var e in goods)
        {
            ref var good = ref e.second;
            if (good.count > 0 && IsCategory(good.info.goodID, category))
            {
                list.push_back(good);
                count++;
            }
        }
        return count;
    }

    public float get_price(uint good)
    {
        LocationMarketGood? entry = find_good(good);
        if (entry == null)
        {
            return 0.0f;
        }
        float price = (float)FloatToInt(entry.info.price * entry.price_scale);
        if (price > MAX_PRICE)
        {
            price = MAX_PRICE;
        }
        if (price < 0.0f)
        {
            price = 1.0f;
        }
        return price;
    }

    public int get_transaction_type(uint good)
    {
        LocationMarketGood? entry = find_good(good);
        if (entry == null)
        {
            return -1;
        }
        return (int)entry.info.transType;
    }

    public float get_rep(uint good)
    {
        LocationMarketGood? entry = find_good(good);
        if (entry == null)
        {
            return 0.0f;
        }
        return entry.info.rep;
    }

    public float get_rank(uint good)
    {
        LocationMarketGood? entry = find_good(good);
        if (entry == null)
        {
            return -1.0f;
        }
        return entry.info.rank;
    }

    public void buy(uint @base, uint good, uint count)
    {
        SGFGoodBuyInfo info = new();
        info.unknown00 = @base;
        info.unknown04 = 0;
        info.unknown08 = good;
        info.unknown0C = count;
        Globals.g_pServer!.GFGoodBuy(info, clientID);
    }

    public void sell(uint @base, uint good, uint count)
    {
        SGFGoodSellInfo info = new();
        info.unknown00 = @base;
        info.unknown04 = good;
        info.unknown08 = count;
        Globals.g_pServer!.GFGoodSell(info, clientID);
    }
}

internal static partial class LocationMarket_cpp
{
    internal const float MAX_PRICE = 9999999.0f;
    internal const int UNLIMITED_COUNT = 0x7F000000;

    internal static MarketGoodInfo? GetMarketGood(BaseData? @base, uint good)
    {
        BaseData? data = @base != null ? @base : locationController.get_current_base_data();
        var it = data!.market.find(good);
        if (it == data.market.end())
        {
            return null;
        }
        return it.Value.second;
    }

    internal static bool IsCategory(uint good, int category)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        return info != null && info.type == category;
    }
}
