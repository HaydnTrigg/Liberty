
namespace Liberty.Game.Content;
using static Liberty.Game.Content.BonusLoot_cpp;

public static partial class Globals
{
    public static BonusLoot? PickBonusLoot(uint group, float difficulty)
    {
        weighted_vector<BonusLoot?> choices = new();

        StdMap<uint, StdVector<StdPair<BonusLoot, float>>>.Iterator any = s_bonus_loot.find(ANY_GROUP);
        StdMap<uint, StdVector<StdPair<BonusLoot, float>>>.Iterator own = s_bonus_loot.find(group);
        if (any != s_bonus_loot.end())
        {
            AddBonusLootChoices(choices, any.Value.second, difficulty);
        }
        if (own != s_bonus_loot.end())
        {
            AddBonusLootChoices(choices, own.Value.second, difficulty);
        }

        StdVector<StdPair<BonusLoot?, float>>.Iterator choice = choices.Pick();
        return choice != choices.end() ? choice.Value.first : null;
    }

    public static float GetBonusLootChance()
    {
        return s_bonus_loot_chance;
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
                            s_bonus_loot_chance = 1.0f;
                        }
                        else if (!(chance > 0.0f))
                        {
                            s_bonus_loot_chance = 0.0f;
                        }
                        else
                        {
                            s_bonus_loot_chance = chance;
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

    public static StdMap<uint, StdVector<StdPair<BonusLoot, float>>> CensusBonusLoot()
    {
        return s_bonus_loot;
    }
}

internal static partial class BonusLoot_cpp
{
    internal const uint ANY_GROUP = 4294967295;
    internal static StdMap<uint, StdVector<StdPair<BonusLoot, float>>> s_bonus_loot = new(() => new StdVector<StdPair<BonusLoot, float>>());
    internal static float s_bonus_loot_chance = 0.0f;

    internal static void ReadBonusLootBlock(INI_Reader ini)
    {
        StdPair<BonusLoot, float> loot = new(new BonusLoot(), 0.0f);
        VectorSet<uint> groups = new();

        while (ini.read_value())
        {
            if (ini.is_value("archetype"))
            {
                Pub.GetEquipmentID(ref loot.first.archetype, ini.get_value_string(0));
            }
            else if (ini.is_value("num_to_drop"))
            {
                loot.first.min_count = ini.get_value_int(0);
                loot.first.max_count = ini.is_value_empty(1) ? loot.first.min_count : ini.get_value_int(1);
            }
            else if (ini.is_value("faction"))
            {
                if (CRuntime.StrICmp(ini.get_value_string(0), "all") == 0)
                {
                    groups.insert(ANY_GROUP);
                }
                else
                {
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        uint group = 0;
                        Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
                        groups.insert(group);
                    }
                }
            }
            else if (ini.is_value("difficulty_range"))
            {
                loot.first.min_difficulty = ini.get_value_float(0);
                loot.first.max_difficulty = ini.get_value_float(1);
            }
            else if (ini.is_value("weight"))
            {
                loot.second = (float)ini.get_value_int(0);
            }
        }

        foreach (uint group in groups)
        {
            s_bonus_loot[group].push_back(loot);
        }
    }

    internal static void AddBonusLootChoices(weighted_vector<BonusLoot?> choices, StdVector<StdPair<BonusLoot, float>> loots, float difficulty)
    {
        foreach (ref StdPair<BonusLoot, float> loot in loots)
        {
            if (loot.first.min_difficulty <= difficulty && difficulty <= loot.first.max_difficulty)
            {
                choices.push_back(new StdPair<BonusLoot?, float>(loot.first, loot.second));
            }
        }
    }
}
