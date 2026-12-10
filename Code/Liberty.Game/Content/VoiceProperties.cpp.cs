
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VoiceProperties_cpp;

public partial class VoiceInfo
{
    public int get_line_count(uint line)
    {
        StdMap<uint, uint>.Iterator it = lines.find(line);
        if (it != lines.end())
        {
            return (int)it.Value.second;
        }
        return 0;
    }

    public bool has(uint flags)
    {
        return (this.flags & flags) == flags;
    }
}

public static partial class Globals
{
    public static void LoadVoiceProperties(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("mVoiceProp"))
            {
                continue;
            }

            VoiceInfo? info = null;
            VoiceInfo added = new();
            bool found = false;
            while (ini.read_value())
            {
                if (ini.is_value("voice"))
                {
                    uint voice = 0;
                    Pub.GetVoiceID(ref voice, ini.get_value_string());
                    info = FindVoiceInfo(voice);
                    if (info == null)
                    {
                        added = new VoiceInfo();
                        info = added;
                    }
                    else
                    {
                        found = true;
                    }
                    info.voice = voice;
                }
                else if (info == null)
                {
                    continue;
                }
                else if (ini.is_value("gender"))
                {
                    string? gender = ini.get_value_string();
                    if (CRuntime.StrICmp(gender, "male") == 0)
                    {
                        info.flags |= VOICE_MALE;
                    }
                    else if (CRuntime.StrICmp(gender, "female") == 0)
                    {
                        info.flags |= VOICE_FEMALE;
                    }
                }
                else if (ini.is_value("supports_roles"))
                {
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        string? role = ini.get_value_string(i);
                        foreach (VoiceRole entry in ROLES)
                        {
                            if (string.CompareOrdinal(role, entry.name) == 0)
                            {
                                info.flags |= entry.flags;
                                break;
                            }
                        }
                    }
                }
                else if (ini.is_value("permutation_count"))
                {
                    uint line = Pub.GetNicknameId(ini.get_value_string(0));
                    uint count = (uint)ini.get_value_int(1);
                    info.lines.insert(new StdPair<uint, uint>(line, count));
                }
            }

            if (info != null && !found)
            {
                voices.push_back(info);
            }
        }
    }

    public static VoiceInfo? FindVoiceInfo(uint voice)
    {
        foreach (VoiceInfo info in voices)
        {
            if (info.voice == voice)
            {
                return info;
            }
        }
        return null;
    }

    public static StdVector<VoiceInfo> CensusVoices()
    {
        return voices;
    }
}

internal static partial class VoiceProperties_cpp
{
    internal static StdVector<VoiceInfo> voices = new(() => new VoiceInfo());

    public partial class VoiceRole
    {
        public string? name;
        public uint flags;
    }

    internal static readonly VoiceRole[] ROLES =
    [
        new() { name = "combat_lev_1", flags = VOICE_COMBAT_LEV_1 },
        new() { name = "combat_lev_2", flags = VOICE_COMBAT_LEV_2 },
        new() { name = "combat_lev_3", flags = VOICE_COMBAT_LEV_3 },
        new() { name = "scan", flags = VOICE_SCAN },
        new() { name = "hail_hailee", flags = VOICE_HAIL_HAILEE },
        new() { name = "hail_dock", flags = VOICE_HAIL_DOCK },
        new() { name = "dockrequest_dock", flags = VOICE_DOCKREQUEST_DOCK },
        new() { name = "dockrequest_docker", flags = VOICE_DOCKREQUEST_DOCKER },
        new() { name = "behavior", flags = VOICE_BEHAVIOR },
        new() { name = "misc_chatter", flags = VOICE_MISC_CHATTER },
        new() { name = "fidget", flags = VOICE_FIDGET },
        new() { name = "combat_dock", flags = VOICE_COMBAT_DOCK },
        new() { name = "random_mission_ship", flags = VOICE_RANDOM_MISSION_SHIP },
        new() { name = "mission_commission", flags = VOICE_MISSION_COMMISSION },
    ];
}
