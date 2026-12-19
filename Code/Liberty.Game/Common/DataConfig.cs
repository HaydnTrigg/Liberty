using Liberty.Files;

namespace Liberty.Game.Common;

public static class DataConfig
{
    public abstract class ProgressCallback
    {
        public abstract bool Progress();
    }

    public static bool Startup(string file, Archetype.IClientObjectFactory? factory, DataConfig.ProgressCallback? progress)
    {
        bool canceled = false;
        if (s_startupCount++ != 0)
        {
            return true;
        }

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            return true;
        }

        string path = "";
        while (ini.ReadHeader() && !canceled)
        {
            if (!ini.IsHeader("Data"))
            {
                continue;
            }
            while (ini.ReadValue() && !canceled)
            {
                if (progress != null && !progress.Progress())
                {
                    canceled = true;
                }
                else if (ini.IsValue("universe"))
                {
                    Universe.Startup(ini.GetValueString());
                }
                else if (ini.IsValue("constants"))
                {
                    GameConstants.Read(ini.GetValueString());
                }
                else if (ini.IsValue("equipment"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Archetype.LoadEquipment(path, false, factory) != 0, "EQUIPMENT", path);
                }
                else if (ini.IsValue("solar"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Archetype.LoadSolar(path, false, factory) != 0, "SOLAR", path);
                }
                else if (ini.IsValue("ships"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Archetype.LoadShips(path, false, factory) != 0, "SHIPS", path);
                }
                else if (ini.IsValue("asteroids"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Archetype.LoadAsteroids(path, factory) != 0, "ASTEROIDS", path);
                }
                else if (ini.IsValue("loadouts"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Loadout.Load(path) != 0, "LOADOUTS", path);
                }
                else if (ini.IsValue("bodyparts"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    CostumeDescriptions.LoadBodypartFile(path);
                }
                else if (ini.IsValue("costumes"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    CostumeDescriptions.LoadCostumeFile(path);
                }
                else if (ini.IsValue("bases"))
                {
                    BaseDataList.LoadBases();
                }
                else if (ini.IsValue("goods"))
                {
                    GoodList.Load(ini.GetValueString());
                }
                else if (ini.IsValue("markets"))
                {
                    BaseDataList.LoadMarkets(ini.GetValueString());
                }
                else if (ini.IsValue("PetalDB"))
                {
                    PetalDatabase.Load(ini.GetValueString());
                }
                else if (ini.IsValue("Groups"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    Reputation.Startup(path);
                }
                else if (ini.IsValue("explosions"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WarnIfNothingNew(Archetype.LoadSimples(path, false, factory) != 0, "Explosion", path);
                }
                else if (ini.IsValue("fuses"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    FuseDatabase.AddFuseIniFile(path);
                }
                else if (ini.IsValue("WeaponModDB"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    WeaponModifierDatabase.Load(path);
                }
                else if (ini.IsValue("NewCharDB"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    NewCharacterOptions.TheDatabase.Load(path);
                }
                else if (ini.IsValue("RtcSlider"))
                {
                    path = DataFolder.Path(ini.GetValueString());
                    RtcSlider.Load(path);
                }
            }
        }

        StateGraphs.LoadStateGraphs(StateGraphs.StateGraphFile);
        return !canceled;
    }

    public static void Shutdown()
    {
        if (--s_startupCount != 0)
        {
            return;
        }
        StateGraphs.FreeStateGraphs();
        Loadout.Free();
        Archetype.Free();
        Archetype.FreeExplosions();
        CostumeDescriptions.Free();
        GoodList.Destroy();
        PetalDatabase.Destroy();
        BaseDataList.Destroy();
        Universe.Shutdown();
        Reputation.Shutdown();
        FuseDatabase.Shutdown();
        WeaponModifierDatabase.Destroy();
        NewCharacterOptions.TheDatabase.Clear();
    }

    internal static int s_startupCount = 0;

    internal static void WarnIfNothingNew(bool loaded, string? kind, string? path)
    {
        if (!loaded)
        {
            Log.Warning($"{kind} file '{path}' contains no new definitions.");
        }
    }
}
