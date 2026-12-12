namespace Liberty.Game.Server.Bases;

public static class Markets
{
    public static void GetMinInventory(uint @base, uint good, ref int minimum)
    {
        ServerBaseInfo? baseInfo = (good & 0x3FFFFFFF) != 0 ? Gameflow.FindMarket(@base) : null;
        if (baseInfo == null)
        {
            return;
        }

        minimum = baseInfo.GetMinInventory(good);
    }

    public static void GetCommoditiesForSaleCount(uint @base, ref int count)
    {
        count = 0;

        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        count = baseInfo.GetForSaleCount();
    }

    public static void GetCommoditiesForSale(uint @base, global::System.Span<uint> goods, ref int count)
    {
        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        baseInfo.GetForSale(goods, ref count);
    }

    public static void GetCommoditiesInDemandCount(uint @base, ref int count)
    {
        count = 0;

        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        count = baseInfo.GetInDemandCount();
    }

    public static void GetCommoditiesInDemand(uint @base, global::System.Span<uint> goods, ref int count)
    {
        ServerBaseInfo? baseInfo = Gameflow.FindMarket(@base);
        if (baseInfo == null)
        {
            return;
        }

        baseInfo.GetInDemand(goods, ref count);
    }
}
