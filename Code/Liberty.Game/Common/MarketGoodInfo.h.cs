global using static Liberty.Game.Common.TransactionType;

namespace Liberty.Game.Common;

public enum TransactionType
{
}

public partial class MarketGoodInfo : IClone<MarketGoodInfo>
{
    public uint goodID;
    public float price;
    public int minimum;
    public int stock;
    public TransactionType transType;
    public float rep;
    public float rank;

    public MarketGoodInfo Clone()
    {
        MarketGoodInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MarketGoodInfo other)
    {
        goodID = other.goodID;
        price = other.price;
        minimum = other.minimum;
        stock = other.stock;
        transType = other.transType;
        rep = other.rep;
        rank = other.rank;
    }
}

public static partial class Globals
{
    public static bool IsSoldByBase(MarketGoodInfo good)
    {
        return (int)good.transType == 0 || (int)good.transType == 2;
    }

    public static bool IsBoughtByBase(MarketGoodInfo good)
    {
        return (int)good.transType == 0 || (int)good.transType == 1;
    }
}
