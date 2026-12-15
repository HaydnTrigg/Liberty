using System.Collections.Generic;
using Liberty.Client.Flight;

namespace Liberty.Client.Bases;

public class LocationMarket
{
    public SortedDictionary<GoodId, LocationMarketGood> Goods = [];

    public LocationMarketGood? FindGood(GoodId good)
    {
        return Goods.GetValueOrDefault(good);
    }

    public void Init(float variance, BaseData? @base)
    {
        foreach (GoodInfo definition in GoodList.Get().Goods)
        {
            LocationMarketGood good = new();
            MarketGoodInfo? entry = GetMarketGood(@base, definition.GoodId);
            if (entry != null)
            {
                good.Entry.CopyFrom(entry);
            }
            else
            {
                good.Entry.GoodId = definition.GoodId;
                good.Entry.Price = definition.Price;
                good.Entry.Minimum = 0;
                good.Entry.Stock = 0;
                good.Entry.Transaction = TransactionType.BuysAndSells;
            }
            good.Count = 0;
            if (good.Entry.Minimum != 0 && good.Entry.Stock > 0)
            {
                good.Count = UnlimitedCount;
            }
            good.PriceScale = SpaceRandom.Range(1.0f - variance, 1.0f + variance);
            if (Goods.TryGetValue(definition.GoodId, out LocationMarketGood? existing))
            {
                existing.CopyFrom(good);
            }
            else
            {
                Goods.Add(definition.GoodId, good);
            }
        }
    }

    public int FindGoods(List<LocationMarketGood> list, GoodType category)
    {
        int count = 0;
        foreach (LocationMarketGood good in Goods.Values)
        {
            if (good.Count > 0 && IsCategory(good.Entry.GoodId, category))
            {
                list.Add(good);
                count++;
            }
        }
        return count;
    }

    public float GetPrice(GoodId good)
    {
        LocationMarketGood? entry = FindGood(good);
        if (entry == null)
        {
            return 0.0f;
        }
        float price = (float)FloatToInt(entry.Entry.Price * entry.PriceScale);
        if (price > MaxPrice)
        {
            price = MaxPrice;
        }
        if (price < 0.0f)
        {
            price = 1.0f;
        }
        return price;
    }

    public TransactionType? GetTransactionType(GoodId good)
    {
        LocationMarketGood? entry = FindGood(good);
        if (entry == null)
        {
            return null;
        }
        return entry.Entry.Transaction;
    }

    public float GetRequiredLevel(GoodId good)
    {
        LocationMarketGood? entry = FindGood(good);
        if (entry == null)
        {
            return 0.0f;
        }
        return entry.Entry.RequiredLevel;
    }

    public float GetRequiredReputation(GoodId good)
    {
        LocationMarketGood? entry = FindGood(good);
        if (entry == null)
        {
            return -1.0f;
        }
        return entry.Entry.RequiredReputation;
    }

    internal const float MaxPrice = 9999999.0f;

    internal const int UnlimitedCount = 0x7F000000;

    internal static MarketGoodInfo? GetMarketGood(BaseData? @base, GoodId good)
    {
        BaseData baseData = @base != null ? @base : LocationController.Instance.RequiredCurrentBaseData;
        return baseData.Market.GetValueOrDefault(good);
    }

    internal static bool IsCategory(GoodId good, GoodType category)
    {
        GoodInfo? definition = GoodList.FindById(good);
        return definition != null && definition.Type == category;
    }
}
