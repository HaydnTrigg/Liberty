
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.VoiceProperties_cpp;

public partial class VoiceInfo
{
    public int get_line_count(uint line)
    {
        return lines.TryGetValue(line, out uint count) ? (int)count : 0;
    }

    public bool has(VoiceFlags flags)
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
                    if (string.Equals(gender, "male", StringComparison.OrdinalIgnoreCase))
                    {
                        info.flags |= VoiceFlags.Male;
                    }
                    else if (string.Equals(gender, "female", StringComparison.OrdinalIgnoreCase))
                    {
                        info.flags |= VoiceFlags.Female;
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
                    info.lines.TryAdd(line, count);
                }
            }

            if (info != null && !found)
            {
                ContentModule.Current.voices.Add(info);
            }
        }
    }

    public static VoiceInfo? FindVoiceInfo(uint voice)
    {
        foreach (VoiceInfo info in ContentModule.Current.voices)
        {
            if (info.voice == voice)
            {
                return info;
            }
        }
        return null;
    }

    public static List<VoiceInfo> CensusVoices()
    {
        return ContentModule.Current.voices;
    }
}

internal static partial class VoiceProperties_cpp
{
    public sealed partial class VoiceRole
    {
        public string? name { get; init; }
        public VoiceFlags flags { get; init; }
    }

    internal static readonly ImmutableArray<VoiceRole> ROLES =
    [
        new() { name = "combat_lev_1", flags = VoiceFlags.CombatLevel1 },
        new() { name = "combat_lev_2", flags = VoiceFlags.CombatLevel2 },
        new() { name = "combat_lev_3", flags = VoiceFlags.CombatLevel3 },
        new() { name = "scan", flags = VoiceFlags.Scan },
        new() { name = "hail_hailee", flags = VoiceFlags.HailHailee },
        new() { name = "hail_dock", flags = VoiceFlags.HailDock },
        new() { name = "dockrequest_dock", flags = VoiceFlags.DockRequestDock },
        new() { name = "dockrequest_docker", flags = VoiceFlags.DockRequestDocker },
        new() { name = "behavior", flags = VoiceFlags.Behavior },
        new() { name = "misc_chatter", flags = VoiceFlags.MiscChatter },
        new() { name = "fidget", flags = VoiceFlags.Fidget },
        new() { name = "combat_dock", flags = VoiceFlags.CombatDock },
        new() { name = "random_mission_ship", flags = VoiceFlags.RandomMissionShip },
        new() { name = "mission_commission", flags = VoiceFlags.MissionCommission },
    ];
}

public sealed partial class ContentModule
{
    internal readonly List<VoiceInfo> voices = new();
}
