using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class TraderCargo
{
    public static uint RoundPrice(uint price)
    {
        if (price <= 100)
        {
            return price;
        }

        global::System.Span<uint> digits = stackalloc uint[16];
        int count = 0;
        uint scale = 1;
        for (uint rest = price; rest > 0; rest /= 10)
        {
            digits[count++] = rest % 10;
            scale *= 10;
        }

        bool keepsThirdDigit = digits[count - 1] < 5;
        uint result = 0;
        scale /= 10;
        result += digits[--count] * scale;
        scale /= 10;
        result += digits[--count] * scale;
        scale /= 10;
        if (keepsThirdDigit)
        {
            count--;
            result += (uint)(digits[count] < 5 ? 0 : 5) * scale;
        }
        return result;
    }

    public static void FitCargo(ArchetypeId shipArchetype, WeightedVector<GoodCount> cargo)
    {
        uint space = 0;
        GameApi.GetCargoHoldSize(shipArchetype, ref space);
        space = (uint)DoubleToLong(space * 0.8);

        uint totalWeight = 0;
        foreach ((GoodCount good, float weight) in cargo)
        {
            totalWeight = (uint)FloatToLong(totalWeight + weight);
            if (good.Count > 0)
            {
                float volume = 0.0f;
                GameApi.GetGoodProperties(good.Id, ref volume);

                uint usedVolume = (uint)FloatToLong(good.Count * volume);
                space = usedVolume >= space ? 0 : space - usedVolume;
            }
        }

        for (int index = 0; index < cargo.Count;)
        {
            (GoodCount good, float weight) = cargo[index];
            if (weight > 0.0f && totalWeight > 0)
            {
                float share = weight / totalWeight * space;
                float volume = 0.0f;
                GameApi.GetGoodProperties(good.Id, ref volume);
                good.Count = volume > 0.0f && volume <= share ? (uint)FloatToLong(share / volume) : 0;
                cargo[index] = (good, weight);
            }

            if (good.Count == 0)
            {
                cargo.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }
    }

    public static void AddMarketGoods(List<GoodId> goods, List<GoodCount> market, WeightedVector<GoodCount> weighted)
    {
        foreach (GoodId good in goods)
        {
            foreach (GoodCount entry in market)
            {
                if (entry.Id == good)
                {
                    weighted.Add((entry, entry.Count != 0 ? (float)entry.Count : 1.0f));
                }
            }
        }
    }

    public static void PickCargo(NpcShipInfo info, WeightedVector<GoodCount> cargo)
    {
        cargo.Clear();

        BaseInfo? homeBase = null;
        BaseInfo? destinationBase = null;
        MetaBehaviorParameters parameters = (MetaBehaviorParameters)info.RequiredBehavior;
        ObjectId home = ObjectId.None;
        ObjectId destination = ObjectId.None;
        parameters.GetRoute(ref home, ref destination, ref homeBase, ref destinationBase);

        FactionProperties? properties = FactionProperties.Find(info.Reputation.Required.GetAffiliation());
        if (properties == null)
        {
            return;
        }
        bool goodFound = false;
        GoodId good = GoodId.None;
        GoodId wantedGood = GoodId.None;

        if (homeBase != null)
        {
            List<GoodCount> homeSales = new();
            homeBase.GetCommoditiesForSale(homeSales);
            WeightedVector<GoodCount> homeGoods = new();
            AddMarketGoods(properties.Goods, homeSales, homeGoods);

            List<GoodCount> destinationDemand = new();
            if (destinationBase != null)
            {
                destinationBase.GetCommoditiesInDemand(destinationDemand);
            }

            WeightedVector<GoodCount> tradeGoods = new();
            FilterMarketGoods(destinationDemand, homeGoods, tradeGoods);
            if (tradeGoods.Count != 0)
            {
                goodFound = true;
                good = PickGood(tradeGoods);
            }
            else
            {
                List<GoodCount> homeDemand = new();
                homeBase.GetCommoditiesInDemand(homeDemand);
                WeightedVector<GoodCount> homeWanted = new();
                AddMarketGoods(properties.Goods, homeDemand, homeWanted);

                WeightedVector<GoodCount> bothWanted = new();
                FilterMarketGoods(destinationDemand, homeWanted, bothWanted);
                if (bothWanted.Count != 0)
                {
                    goodFound = true;
                    good = PickGood(bothWanted);
                }
                else
                {
                    if (destinationBase != null)
                    {
                        List<GoodCount> destinationSales = new();
                        destinationBase.GetCommoditiesForSale(destinationSales);
                        WeightedVector<GoodCount> destinationGoods = new();
                        AddMarketGoods(properties.Goods, destinationSales, destinationGoods);
                        if (destinationGoods.Count != 0)
                        {
                            goodFound = true;
                            wantedGood = PickGood(destinationGoods);
                        }
                    }

                    if (!goodFound)
                    {
                        if (homeGoods.Count != 0)
                        {
                            goodFound = true;
                            good = PickGood(homeGoods);
                        }
                        else if (homeWanted.Count != 0)
                        {
                            goodFound = true;
                            good = PickGood(homeWanted);
                        }
                    }
                }
            }
        }
        else if (destinationBase != null)
        {
            List<GoodCount> destinationSales = new();
            destinationBase.GetCommoditiesForSale(destinationSales);
            WeightedVector<GoodCount> destinationGoods = new();
            AddMarketGoods(properties.Goods, destinationSales, destinationGoods);
            if (destinationGoods.Count != 0)
            {
                goodFound = true;
                wantedGood = PickGood(destinationGoods);
            }
            else
            {
                List<GoodCount> destinationDemand = new();
                destinationBase.GetCommoditiesInDemand(destinationDemand);
                WeightedVector<GoodCount> destinationWanted = new();
                AddMarketGoods(properties.Goods, destinationDemand, destinationWanted);
                if (destinationWanted.Count != 0)
                {
                    goodFound = true;
                    good = PickGood(destinationWanted);
                }
            }
        }

        if (!goodFound)
        {
            if (properties.Goods.Count == 0)
            {
                return;
            }
            good = properties.Goods[GameRandom.Index(properties.Goods.Count)];
        }

        parameters.Good = good;
        parameters.WantedGood = wantedGood;
        if (good != GoodId.None)
        {
            cargo.Add((new GoodCount(good, 1), 1.0f));
            FitCargo(info.ShipArchetype, cargo);
            foreach ((GoodCount entry, float _) in cargo)
            {
                info.Cargo.Add(entry);
            }
        }
    }

    private static void FilterMarketGoods(List<GoodCount> wanted, WeightedVector<GoodCount> goods, WeightedVector<GoodCount> result)
    {
        foreach (GoodCount want in wanted)
        {
            foreach ((GoodCount value, float weight) good in goods)
            {
                if (want.Id == good.value.Id)
                {
                    result.Add(good);
                }
            }
        }
    }

    private static GoodId PickGood(WeightedVector<GoodCount> goods)
    {
        return goods[goods.Pick()].value.Id;
    }
}
