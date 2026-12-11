
using System.Collections.Generic;
namespace Liberty.Client;

public partial class LocationMarketGood
{
    public MarketGoodInfo info = new();
    public int count = 0;
    public float price_scale = 0.0f;
    public bool buyable = false;

    public void CopyFrom(LocationMarketGood other)
    {
        info.CopyFrom(other.info);
        count = other.count;
        price_scale = other.price_scale;
        buyable = other.buyable;
    }
}

public partial class LocationMarket
{
    public SortedDictionary<uint, LocationMarketGood> goods = [];
}
