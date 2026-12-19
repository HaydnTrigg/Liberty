using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class PhantomLoot
{
    public IdString Nickname = new();

    public int MinToughness;

    public int MaxToughness;

    public float Chance;

    public int MinDrop;

    public int MaxDrop;

    public static void ReadAll(IniReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("PhantomLoot"))
            {
                continue;
            }

            PhantomLoot loot = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    loot.Nickname = ini.Value;
                }
                else if (ini.IsValue("toughness_range"))
                {
                    loot.MinToughness = ini.GetInt(0);
                    loot.MaxToughness = ini.GetInt(1);
                    if (loot.MaxToughness == -1)
                    {
                        loot.MaxToughness = int.MaxValue;
                    }
                }
                else if (ini.IsValue("percent_chance"))
                {
                    loot.Chance = ini.GetFloat(0) * 0.01f;
                }
                else if (ini.IsValue("num_to_drop"))
                {
                    loot.MinDrop = ini.GetInt(0);
                    loot.MaxDrop = ini.GetInt(1);
                }
            }
            ContentModule.Current._phantomLoot.Add(loot);
        }
    }

    public static void Get(int toughness, List<PhantomLoot> loot)
    {
        foreach (PhantomLoot entry in ContentModule.Current._phantomLoot)
        {
            if (entry.MinToughness <= toughness && entry.MaxToughness >= toughness)
            {
                loot.Add(entry);
            }
        }
    }
}
