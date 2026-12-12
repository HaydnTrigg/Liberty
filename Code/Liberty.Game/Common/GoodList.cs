namespace Liberty.Game.Common;

public static class GoodList
{
    public static GoodInfo? FindById(uint id)
    {
        return s_goods.FindById(id);
    }

    public static GoodInfo? FindByNickname(string? name)
    {
        return s_goods.FindByName(name);
    }

    public static GoodInfo? FindByArchetype(uint id)
    {
        return s_goods.FindByArchetype(id);
    }

    internal static GoodInfoList s_goods = new();

    public static void Destroy()
    {
        GoodList.s_goods.Destroy();
    }

    public static void Load(string? fileName)
    {
        GoodList.s_goods.Load(fileName);
    }

    public static GoodInfoList? Get()
    {
        return GoodList.s_goods;
    }

    public static uint GetArchetypeId(uint goodId)
    {
        GoodInfo? good = GoodList.FindById(goodId);
        return good != null ? good.ArchetypeId : 0;
    }

    public static uint GetGoodId(uint archetypeId)
    {
        GoodInfo? good = GoodList.FindByArchetype(archetypeId);
        return good != null ? good.GoodId : 0;
    }

    public static bool IsCombinable(uint archetypeId)
    {
        GoodInfo? good = GoodList.FindByArchetype(archetypeId);
        return good != null && good.MultiCount;
    }
}
