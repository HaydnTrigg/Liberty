
namespace Liberty.Game.Content;
using Liberty.Files.Ini;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.MissionBoard_cpp;

public partial class RandomMissionInfo
{
    public RandomMissionInfo()
    {
        player = 0;
        system = 0;
        offer_group = unchecked((uint)-1);
        enemy_group = unchecked((uint)-1);
        offer_base = 0;
        reward = 0;
        rep_reward = 0.0f;
        rep_hit = 0.0f;
        time_limit = RANDOM_MISSION_TIME;
        difficulty = NO_DIFFICULTY;
        jump_pref = 0;
    }

    public virtual void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"offer_group = {(int)offer_group}"));
        file!.WriteLine(Invariant($"offer_base = {offer_base}"));
        file!.WriteLine(Invariant($"reward = {reward}"));
        WriteFloat(file, "rep_reward", rep_reward);
        WriteFloat(file, "rep_hit", rep_hit);
        WriteFloat(file, "difficulty", difficulty);
        file!.WriteLine(Invariant($"jump_pref = {jump_pref}"));
    }

    public virtual void read_value(INI_Reader ini)
    {
        if (ini.is_value("offer_group"))
        {
            offer_group = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("offer_base"))
        {
            offer_base = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("reward"))
        {
            reward = ini.get_value_int(0);
        }
        else if (ini.is_value("rep_reward"))
        {
            rep_reward = ini.get_value_float(0);
        }
        else if (ini.is_value("rep_hit"))
        {
            rep_hit = ini.get_value_float(0);
        }
        else if (ini.is_value("difficulty"))
        {
            difficulty = ini.get_value_float(0);
        }
        else if (ini.is_value("jump_pref"))
        {
            jump_pref = ini.get_value_int(0);
        }
    }
}

public static partial class Globals
{
    public static bool CreateMissionCreator(MissionCreateInfo info)
    {
        info.mission = new DestroyMissionCreator();
        return true;
    }

    public static void LoadPendingSystem(uint system)
    {
        foreach (uint loaded in ContentModule.Current.loaded_systems)
        {
            if (loaded == system)
            {
                return;
            }
        }

        ContentModule.Current.loaded_systems.Add(system);
        GetSystemInfo(system)!.load(false);
    }

    public static void UnloadPendingSystems()
    {
        while (ContentModule.Current.loaded_systems.Count != 0)
        {
            GetSystemInfo(ContentModule.Current.loaded_systems[0])!.unload();
            ContentModule.Current.loaded_systems.RemoveAt(0);
        }
    }
}

internal static partial class MissionBoard_cpp
{
    internal const float RANDOM_MISSION_TIME = 360.0f;

    internal static void WriteFloat(TextWriter? file, string? name, float value)
    {
        file!.WriteLine($"{name} = {CNumbers.FormatG(value)}");
    }
}
