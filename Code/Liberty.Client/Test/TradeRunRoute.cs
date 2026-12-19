using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class TradeRunRoute
{
    public static readonly TestRoute Route = new() { Name = "trade-run", SkipsMenu = true, Start = Start, Update = Update };

    private enum Phase
    {
        Buy,
        Bought,
        Launch,
        Fly,
        Sell,
        Sold,
    }

    private record Purchase(GoodId Good, ArchetypeId ArchetypeId, int Count);

    private const ulong SettleTime = 500, AnswerTime = 15000, StatusInterval = 10000;

    private static readonly List<Purchase> s_bought = [];
    private static Phase s_phase;
    private static ulong s_phaseStart, s_settleStart, s_lastStatus;
    private static Destination s_destination;

    private const double DockingTime = 120.0;

    private static SystemId s_system;
    private static double s_systemEntered, s_systemLimit;
    private static int s_seed, s_paid, s_earned;

    private static void Start()
    {
        if (!Destination.TryRead(out s_destination))
        {
            TestDriver.Finish(false, "the destination is not set");
            return;
        }
        int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_SEED"), out s_seed);
        Enter(Phase.Buy);
    }

    private static void Enter(Phase phase)
    {
        s_phase = phase;
        s_phaseStart = GameNow;
        s_settleStart = GameNow;
    }

    private static bool Settled()
    {
        if (!TestDriver.IdleInBase())
        {
            s_settleStart = GameNow;
            return false;
        }
        return GameNow - s_settleStart > SettleTime;
    }

    private static void Update()
    {
        switch (s_phase)
        {
            case Phase.Buy:
                if (Settled())
                {
                    Buy();
                }
                break;

            case Phase.Bought:
                if (s_bought.TrueForAll(purchase => MarketTest.CargoCount(purchase.ArchetypeId) == purchase.Count))
                {
                    TestDriver.Report("the server reports the purchases");
                    Enter(Phase.Launch);
                }
                else if (GameNow - s_phaseStart > AnswerTime)
                {
                    TestDriver.Finish(false, "the purchases were not reported");
                }
                break;

            case Phase.Launch:
                if (TestDriver.LaunchAndFly())
                {
                    Enter(Phase.Fly);
                }
                break;

            case Phase.Fly:
                Fly();
                break;

            case Phase.Sell:
                if (Settled())
                {
                    Sell();
                }
                break;

            case Phase.Sold:
                if (s_bought.TrueForAll(purchase => MarketTest.CargoCount(purchase.ArchetypeId) == 0))
                {
                    TestDriver.Report($"sold for {s_earned} credits what cost {s_paid}");
                    TestDriver.Finish(true, null);
                }
                else if (GameNow - s_phaseStart > AnswerTime)
                {
                    TestDriver.Finish(false, "the sales were not reported");
                }
                break;
        }
    }

    private static void Buy()
    {
        if (LocationController.Instance.GetMarket(Player.GetBase()) is not { } market)
        {
            TestDriver.Finish(false, "the base has no market");
            return;
        }
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, GoodType.Commodity);
        Random random = new(s_seed);
        float space = Player.GetCargoCapacity() - Player.GetCargoSpaceOccupied();
        foreach (LocationMarketGood entry in goods)
        {
            GoodId good = entry.Entry.GoodId;
            GoodInfo? info = GoodList.FindById(good);
            int price = FloatToInt(market.GetPrice(good));
            if (info == null || !MarketGoodInfo.IsSoldByBase(entry.Entry) || price <= 0)
            {
                continue;
            }
            float volume = NeuroNetInventory.GetGoodVolume(good);
            int count = random.Next(1, 11);
            if (volume > 0.0f)
            {
                count = Math.Min(count, (int)(space / volume));
            }
            if (count <= 0 || (long)price * count > Player.Cash - s_paid)
            {
                TestDriver.Report($"no room or money for good 0x{good:x8}");
                continue;
            }
            space -= count * volume;
            s_paid += price * count;
            Require(market.FindGood(good)).Count -= count;
            Player.RequestAddCargo(info.ArchetypeId, count, 1.0f);
            Player.RequestRemoveCash(price * count);
            s_bought.Add(new Purchase(good, info.ArchetypeId, count));
            TestDriver.Report($"buying {count} of good 0x{good:x8} at {price}");
        }
        if (s_bought.Count == 0)
        {
            TestDriver.Finish(false, "nothing could be bought");
            return;
        }
        Enter(Phase.Bought);
    }

    private static void Fly()
    {
        if (OutOfSystemTime())
        {
            return;
        }
        if (TestDriver.IdleInBase())
        {
            TestDriver.Report("docked at the destination");
            Enter(Phase.Sell);
            return;
        }
        if (!TestDriver.InControlInSpace())
        {
            return;
        }
        Protect();
        GiveCargoWhenAsked();
        if (Stuck())
        {
            TestDriver.Finish(false, "the ship has stopped moving");
            return;
        }
        if (GameNow - s_lastStatus >= StatusInterval)
        {
            s_lastStatus = GameNow;
            PlayerWaypoint? next = Player.GetWaypoint(0);
            TestDriver.Report(next == null ? "flying; no waypoint" : string.Create(CultureInfo.InvariantCulture,
                $"flying; {Player.WaypointCount} waypoint(s), the next {(next.Position - PlayerObject().GetPosition()).Magnitude():F0} m away"));
        }
        if (FlyTo(s_destination.Dock, s_destination.Position, s_destination.System))
        {
            DockAt(s_destination.Dock, ObjectDatabase.FindById(s_destination.Dock, ObjectKind.Solar));
        }
    }

    private static bool OutOfSystemTime()
    {
        double now = Timing.GetGlobalTime();
        if (Player.System != s_system)
        {
            s_system = Player.System;
            s_systemEntered = now;
            s_systemLimit = 0.0;
        }
        string? name = Universe.GetSystem(s_system)?.GetNickname();
        if (s_systemLimit == 0.0 && TestDriver.InControlInSpace() && Player.GetWaypoint(0) != null)
        {
            Vector from = PlayerObject().GetPosition();
            float length = 0.0f;
            for (int index = 0; Player.GetWaypoint(index) is PlayerWaypoint waypoint; index++)
            {
                length += (waypoint.Position - from).Magnitude();
                from = waypoint.Position;
            }
            s_systemLimit = length / EngineConstants.CruisingSpeed + DockingTime;
            TestDriver.Report(string.Create(CultureInfo.InvariantCulture,
                $"{name}: {length:F0} m to fly, {s_systemLimit:F0} seconds to do it in"));
        }
        if (s_systemLimit == 0.0 || now - s_systemEntered <= s_systemLimit)
        {
            return false;
        }
        TestDriver.Finish(false, string.Create(CultureInfo.InvariantCulture,
            $"over the {s_systemLimit:F0} seconds to get through {name}"));
        return true;
    }

    private static void Sell()
    {
        if (LocationController.Instance.GetMarket(Player.GetBase()) is not { } market)
        {
            TestDriver.Finish(false, "the destination has no market");
            return;
        }
        foreach (Purchase purchase in s_bought)
        {
            EquipmentItem? item = Player.FindCargo(purchase.ArchetypeId);
            LocationMarketGood? entry = market.FindGood(purchase.Good);
            if (item == null || entry == null)
            {
                TestDriver.Report($"none of good 0x{purchase.Good:x8} left to sell");
                continue;
            }
            int count = (int)item.Count;
            int paid = FloatToInt(market.GetPrice(purchase.Good) * count);
            entry.Count += count;
            s_earned += paid;
            Player.RequestAddCash(paid);
            Player.RequestRemoveItem(item.GetId(), count);
            TestDriver.Report($"selling {count} of good 0x{purchase.Good:x8} for {paid}");
        }
        Enter(Phase.Sold);
    }
}
