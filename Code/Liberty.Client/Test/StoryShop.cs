using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

internal enum TradeKind
{
    SellMounted,

    BuyMounted,

    SellCommodities,

    BuyCargo,

    SellCargo,
}

internal sealed record Trade(TradeKind Kind, string Room, string? Archetype = null, string? Hardpoint = null, int Count = 1)
{
    internal static Trade SellMounted(string hardpoint) => new(TradeKind.SellMounted, Equipment, Hardpoint: hardpoint);

    internal static Trade BuyMounted(string archetype, string hardpoint) => new(TradeKind.BuyMounted, Equipment, archetype, hardpoint);

    internal static Trade SellCargo(string archetype) => new(TradeKind.SellCargo, Equipment, archetype, Count: int.MaxValue);

    internal static Trade BuyCargo(string archetype, int count) => new(TradeKind.BuyCargo, Commodities, archetype, Count: count);

    internal static Trade SellCommodities() => new(TradeKind.SellCommodities, Commodities);

    private const string Equipment = "Equipment", Commodities = "Trader";
}

internal sealed record Shop(string Base, Game.Content.StoryState State, Trade[] Trades);

internal static class StoryShop
{
    private const ulong TradeTime = 10000;

    private static Shop? s_shop;
    private static int s_trade;
    private static Func<bool>? s_done;
    private static ulong s_issued;

    internal static Shop? Done;

    internal static bool Run(Shop shop)
    {
        if (s_shop != shop)
        {
            s_shop = shop;
            s_trade = 0;
            s_done = null;
            TestDriver.Report($"shopping at {shop.Base}");
        }
        if (s_trade == shop.Trades.Length)
        {
            Done = shop;
            TestDriver.Report($"shopping at {shop.Base} done; {Player.Cash} credits");
            return true;
        }
        Trade trade = shop.Trades[s_trade];
        if (s_done == null)
        {
            RoomId room = TestDriver.FindRoom(trade.Room);
            if (room != RoomId.None && room != LocationController.Instance.CurrentRoom)
            {
                LocationController.Instance.GoToLocationLater(room, 0.0f, true);
                return false;
            }
            if (room != RoomId.None && !LocationController.Instance.IsRoomLoaded(room))
            {
                return false;
            }
            s_done = Issue(trade);
            s_issued = GameNow;
            return false;
        }
        if (s_done())
        {
            s_done = null;
            s_trade++;
        }
        else if (GameNow - s_issued > TradeTime)
        {
            TestDriver.Finish(false, $"the trade {trade} did not happen");
        }
        return false;
    }

    private static Func<bool> Issue(Trade trade)
    {
        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        ArchetypeId archetype = ArchetypeId.FromNickname(trade.Archetype);
        switch (trade.Kind)
        {
            case TradeKind.SellMounted:
            {
                if (Mounted(Require(trade.Hardpoint)) is not { } item || market.FindGood(GoodList.GetGoodId(item.GetArchetypeId())) is not { } good)
                {
                    return Failed(trade, "there is nothing to sell there");
                }
                int paid = NeuroNetInventory.UsedPrice(FloatToInt(market.GetPrice(good.Entry.GoodId) * item.GetStatus()));
                WeaponGroups.Instance.RemoveWeapon(item.Hardpoint.Value);
                good.Count++;
                TestDriver.Report($"selling the {GoodName(item.GetArchetypeId())} on {trade.Hardpoint} for {paid} credits");
                Player.RequestAddCash(paid);
                Player.RequestRemoveItem(item.GetId(), 1);
                return () => Mounted(Require(trade.Hardpoint)) == null;
            }

            case TradeKind.BuyMounted:
            {
                GoodId goodId = GoodList.GetGoodId(archetype);
                int price = FloatToInt(market.GetPrice(goodId));
                if (market.FindGood(goodId) is not { Count: > 0 } stock || price > Player.Cash)
                {
                    return Failed(trade, $"the base does not sell it or it costs more than {Player.Cash} credits");
                }
                stock.Count--;
                CacheString hardpoint = new(trade.Hardpoint);
                Player.RequestMountItem(archetype, hardpoint, 1.0f);
                WeaponGroups.Instance.AddWeapon(0, hardpoint.Value);
                Player.RequestRemoveCash(price);
                TestDriver.Report($"buying a {GoodName(archetype)} for {price} credits, mounted on {trade.Hardpoint}");
                return () => Mounted(Require(trade.Hardpoint))?.GetArchetypeId() == archetype;
            }

            case TradeKind.BuyCargo:
            {
                GoodId goodId = GoodList.GetGoodId(archetype);
                int price = FloatToInt(market.GetPrice(goodId)) * trade.Count;
                if (market.FindGood(goodId) is not { } stock || stock.Count < trade.Count || price > Player.Cash)
                {
                    return Failed(trade, $"the base does not sell {trade.Count} or they cost more than {Player.Cash} credits");
                }
                int held = MarketTest.CargoCount(archetype);
                stock.Count -= trade.Count;
                Player.RequestAddCargo(archetype, trade.Count, 1.0f);
                Player.RequestRemoveCash(price);
                TestDriver.Report($"buying {trade.Count} {GoodName(archetype)} for {price} credits");
                return () => MarketTest.CargoCount(archetype) == held + trade.Count;
            }

            case TradeKind.SellCargo:
            case TradeKind.SellCommodities:
            {
                int sold = 0;
                foreach (EquipmentItem item in Player.Equipment.Equip.ToArray())
                {
                    GoodInfo? info = GoodList.FindById(GoodList.GetGoodId(item.GetArchetypeId()));
                    bool wanted = trade.Kind == TradeKind.SellCargo ? item.GetArchetypeId() == archetype && !item.IsEquipped()
                        : info?.Type == GoodType.Commodity;
                    if (!wanted || market.FindGood(GoodList.GetGoodId(item.GetArchetypeId())) is not { } good)
                    {
                        if (wanted)
                        {
                            return Failed(trade, $"the base does not buy {GoodName(item.GetArchetypeId())}");
                        }
                        continue;
                    }
                    int count = item.Count;
                    int paid = FloatToInt(market.GetPrice(good.Entry.GoodId) * count);
                    good.Count += count;
                    TestDriver.Report($"selling {count} {GoodName(item.GetArchetypeId())} for {paid} credits");
                    Player.RequestAddCash(paid);
                    Player.RequestRemoveItem(item.GetId(), count);
                    sold++;
                }
                if (sold == 0)
                {
                    return Failed(trade, "there is nothing to sell");
                }
                return () => !Player.Equipment.Equip.Exists(item =>
                    trade.Kind == TradeKind.SellCargo ? item.GetArchetypeId() == archetype && !item.IsEquipped()
                        : GoodList.FindById(GoodList.GetGoodId(item.GetArchetypeId()))?.Type == GoodType.Commodity);
            }
        }
        return Failed(trade, "it is not a trade");
    }

    private static Func<bool> Failed(Trade trade, string why)
    {
        TestDriver.Finish(false, $"the trade {trade} cannot be made: {why}");
        return () => false;
    }

    private static EquipmentItem? Mounted(string hardpoint)
    {
        foreach (EquipmentItem item in Player.Equipment.Equip)
        {
            if (item.IsEquipped() && string.Equals(item.Hardpoint.Value, hardpoint, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }
        return null;
    }

    private static string GoodName(ArchetypeId archetype) =>
        Archetype.GetEquipment(archetype) is { } equipment ? ResourceStrings.LoadCopy(equipment.IdsName) : $"0x{archetype.Value:x8}";
}
