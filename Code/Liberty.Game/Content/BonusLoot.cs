using System;
using System.Collections.Generic;

namespace Liberty.Game.Content;

public class BonusLoot
{
    public BonusLoot()
    {
        Archetype = ArchetypeId.None;
        MinCount = 0;
        MaxCount = 0;
        MinDifficulty = 0.0f;
        MaxDifficulty = 0.0f;
    }

    public ArchetypeId Archetype;
    public int MinCount;
    public int MaxCount;
    public float MinDifficulty;
    public float MaxDifficulty;

    public static BonusLoot? Pick(ReputationGroupId group, float difficulty)
    {
        WeightedVector<BonusLoot?> choices = new();

        if (ContentModule.Current._bonusLoot.TryGetValue(AnyGroup, out List<(BonusLoot loot, float weight)>? any))
        {
            AddChoices(choices, any, difficulty);
        }
        if (ContentModule.Current._bonusLoot.TryGetValue(group, out List<(BonusLoot loot, float weight)>? own))
        {
            AddChoices(choices, own, difficulty);
        }

        int choice = choices.Pick();
        return choice != -1 ? choices[choice].value : null;
    }

    public static float GetChance()
    {
        return ContentModule.Current._bonusLootChance;
    }

    public static void Read(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Global"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("BonusLootDropChance"))
                    {
                        float chance = ini.GetValueFloat(0);
                        if (chance > 0.0f && !(chance < 1.0f))
                        {
                            ContentModule.Current._bonusLootChance = 1.0f;
                        }
                        else if (!(chance > 0.0f))
                        {
                            ContentModule.Current._bonusLootChance = 0.0f;
                        }
                        else
                        {
                            ContentModule.Current._bonusLootChance = chance;
                        }
                    }
                }
            }
            else if (ini.IsHeader("RMBonusLoot"))
            {
                ReadBlock(ini);
            }
        }
    }

    public static SortedDictionary<ReputationGroupId, List<(BonusLoot loot, float weight)>> Census()
    {
        return ContentModule.Current._bonusLoot;
    }

    private static ReputationGroupId AnyGroup => ReputationGroupId.None;

    private static void ReadBlock(IniFileReader ini)
    {
        BonusLoot loot = new();
        float weight = 0.0f;
        VectorSet<ReputationGroupId> groups = new();

        while (ini.ReadValue())
        {
            if (ini.IsValue("archetype"))
            {
                GameApi.GetEquipmentId(ref loot.Archetype, ini.GetValueString(0));
            }
            else if (ini.IsValue("num_to_drop"))
            {
                loot.MinCount = ini.GetValueInt(0);
                loot.MaxCount = ini.IsValueEmpty(1) ? loot.MinCount : ini.GetValueInt(1);
            }
            else if (ini.IsValue("faction"))
            {
                if (string.Equals(ini.GetValueString(0), "all", StringComparison.OrdinalIgnoreCase))
                {
                    groups.AddUnique(AnyGroup);
                }
                else
                {
                    for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        ReputationGroupId group = default;
                        Reputations.GetReputationGroup(ref group, ini.GetValueString(valueIndex));
                        groups.AddUnique(group);
                    }
                }
            }
            else if (ini.IsValue("difficulty_range"))
            {
                loot.MinDifficulty = ini.GetValueFloat(0);
                loot.MaxDifficulty = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("weight"))
            {
                weight = (float)ini.GetValueInt(0);
            }
        }

        foreach (ReputationGroupId group in groups)
        {
            if (!ContentModule.Current._bonusLoot.TryGetValue(group, out List<(BonusLoot loot, float weight)>? loots))
            {
                loots = new List<(BonusLoot loot, float weight)>();
                ContentModule.Current._bonusLoot.Add(group, loots);
            }
            loots.Add((loot, weight));
        }
    }

    private static void AddChoices(WeightedVector<BonusLoot?> choices, List<(BonusLoot loot, float weight)> loots, float difficulty)
    {
        foreach ((BonusLoot loot, float weight) in loots)
        {
            if (loot.MinDifficulty <= difficulty && difficulty <= loot.MaxDifficulty)
            {
                choices.Add((loot, weight));
            }
        }
    }
}
