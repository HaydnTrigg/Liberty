
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.LootProps_cpp;

public static partial class Globals
{
    public static void ReadLootProps(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("mLootProps"))
            {
                continue;
            }

            LootProps props = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    props.nickname = ini.get_value_string();
                }
                else if (ini.is_value("drop_properties"))
                {
                    props.drop_chance = ini.get_value_float(0) * 0.01f;
                    props.min_worth = ini.get_value_int(1);
                    props.worth_mult = ini.get_value_int(2);
                    props.min_drop = ini.get_value_int(3);
                    props.max_drop = ini.get_value_int(4);
                    props.max_drop_large = ini.get_value_int(5);
                }
            }
            ContentModule.Current.g_loot_props.Add(props);
        }
    }

    public static LootProps? FindDefaultCommodityLoot()
    {
        return FindLootPropsOf(ID_DEFAULT_COMMODITY);
    }

    public static LootProps? FindDefaultEquipmentLoot()
    {
        return FindLootPropsOf(ID_DEFAULT_EQUIPMENT);
    }

    public static LootProps? FindLootProps(uint good)
    {
        return FindLootPropsOf(good);
    }

    public static void ReadPhantomLoot(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("PhantomLoot"))
            {
                continue;
            }

            PhantomLoot loot = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    loot.nickname = ini.get_value_string();
                }
                else if (ini.is_value("toughness_range"))
                {
                    loot.min_toughness = ini.get_value_int(0);
                    loot.max_toughness = ini.get_value_int(1);
                    if (loot.max_toughness == -1)
                    {
                        loot.max_toughness = int.MaxValue;
                    }
                }
                else if (ini.is_value("percent_chance"))
                {
                    loot.chance = ini.get_value_float(0) * 0.01f;
                }
                else if (ini.is_value("num_to_drop"))
                {
                    loot.min_drop = ini.get_value_int(0);
                    loot.max_drop = ini.get_value_int(1);
                }
            }
            ContentModule.Current.g_phantom_loot.Add(loot);
        }
    }

    public static void GetPhantomLoot(int toughness, List<PhantomLoot?> loot)
    {
        foreach (PhantomLoot entry in ContentModule.Current.g_phantom_loot)
        {
            if (entry.min_toughness <= toughness && entry.max_toughness >= toughness)
            {
                loot.Add(entry);
            }
        }
    }
}

internal static partial class LootProps_cpp
{
    internal static readonly uint ID_DEFAULT_COMMODITY = CreateID("default_commodity");
    internal static readonly uint ID_DEFAULT_EQUIPMENT = CreateID("default_equipment");

    internal static LootProps? FindLootPropsOf(uint nickname)
    {
        foreach (LootProps props in ContentModule.Current.g_loot_props)
        {
            if (props.nickname.get_id() == nickname)
            {
                return props;
            }
        }
        return null;
    }
}
