namespace Liberty.Game.Common;

public static class DataConfig
{
    public abstract class ProgressCallback
    {
        public abstract int Progress();
    }

    public static int Startup(string? file, Archetype.IClientObjectFactory? factory, DataConfig.ProgressCallback? progress)
    {
        bool canceled = false;
        if (s_startupCount++ != 0)
        {
            return 0;
        }

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            return 0;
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
                if (progress != null && progress.Progress() != 0)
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
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Archetype.LoadEquipment(path, false, factory) != 0, "EQUIPMENT", path);
                }
                else if (ini.IsValue("solar"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Archetype.LoadSolar(path, false, factory) != 0, "SOLAR", path);
                }
                else if (ini.IsValue("ships"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Archetype.LoadShips(path, false, factory) != 0, "SHIPS", path);
                }
                else if (ini.IsValue("asteroids"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Archetype.LoadAsteroids(path, factory) != 0, "ASTEROIDS", path);
                }
                else if (ini.IsValue("loadouts"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Loadout.Load(path) != 0, "LOADOUTS", path);
                }
                else if (ini.IsValue("bodyparts"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    CostumeDescriptions.LoadBodypartFile(path);
                }
                else if (ini.IsValue("costumes"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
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
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    Reputation.Startup(path);
                }
                else if (ini.IsValue("explosions"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WarnIfNothingNew(Archetype.LoadSimples(path, false, factory) != 0, "Explosion", path);
                }
                else if (ini.IsValue("fuses"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    FuseDatabase.AddFuseIniFile(path);
                }
                else if (ini.IsValue("WeaponModDB"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    WeaponModifierDatabase.Load(path);
                }
                else if (ini.IsValue("NewCharDB"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    NewCharacterOptions.TheDatabase!.Load(path);
                }
                else if (ini.IsValue("RtcSlider"))
                {
                    GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                    RtcSlider.Load(path);
                }
            }
        }

        StateGraphs.LoadStateGraphs(StateGraphs.StateGraphFile);
        return canceled ? 1 : 0;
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
        NewCharacterOptions.TheDatabase!.Clear();
    }

    internal static int s_startupCount = 0;

    internal static void WarnIfNothingNew(bool loaded, string? kind, string? path)
    {
        if (!loaded)
        {
            GameLog.Warning($"{kind} file '{path}' contains no new definitions.");
        }
    }
}
