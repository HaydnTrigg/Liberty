using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Bases;

public static class Markets
{
    public static void GetMinInventory(BaseId @base, GoodId good, ref int minimum)
    {
        ServerBaseInfo? baseInfo = good.IsValid ? Gameflow.FindMarket(@base) : null;
        if (baseInfo == null)
        {
            return;
        }

        minimum = baseInfo.GetMinInventory(good);
    }

    public static void GetCommoditiesForSaleCount(BaseId @base, ref int count)
    {
        count = 0;

        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        count = baseInfo.GetForSaleCount();
    }

    public static void GetCommoditiesForSale(BaseId @base, global::System.Span<GoodId> goods, ref int count)
    {
        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        baseInfo.GetForSale(goods, ref count);
    }

    public static void GetCommoditiesInDemandCount(BaseId @base, ref int count)
    {
        count = 0;

        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        count = baseInfo.GetInDemandCount();
    }

    public static void GetCommoditiesInDemand(BaseId @base, global::System.Span<GoodId> goods, ref int count)
    {
        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        baseInfo.GetInDemand(goods, ref count);
    }
}
