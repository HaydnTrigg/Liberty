using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class MarketTest
{
    public static bool Sell(MarketTestPurchase purchase)
    {
        EquipmentItemList equipment = Player.Equipment;
        EquipmentItem? cargo = equipment != null ? equipment.FindMatchingCargo(purchase.ArchetypeId, 0, 1.0f) : null;
        LocationMarket? market = LocationController.Instance.GetMarket(purchase.Base);
        if (cargo == null || market == null)
        {
            TestDriver.Finish(false, "the bought commodity is not in the hold");
            return false;
        }

        if (market.FindGood(purchase.Good) is LocationMarketGood entry)
        {
            entry.Count += 1;
        }
        Player.RequestAddCash(purchase.Price);
        Player.RequestRemoveItem(cargo.GetId(), 1);
        TestDriver.Report("sold it back");
        return true;
    }

    public static int CargoCount(ArchetypeId archetypeId)
    {
        EquipmentItemList equipment = Player.Equipment;
        EquipmentItem? cargo = equipment != null ? equipment.FindMatchingCargo(archetypeId, 0, 1.0f) : null;
        return cargo != null ? (int)cargo.Count : 0;
    }

    public static bool Buy(MarketTestPurchase purchase)
    {
        BaseId @base = Player.GetBase();
        if (LocationController.Instance.GetMarket(@base) is not { } market)
        {
            TestDriver.Finish(false, "the base has no market");
            return false;
        }
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, GoodType.Commodity);
        foreach (LocationMarketGood? entry in goods)
        {
            GoodInfo? goodInfo = GoodList.FindById(entry.Entry.GoodId);
            int price = FloatToInt(market.GetPrice(entry.Entry.GoodId));
            if (goodInfo == null || !MarketGoodInfo.IsSoldByBase(entry.Entry) || !MarketGoodInfo.IsBoughtByBase(entry.Entry) || price <= 0 ||
                price > Player.Cash)
            {
                continue;
            }
            purchase.Base = @base;
            purchase.Good = entry.Entry.GoodId;
            purchase.ArchetypeId = goodInfo.ArchetypeId;
            purchase.Price = price;
            purchase.CashBefore = Player.Cash;
            purchase.CargoBefore = CargoCount(goodInfo.ArchetypeId);

            Require(market.FindGood(purchase.Good)).Count -= 1;
            Player.RequestAddCargo(purchase.ArchetypeId, 1, 1.0f);
            Player.RequestRemoveCash(price);
            TestDriver.Report($"bought a 0x{purchase.Good:x8} for {price} credits (had {purchase.CashBefore})");
            return true;
        }
        TestDriver.Finish(false, "the base sells no commodity the player can pay for");
        return false;
    }
}
