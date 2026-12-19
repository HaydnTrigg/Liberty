using Liberty.Game.Content.Encounters;
using System;
using System.Collections.Generic;
using Liberty.Game.Content.RandomMissions;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public static class CriticalLoot
{
    public static void Read(IniReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("critical_loot"))
            {
                continue;
            }

            VignetteCriticalLoot loot = new();
            ContentModule.Current._criticalLoots.Add(loot);

            while (ini.ReadValue())
            {
                if (ini.IsValue("faction"))
                {
                    KillableSolar.ReadFactions(ini, ref loot.AllFactions, loot.Factions);
                }
                else if (ini.IsValue("archetype"))
                {
                    GameApi.GetEquipmentId(ref loot.Archetype, ini.GetString(0));
                }
                else if (ini.IsValue("name"))
                {
                    loot.DescriptionIndex = ini.GetInt(0);
                }
                else if (ini.IsValue("type"))
                {
                    for (uint valueIndex = 0; !ini.IsEmpty(valueIndex); valueIndex++)
                    {
                        string type = ini.GetString(valueIndex);
                        if (string.Equals(type, "destroy", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(LootGoal.Destroy);
                        }
                        else if (string.Equals(type, "tractor", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(LootGoal.Tractor);
                        }
                        else if (string.Equals(type, "return", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(LootGoal.Return);
                        }
                    }
                }
            }
        }
    }

    public static VignetteCriticalLoot? Find(ReputationGroupId faction, LootGoal goal)
    {
        List<VignetteCriticalLoot> found = new();
        foreach (VignetteCriticalLoot loot in ContentModule.Current._criticalLoots)
        {
            if ((loot.AllFactions || loot.Factions.Contains(faction)) && loot.Goals.Contains(goal))
            {
                found.Add(loot);
            }
        }

        return found.Count != 0 ? found[GameRandom.ElementIndex(found)] : null;
    }

    public static List<VignetteCriticalLoot> Census()
    {
        return ContentModule.Current._criticalLoots;
    }
}
