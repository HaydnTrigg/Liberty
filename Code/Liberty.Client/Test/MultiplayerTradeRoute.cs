using System;
using System.Collections.Generic;
using Liberty.Client.Screens;
using static Liberty.Client.Test.RouteSteps;

namespace Liberty.Client.Test;

public static class MultiplayerTradeRoute
{
    public static readonly TestRoute Route = Route("mp-trade", Run);

    internal const ulong SettleTime = 2000;

    internal const ulong AnswerTime = 10000;

    private static IEnumerable<Func<bool>> Run()
    {
        foreach (Func<bool> step in JoinServer())
        {
            yield return step;
        }
        yield return TestDriver.IdleInBase;
        TestDriver.Report("in the base");
        MarketTestPurchase purchase = new();
        long settleStart = Environment.TickCount64;
        yield return () => (ulong)(Environment.TickCount64 - settleStart) > SettleTime && MarketTest.Buy(purchase);
        yield return Until(() => Holds(purchase, purchase.CashBefore - purchase.Price, purchase.CargoBefore + 1), AnswerTime,
            () => Why("the purchase was not reported", purchase));
        TestDriver.Report("the server reports the purchase");
        yield return () => MarketTest.Sell(purchase);
        yield return Until(() => Holds(purchase, purchase.CashBefore, purchase.CargoBefore), AnswerTime, () => Why("the sale was not reported", purchase));
        TestDriver.Report("the server reports the sale");
        TestDriver.Finish(true, null);
    }

    internal static bool Holds(MarketTestPurchase purchase, int cash, int cargo) =>
        Player.Cash == cash && MarketTest.CargoCount(purchase.ArchetypeId) == cargo;

    private static string Why(string what, MarketTestPurchase purchase)
    {
        int cargo = MarketTest.CargoCount(purchase.ArchetypeId);
        return $"{what}: the cash is {Player.Cash} and the cargo {cargo} (before: {purchase.CashBefore} and {purchase.CargoBefore}, price {purchase.Price})";
    }
}
