
namespace Liberty.Game.Content;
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
        offer_ids = 0;
        reward = 0;
        rep_reward = 0.0f;
        rep_hit = 0.0f;
        time_limit = RANDOM_MISSION_TIME;
        difficulty = NO_DIFFICULTY;
        jump_pref = 0;
    }

    public virtual void save(CFile? file)
    {
        CFile.fprintf(file!, "offer_group = %d\n", offer_group);
        CFile.fprintf(file!, "offer_base = %u\n", offer_base);
        CFile.fprintf(file!, "offer_ids = %d\n", offer_ids);
        CFile.fprintf(file!, "reward = %d\n", reward);
        WriteFloat(file, "rep_reward", rep_reward);
        WriteFloat(file, "rep_hit", rep_hit);
        WriteFloat(file, "difficulty", difficulty);
        CFile.fprintf(file!, "jump_pref = %d\n", jump_pref);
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
        else if (ini.is_value("offer_ids"))
        {
            offer_ids = ini.get_value_int(0);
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
    public static bool CreateMissionCreator(string? type, MissionCreateInfo info)
    {
        info.mission = new DestroyMissionCreator();
        return true;
    }

    public static void LoadPendingSystem(uint system)
    {
        foreach (uint loaded in RandomMission.loaded_systems)
        {
            if (loaded == system)
            {
                return;
            }
        }

        RandomMission.loaded_systems.push_back(system);
        GetSystemInfo(system)!.load(false);
    }

    public static void UnloadPendingSystems()
    {
        StdList<uint>.Iterator it = RandomMission.loaded_systems.begin();
        while (it != RandomMission.loaded_systems.end())
        {
            GetSystemInfo(it.Value)!.unload();
            it = RandomMission.loaded_systems.erase(it);
        }
    }
}

internal static partial class MissionBoard_cpp
{
    internal const float RANDOM_MISSION_TIME = 360.0f;

    internal static void WriteFloat(CFile? file, string? name, float value)
    {
        CFile.fprintf(file!, "%s = %s\n", name, CRuntime.LegacyFormatG(value));
    }
}
