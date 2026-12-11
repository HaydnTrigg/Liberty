using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.PetalDB_cpp;

public partial class PetalInterfaceDatabase
{
    public PetalInterfaceDatabase()
    {
    }

    public void destroy()
    {
        foreach (SortedDictionary<uint, PetalInterfaceDatabase.petal_record> category in records)
        {
            category.Clear();
        }
    }

    public void load_from_ini(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        string nickname = "";
        string mesh = "";
        string[] hardpoints = Arrays.Text(MAX_HARDPOINTS);

        INI_Reader ini = new INI_Reader();
        if (!ini.open(path))
        {
            COMMON_ERROR("Common/PetalDB.cpp", 67, $"Cannot open petal database file {path}\n");
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("ObjectTable"))
            {
                continue;
            }
            while (ini.read_value())
            {
                string? name = ini.get_name_ptr();
                int category = -1;
                if (string.Equals(name, "room", StringComparison.OrdinalIgnoreCase))
                {
                    category = 0;
                }
                else if (string.Equals(name, "cart", StringComparison.OrdinalIgnoreCase))
                {
                    category = 5;
                }
                else if (string.Equals(name, "prop", StringComparison.OrdinalIgnoreCase))
                {
                    category = 6;
                }
                else
                {
                    COMMON_ERROR("Common/PetalDB.cpp", 95, $"Invalid category '{name}' in petal database file {path}\n");
                }

                if (ini.is_value_empty(0) || ini.is_value_empty(1))
                {
                    COMMON_ERROR("Common/PetalDB.cpp", 101, $"Invalid PetalDB entry {ini.get_value_string()} in .ini file {path}, cannot find nickname and mesh\n");
                }

                nickname = ini.get_value_string(0)!;
                mesh = ini.get_value_string(1)!;

                int count = 0;
                for (int index = 2; count < MAX_HARDPOINTS && !ini.is_value_empty((uint)index); index++)
                {
                    hardpoints[count++] = ini.get_value_string((uint)index)!;
                }
                if (category != -1)
                {
                    add_record(category, nickname, mesh, hardpoints, count);
                }
            }
        }
        ini.close();
    }

    private static readonly string?[] get_category_CATEGORIES =
    [
        "Room", "Spaceship", "Solar", "Asteroid", "Equipment", "Equipment Cart", "Prop",
    ];

    public static int get_category(string? name)
    {
        if (name == null || name.Length == 0)
        {
            return -1;
        }
        for (int category = 0; category < 7; category++)
        {
            if (string.Equals(name, get_category_CATEGORIES[category], StringComparison.Ordinal))
            {
                return category;
            }
        }
        COMMON_WARNING("Common/PetalDB.cpp", 140, $"Unknown Petal category name {name}\n");
        return -1;
    }

    private void add_record(int category, string? nickname, string? name, string[] hardpoints, int count)
    {
        PetalInterfaceDatabase.petal_record record = new PetalInterfaceDatabase.petal_record();
        record.id = CreateID(nickname);
        record.name = name;
        for (int i = 0; i < count; i++)
        {
            record.hardpoints.Add(new UniqueCacheString(hardpoints[i]));
        }
        records[category].TryAdd(record.id, record);
    }

    public PetalInterfaceDatabase.petal_record? find_record(int category, uint id)
    {
        return records[category].GetValueOrDefault(id);
    }
}

public static partial class Globals
{
    public static void PetalDB_load(string? file_name)
    {
        petal_db.load_from_ini(file_name);
    }

    public static void PetalDB_destroy()
    {
        petal_db.destroy();
    }

    public static PetalInterfaceDatabase? PetalDB_get()
    {
        return petal_db;
    }
}

internal static partial class PetalDB_cpp
{
    internal const int MAX_HARDPOINTS = 16;
    internal static PetalInterfaceDatabase petal_db = new();
}
