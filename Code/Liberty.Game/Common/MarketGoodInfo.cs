namespace Liberty.Game.Common;

public class MarketGoodInfo
{
    public GoodId GoodId;
    public float Price;
    public int Minimum;
    public int Stock;
    public TransactionType Transaction;
    public float RequiredLevel;
    public float RequiredReputation;

    public void CopyFrom(MarketGoodInfo other)
    {
        GoodId = other.GoodId;
        Price = other.Price;
        Minimum = other.Minimum;
        Stock = other.Stock;
        Transaction = other.Transaction;
        RequiredLevel = other.RequiredLevel;
        RequiredReputation = other.RequiredReputation;
    }

    public static bool IsSoldByBase(MarketGoodInfo good)
    {
        return good.Transaction == TransactionType.BuysAndSells || good.Transaction == TransactionType.SellsOnly;
    }

    public static bool IsBoughtByBase(MarketGoodInfo good)
    {
        return good.Transaction == TransactionType.BuysAndSells || good.Transaction == TransactionType.BuysOnly;
    }

    public MarketGoodInfo()
    {
        Price = 1.0f;
        RequiredReputation = -1.0f;
    }
}
