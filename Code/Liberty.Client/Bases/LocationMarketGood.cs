namespace Liberty.Client.Bases;

public class LocationMarketGood
{
    public MarketGoodInfo Entry = new();

    public int Count = 0;

    public float PriceScale = 0.0f;

    public bool Buyable = false;

    public void CopyFrom(LocationMarketGood other)
    {
        Entry.CopyFrom(other.Entry);
        Count = other.Count;
        PriceScale = other.PriceScale;
        Buyable = other.Buyable;
    }
}
