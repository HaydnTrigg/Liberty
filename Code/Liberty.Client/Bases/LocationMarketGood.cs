namespace Liberty.Client.Bases;

public class LocationMarketGood
{
    public readonly MarketGoodInfo Entry = new();

    public int Count;

    public float PriceScale;

    public bool Buyable;

    public void CopyFrom(LocationMarketGood other)
    {
        Entry.CopyFrom(other.Entry);
        Count = other.Count;
        PriceScale = other.PriceScale;
        Buyable = other.Buyable;
    }
}
