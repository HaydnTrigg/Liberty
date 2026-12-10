using static Liberty.Game.Common.DataConfig_cpp;

namespace Liberty.Game.Common;

public static partial class DataConfig
{
    public static int startup(string? file, Archetype.ICliObjFactory? factory, DataConfig.ProgressCB? progress)
    {
        bool cancelled = false;
        if (startup_count++ != 0)
        {
            return 0;
        }

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            return 0;
        }

        string path = "";
        while (ini.read_header() && !cancelled)
        {
            if (!ini.is_header("Data"))
            {
                continue;
            }
            while (ini.read_value() && !cancelled)
            {
                if (progress != null && progress.progress(ini.get_value_string()) != 0)
                {
                    cancelled = true;
                }
                else if (ini.is_value("universe"))
                {
                    Universe.Startup(ini.get_value_string());
                }
                else if (ini.is_value("constants"))
                {
                    ReadConstants(ini.get_value_string());
                }
                else if (ini.is_value("equipment"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Archetype.LoadEquipment(path, false, factory) != 0, "EQUIPMENT", path);
                }
                else if (ini.is_value("solar"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Archetype.LoadSolar(path, false, factory) != 0, "SOLAR", path);
                }
                else if (ini.is_value("ships"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Archetype.LoadShips(path, false, factory) != 0, "SHIPS", path);
                }
                else if (ini.is_value("asteroids"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Archetype.LoadAsteroids(path, factory) != 0, "ASTEROIDS", path);
                }
                else if (ini.is_value("loadouts"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Loadout.Load(path, false) != 0, "LOADOUTS", path);
                }
                else if (ini.is_value("bodyparts"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    LoadBodypartDescriptions(path);
                }
                else if (ini.is_value("costumes"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    LoadCostumeDescriptions(path);
                }
                else if (ini.is_value("bases"))
                {
                    BaseDataList_load();
                }
                else if (ini.is_value("goods"))
                {
                    GoodList_load(ini.get_value_string());
                }
                else if (ini.is_value("markets"))
                {
                    BaseDataList_load_market_data(ini.get_value_string());
                }
                else if (ini.is_value("PetalDB"))
                {
                    PetalDB_load(ini.get_value_string());
                }
                else if (ini.is_value("Groups"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    Reputation.Startup(path);
                }
                else if (ini.is_value("explosions"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    warn_if_nothing_new(Archetype.LoadSimples(path, false, factory) != 0, "Explosion", path);
                }
                else if (ini.is_value("fuses"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    FuseDB.AddFuseINIFile(path);
                }
                else if (ini.is_value("WeaponModDB"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    WeaponModDB_load(path);
                }
                else if (ini.is_value("NewCharDB"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    NewChar.TheDB!.load(path);
                }
                else if (ini.is_value("RtcSlider"))
                {
                    GetFileSysPath(ref path, ini.get_value_string(), null);
                    RtcSlider.load(path);
                }
            }
        }

        Pub.StateGraph.load_state_graphs(Pub.StateGraph.STATE_GRAPH_FILE);
        return cancelled ? 1 : 0;
    }

    public static void shutdown()
    {
        if (--startup_count != 0)
        {
            return;
        }
        Pub.StateGraph.free_state_graphs();
        Loadout.Free();
        Archetype.Free();
        Archetype.FreeExplosions();
        FreeCostumeDescriptions();
        GoodList_destroy();
        PetalDB_destroy();
        BaseDataList_destroy();
        Universe.Shutdown();
        Reputation.Shutdown();
        FuseDB.Shutdown();
        WeaponModDB_destroy();
        NewChar.TheDB!.clear();
    }
}

internal static partial class DataConfig_cpp
{
    internal static int startup_count = 0;

    internal static bool warn_if_nothing_new(bool loaded, string? kind, string? path)
    {
        if (!loaded)
        {
            COMMON_WARNING("Common/DataConfig.cpp", 34, "%s file '%s' contains no new definitions.\n", kind, path);
        }
        return loaded;
    }
}
