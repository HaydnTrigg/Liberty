using System.Collections.Generic;

namespace Liberty.Game.Content;

public class PhantomLoot
{
    public PhantomLoot()
    {
        MinToughness = 0;
        MaxToughness = 0;
        Chance = 0;
        MinDrop = 0;
        MaxDrop = 0;
    }

    public IdString Nickname = new();

    public int MinToughness;

    public int MaxToughness;

    public float Chance;

    public int MinDrop;

    public int MaxDrop;

    public static void ReadAll(IniFileReader ini)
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
                    loot.Nickname = ini.GetValueString();
                }
                else if (ini.IsValue("toughness_range"))
                {
                    loot.MinToughness = ini.GetValueInt(0);
                    loot.MaxToughness = ini.GetValueInt(1);
                    if (loot.MaxToughness == -1)
                    {
                        loot.MaxToughness = int.MaxValue;
                    }
                }
                else if (ini.IsValue("percent_chance"))
                {
                    loot.Chance = ini.GetValueFloat(0) * 0.01f;
                }
                else if (ini.IsValue("num_to_drop"))
                {
                    loot.MinDrop = ini.GetValueInt(0);
                    loot.MaxDrop = ini.GetValueInt(1);
                }
            }
            ContentModule.Current._phantomLoot.Add(loot);
        }
    }

    public static void Get(int toughness, List<PhantomLoot?> loot)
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
