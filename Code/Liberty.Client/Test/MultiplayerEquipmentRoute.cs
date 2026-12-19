using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class MultiplayerEquipmentRoute
{
    public static readonly TestRoute Route = new() { Name = "mp-equip", Start = Start, Update = Update };

    internal const ulong SettleTime = 2000;

    internal const ulong AnswerTime = 10000;

    public enum Step
    {
        StepJoin,

        StepToBase,

        StepSettle,

        StepMounted,
    }

    internal static Step s_step;

    internal static bool s_joining;

    internal static ulong s_stepStart;

    internal static ArchetypeId s_boughtArchetypeId;

    internal static CacheString s_boughtHardpoint = new();

    internal static int s_cashBefore;

    internal static int s_price;

    internal static void Next(Step next)
    {
        s_step = next;
        s_stepStart = (ulong)Environment.TickCount64;
    }

    internal static bool FitsType(Archetype.Gun? gun, HardpointType type)
    {
        for (int hardpointTypeIndex = 0; gun != null && hardpointTypeIndex < gun.GetHardpointTypeCount(); hardpointTypeIndex++)
        {
            if (gun.GetHardpointTypeByIndex(hardpointTypeIndex) == type)
            {
                return true;
            }
        }
        return false;
    }

    internal static bool FitsType(Archetype.ShieldGenerator? shieldGenerator, HardpointType type)
    {
        for (int hardpointTypeIndex = 0; shieldGenerator != null && hardpointTypeIndex < shieldGenerator.GetHardpointTypeCount(); hardpointTypeIndex++)
        {
            if (shieldGenerator.GetHardpointTypeByIndex(hardpointTypeIndex) == type)
            {
                return true;
            }
        }
        return false;
    }

    internal static CacheString? FreeHardpoint(ArchetypeId archetypeId)
    {
        Archetype.Gun? gun = null;
        Archetype.ShieldGenerator? shield = null;
        HardpointType type = HardpointTypes.OfEquipment(archetypeId, ref gun, ref shield);
        Archetype.Ship? ship = Archetype.GetShip(Player.ShipArchetype);
        EquipmentItemList equipment = Player.Equipment;
        if (type < HardpointType.Gun || ship == null || equipment == null)
        {
            return null;
        }
        foreach (Archetype.Ship.HardpointsOfType hardpointType in ship.HardpointTypes)
        {
            if (hardpointType.Type != type && !FitsType(gun, hardpointType.Type) && !FitsType(shield, hardpointType.Type))
            {
                continue;
            }
            foreach (CacheString name in hardpointType.Hardpoints)
            {
                if (equipment.FindEquipmentItem(name) == null)
                {
                    return name;
                }
            }
        }
        return null;
    }

    internal static bool BuyAndMount()
    {
        BaseId @base = Player.GetBase();
        LocationMarket? market = LocationController.Instance.GetMarket(@base);
        List<LocationMarketGood> goods = [];
        market?.FindGoods(goods, GoodType.Equipment);
        foreach (LocationMarketGood entry in goods)
        {
            GoodInfo? goodInfo = GoodList.FindById(entry.Entry.GoodId);
            int cost = FloatToInt(Require(market).GetPrice(entry.Entry.GoodId));
            if (goodInfo == null || !MarketGoodInfo.IsSoldByBase(entry.Entry) || goodInfo.FreeAmmoArchetype != ArchetypeId.None || cost <= 0 ||
                cost > Player.Cash)
            {
                continue;
            }
            if (FreeHardpoint(goodInfo.ArchetypeId) is not CacheString hardpoint)
            {
                continue;
            }
            s_boughtArchetypeId = goodInfo.ArchetypeId;
            s_boughtHardpoint = hardpoint;
            s_cashBefore = Player.Cash;
            s_price = cost;
            Require(Require(market).FindGood(entry.Entry.GoodId)).Count -= 1;
            Player.RequestMountItem(s_boughtArchetypeId, s_boughtHardpoint, 1.0f);
            Player.RequestRemoveCash(s_price);
            TestDriver.Report($"bought a 0x{entry.Entry.GoodId:x8} for {s_price} credits, mounted on {s_boughtHardpoint.GetString()}");
            return true;
        }
        TestDriver.Finish(false, "the base sells no equipment the player can pay for that fits a free hardpoint");
        return false;
    }

    internal static void Start()
    {
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepJoin:
                if (!s_joining && TestDriver.FindServer())
                {
                    s_joining = true;
                    if (TestDriver.JoinServer())
                    {
                        TestDriver.Report("character started");
                        Next(Step.StepToBase);
                    }
                }
                break;
            case Step.StepToBase:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Report("in the base");
                    Next(Step.StepSettle);
                }
                break;
            case Step.StepSettle:
                if ((ulong)Environment.TickCount64 - s_stepStart > SettleTime && BuyAndMount())
                {
                    Next(Step.StepMounted);
                }
                break;
            case Step.StepMounted:
            {
                EquipmentItem? mounted = Player.Equipment.FindEquipmentItem(s_boughtHardpoint);
                if (mounted != null && mounted.GetArchetypeId() == s_boughtArchetypeId && mounted.IsEquipped() &&
                    Player.Cash == s_cashBefore - s_price)
                {
                    TestDriver.Report("the server reports it mounted");
                    TestDriver.Finish(true, null);
                }
                else if ((ulong)Environment.TickCount64 - s_stepStart > AnswerTime)
                {
                    string why = $"the mount was not reported: {s_boughtHardpoint.GetString()} holds 0x{(mounted != null ? mounted.GetArchetypeId() : ArchetypeId.None):x8}, the cash is {Player.Cash} (before {s_cashBefore}, price {s_price})";
                    TestDriver.Finish(false, why);
                }
                break;
            }
        }
    }
}
