using System;
namespace Liberty.Game.Content;

public class LootProperties
{
    public LootProperties()
    {
        DropChance = 0;
        MinWorth = 0;
        WorthMultiplier = 0;
        MinDrop = 0;
        MaxDrop = 0;
        MaxDropLarge = 0;
    }

    public GoodId Nickname;

    public float DropChance;

    public int MinWorth;

    public int WorthMultiplier;

    public int MinDrop;

    public int MaxDrop;

    public int MaxDropLarge;

    public static void ReadAll(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("mLootProps"))
            {
                continue;
            }

            LootProperties properties = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    properties.Nickname = GoodId.FromNickname(ini.GetValueString());
                }
                else if (ini.IsValue("drop_properties"))
                {
                    properties.DropChance = ini.GetValueFloat(0) * 0.01f;
                    properties.MinWorth = ini.GetValueInt(1);
                    properties.WorthMultiplier = ini.GetValueInt(2);
                    properties.MinDrop = ini.GetValueInt(3);
                    properties.MaxDrop = ini.GetValueInt(4);
                    properties.MaxDropLarge = ini.GetValueInt(5);
                }
            }
            ContentModule.Current._lootProperties.Add(properties);
        }
    }

    public static LootProperties FindDefaultCommodityLoot()
    {
        return FindOf(s_defaultCommodityId) ?? throw new InvalidOperationException("There are no default commodity loot properties.");
    }

    public static LootProperties FindDefaultEquipmentLoot()
    {
        return FindOf(s_defaultEquipmentId) ?? throw new InvalidOperationException("There are no default equipment loot properties.");
    }

    public static LootProperties? Find(GoodId good)
    {
        return FindOf(good);
    }

    private static readonly GoodId s_defaultCommodityId = GoodId.FromNickname("default_commodity");
    private static readonly GoodId s_defaultEquipmentId = GoodId.FromNickname("default_equipment");

    private static LootProperties? FindOf(GoodId nickname)
    {
        foreach (LootProperties properties in ContentModule.Current._lootProperties)
        {
            if (properties.Nickname == nickname)
            {
                return properties;
            }
        }
        return null;
    }
}
