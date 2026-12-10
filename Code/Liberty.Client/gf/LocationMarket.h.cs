
namespace Liberty.Client;

public partial class LocationMarketGood : IClone<LocationMarketGood>
{
    public MarketGoodInfo info = new();
    public int count = 0;
    public float price_scale = 0.0f;
    public bool buyable = false;

    public LocationMarketGood Clone()
    {
        LocationMarketGood copy = new();
        copy.CopyFrom(this);
        return copy;
    }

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
    public StdMap<uint, LocationMarketGood> goods = new(() => new LocationMarketGood());
}
