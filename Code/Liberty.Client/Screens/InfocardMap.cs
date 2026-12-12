using System.Collections.Generic;

namespace Liberty.Client.Screens;

public static class InfocardMap
{
    public static void Create()
    {
        if (s_map == null)
        {
            s_map = [];
            Load(s_map);
        }
    }

    public static void Destroy()
    {
        s_map = null;
    }

    public static bool Find(int ids, ref InfocardMapEntry? entry)
    {
        if (s_map == null)
        {
            return false;
        }

        if (!s_map.TryGetValue((uint)ids, out InfocardMapEntry? found))
        {
            return false;
        }

        entry = found;
        return true;
    }

    public static void WriteCensus(CensusWriter census)
    {
        bool createdForCensus = s_map == null;
        Create();
        census.Section("client.infocard_map");
        foreach ((uint ids, InfocardMapEntry entry) in s_map!)
        {
            using CensusScope scope = new(census, $"infocard_map {ids}");
            census.Integer("infocard", entry.Infocard);
            census.Integer("flag1", entry.TradesEquipment);
            census.Integer("flag2", entry.TradesGoods);
            census.Integer("flag3", entry.TradesShips);
        }
        census.Integer("infocard_map.count", s_map.Count);
        if (createdForCensus)
        {
            Destroy();
        }
    }

    internal static SortedDictionary<uint, InfocardMapEntry>? s_map = null;

    internal static void Load(SortedDictionary<uint, InfocardMapEntry> entries)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, "interface\\InfocardMap.ini", null);

        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("InfocardMapTable"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (!ini.IsValue("map"))
                {
                    continue;
                }

                uint ids = (uint)FloatToInt(ini.GetValueFloat(0));
                InfocardMapEntry entry = new();
                entry.Infocard = (uint)FloatToInt(ini.GetValueFloat(1));
                entry.TradesEquipment = 1;
                entry.TradesGoods = 1;
                entry.TradesShips = 1;
                if (!ini.IsValueEmpty(2))
                {
                    entry.TradesEquipment = FloatToInt(ini.GetValueFloat(2));
                }
                if (!ini.IsValueEmpty(3))
                {
                    entry.TradesGoods = FloatToInt(ini.GetValueFloat(3));
                }
                if (!ini.IsValueEmpty(4))
                {
                    entry.TradesShips = FloatToInt(ini.GetValueFloat(4));
                }
                entries.TryAdd(ids, entry);
            }
        }
    }
}
