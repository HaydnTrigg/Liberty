
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.BonusLoot_cpp;

public static partial class Globals
{
    public static BonusLoot? PickBonusLoot(uint group, float difficulty)
    {
        weighted_vector<BonusLoot?> choices = new();

        if (ContentModule.Current.s_bonus_loot.TryGetValue(ANY_GROUP, out List<(BonusLoot loot, float weight)>? any))
        {
            AddBonusLootChoices(choices, any, difficulty);
        }
        if (ContentModule.Current.s_bonus_loot.TryGetValue(group, out List<(BonusLoot loot, float weight)>? own))
        {
            AddBonusLootChoices(choices, own, difficulty);
        }

        int choice = choices.Pick();
        return choice != -1 ? choices[choice].value : null;
    }

    public static float GetBonusLootChance()
    {
        return ContentModule.Current.s_bonus_loot_chance;
    }

    public static void ReadBonusLoot(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (ini.is_header("Global"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("BonusLootDropChance"))
                    {
                        float chance = ini.get_value_float(0);
                        if (chance > 0.0f && !(chance < 1.0f))
                        {
                            ContentModule.Current.s_bonus_loot_chance = 1.0f;
                        }
                        else if (!(chance > 0.0f))
                        {
                            ContentModule.Current.s_bonus_loot_chance = 0.0f;
                        }
                        else
                        {
                            ContentModule.Current.s_bonus_loot_chance = chance;
                        }
                    }
                }
            }
            else if (ini.is_header("RMBonusLoot"))
            {
                ReadBonusLootBlock(ini);
            }
        }
    }

    public static SortedDictionary<uint, List<(BonusLoot loot, float weight)>> CensusBonusLoot()
    {
        return ContentModule.Current.s_bonus_loot;
    }
}

internal static partial class BonusLoot_cpp
{
    internal const uint ANY_GROUP = 4294967295;

    internal static void ReadBonusLootBlock(INI_Reader ini)
    {
        BonusLoot loot = new();
        float weight = 0.0f;
        VectorSet<uint> groups = new();

        while (ini.read_value())
        {
            if (ini.is_value("archetype"))
            {
                Pub.GetEquipmentID(ref loot.archetype, ini.get_value_string(0));
            }
            else if (ini.is_value("num_to_drop"))
            {
                loot.min_count = ini.get_value_int(0);
                loot.max_count = ini.is_value_empty(1) ? loot.min_count : ini.get_value_int(1);
            }
            else if (ini.is_value("faction"))
            {
                if (string.Equals(ini.get_value_string(0), "all", StringComparison.OrdinalIgnoreCase))
                {
                    groups.AddUnique(ANY_GROUP);
                }
                else
                {
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        uint group = 0;
                        Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
                        groups.AddUnique(group);
                    }
                }
            }
            else if (ini.is_value("difficulty_range"))
            {
                loot.min_difficulty = ini.get_value_float(0);
                loot.max_difficulty = ini.get_value_float(1);
            }
            else if (ini.is_value("weight"))
            {
                weight = (float)ini.get_value_int(0);
            }
        }

        foreach (uint group in groups)
        {
            if (!ContentModule.Current.s_bonus_loot.TryGetValue(group, out List<(BonusLoot loot, float weight)>? loots))
            {
                loots = new List<(BonusLoot loot, float weight)>();
                ContentModule.Current.s_bonus_loot.Add(group, loots);
            }
            loots.Add((loot, weight));
        }
    }

    internal static void AddBonusLootChoices(weighted_vector<BonusLoot?> choices, List<(BonusLoot loot, float weight)> loots, float difficulty)
    {
        foreach ((BonusLoot loot, float weight) in loots)
        {
            if (loot.min_difficulty <= difficulty && difficulty <= loot.max_difficulty)
            {
                choices.Add((loot, weight));
            }
        }
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, List<(BonusLoot loot, float weight)>> s_bonus_loot = new();
    internal float s_bonus_loot_chance = 0.0f;
}
