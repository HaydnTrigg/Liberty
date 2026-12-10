
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PetalDB_cpp;

public partial class PetalInterfaceDatabase
{
    public PetalInterfaceDatabase()
    {
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void destroy()
    {
        foreach (StdMap<uint, PetalInterfaceDatabase.petal_record> category in records)
        {
            category.clear();
        }
    }

    public void load_from_ini(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);

        string nickname = "";
        string mesh = "";
        string[] hardpoints = Arrays.Text(MAX_HARDPOINTS);

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(path, false))
        {
            COMMON_ERROR("Common/PetalDB.cpp", 67, "Cannot open petal database file %s\n", path);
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
                if (CRuntime.StrICmp(name, "room") == 0)
                {
                    category = 0;
                }
                else if (CRuntime.StrICmp(name, "cart") == 0)
                {
                    category = 5;
                }
                else if (CRuntime.StrICmp(name, "prop") == 0)
                {
                    category = 6;
                }
                else
                {
                    COMMON_ERROR("Common/PetalDB.cpp", 95, "Invalid category '%s' in petal database file %s\n", name, path);
                }

                if (ini.is_value_empty(0) || ini.is_value_empty(1))
                {
                    COMMON_ERROR("Common/PetalDB.cpp", 101, "Invalid PetalDB entry %s in .ini file %s, cannot find nickname and mesh\n",
                        ini.get_value_string(), path);
                }

                safe_strcpy(ref nickname, VALUE_SIZE, ini.get_value_string(0));
                safe_strcpy(ref mesh, VALUE_SIZE, ini.get_value_string(1));

                int count = 0;
                for (int index = 2; count < MAX_HARDPOINTS && !ini.is_value_empty((uint)index); index++)
                {
                    string? value = ini.get_value_string((uint)index);
                    safe_strcpy(ref hardpoints[count++], VALUE_SIZE, value);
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
            if (CRuntime.StrCmp(name, get_category_CATEGORIES[category]) == 0)
            {
                return category;
            }
        }
        COMMON_WARNING("Common/PetalDB.cpp", 140, "Unknown Petal category name %s\n", name);
        return -1;
    }

    private void add_record(int category, string? nickname, string? name, string[] hardpoints, int count)
    {
        PetalInterfaceDatabase.petal_record record = new PetalInterfaceDatabase.petal_record();
        record.id = CreateID(nickname);
        record.name = name;
        for (int i = 0; i < count; i++)
        {
            record.hardpoints.push_back(new UniqueCacheString(hardpoints[i]));
        }
        records[category].insert(new StdPair<uint, PetalInterfaceDatabase.petal_record>(record.id, record));
    }

    public PetalInterfaceDatabase.petal_record? find_record(int category, uint id)
    {
        var it = records[category].find(id);
        return it != records[category].end() ? it.Value.second : null;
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
    internal const int VALUE_SIZE = 0x400;
    internal static PetalInterfaceDatabase petal_db = new();
}
