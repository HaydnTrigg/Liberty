using System;
using System.Collections.Generic;
using Liberty.Game.Content.RandomMissions;

namespace Liberty.Game.Content;

public static class CriticalLoot
{
    public static void Read(IniFileReader ini)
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
                    GameApi.GetEquipmentId(ref loot.Archetype, ini.GetValueString(0));
                }
                else if (ini.IsValue("name"))
                {
                    loot.NameStringId = ini.GetValueInt(0);
                }
                else if (ini.IsValue("type"))
                {
                    for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        string? type = ini.GetValueString(valueIndex);
                        if (string.Equals(type, "destroy", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(1);
                        }
                        else if (string.Equals(type, "tractor", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(2);
                        }
                        else if (string.Equals(type, "return", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.Goals.AddUnique(3);
                        }
                    }
                }
            }
        }
    }

    public static VignetteCriticalLoot? Find(uint faction, uint type)
    {
        List<VignetteCriticalLoot> found = new();
        foreach (VignetteCriticalLoot loot in ContentModule.Current._criticalLoots)
        {
            if ((loot.AllFactions || loot.Factions.Contains(faction)) && loot.Goals.Contains(type))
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
