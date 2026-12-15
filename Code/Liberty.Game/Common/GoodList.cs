using System;

namespace Liberty.Game.Common;

public static class GoodList
{
    public static GoodInfo? FindById(GoodId id)
    {
        return s_goods.FindById(id);
    }

    public static GoodInfo Require(GoodId id)
    {
        return FindById(id) ?? throw new InvalidOperationException("The list has no such good.");
    }

    public static GoodInfo? FindByNickname(string? name)
    {
        return s_goods.FindByName(name);
    }

    public static GoodInfo? FindByArchetype(ArchetypeId id)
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

    public static GoodInfoList Get()
    {
        return GoodList.s_goods;
    }

    public static ArchetypeId GetArchetypeId(GoodId goodId)
    {
        GoodInfo? good = GoodList.FindById(goodId);
        return good != null ? good.ArchetypeId : ArchetypeId.None;
    }

    public static GoodId GetGoodId(ArchetypeId archetypeId)
    {
        GoodInfo? good = GoodList.FindByArchetype(archetypeId);
        return good != null ? good.GoodId : GoodId.None;
    }

    public static bool IsCombinable(ArchetypeId archetypeId)
    {
        GoodInfo? good = GoodList.FindByArchetype(archetypeId);
        return good != null && good.MultiCount;
    }
}
