using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content;

public static class VoiceProperties
{
    public static void Load(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("mVoiceProp"))
            {
                continue;
            }

            VoiceInfo? info = null;
            VoiceInfo added = new();
            bool hasEntry = false;
            while (ini.ReadValue())
            {
                if (ini.IsValue("voice"))
                {
                    uint voice = 0;
                    GameApi.GetVoiceId(ref voice, ini.GetValueString());
                    info = FindVoice(voice);
                    if (info == null)
                    {
                        added = new VoiceInfo();
                        info = added;
                    }
                    else
                    {
                        hasEntry = true;
                    }
                    info.Voice = voice;
                }
                else if (info == null)
                {
                    continue;
                }
                else if (ini.IsValue("gender"))
                {
                    string? gender = ini.GetValueString();
                    if (string.Equals(gender, "male", StringComparison.OrdinalIgnoreCase))
                    {
                        info.Flags |= VoiceFlags.Male;
                    }
                    else if (string.Equals(gender, "female", StringComparison.OrdinalIgnoreCase))
                    {
                        info.Flags |= VoiceFlags.Female;
                    }
                }
                else if (ini.IsValue("supports_roles"))
                {
                    for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        string? role = ini.GetValueString(valueIndex);
                        foreach (VoiceRole entry in s_roles)
                        {
                            if (string.CompareOrdinal(role, entry.Name) == 0)
                            {
                                info.Flags |= entry.Flags;
                                break;
                            }
                        }
                    }
                }
                else if (ini.IsValue("permutation_count"))
                {
                    uint line = GameApi.GetNicknameId(ini.GetValueString(0));
                    uint count = (uint)ini.GetValueInt(1);
                    info.Lines.TryAdd(line, count);
                }
            }

            if (info != null && !hasEntry)
            {
                ContentModule.Current._voices.Add(info);
            }
        }
    }

    public static VoiceInfo? FindVoice(uint voice)
    {
        foreach (VoiceInfo info in ContentModule.Current._voices)
        {
            if (info.Voice == voice)
            {
                return info;
            }
        }
        return null;
    }

    public static List<VoiceInfo> Census()
    {
        return ContentModule.Current._voices;
    }

    public sealed class VoiceRole
    {
        public string? Name { get; init; }
        public VoiceFlags Flags { get; init; }
    }

    private static readonly ImmutableArray<VoiceRole> s_roles =
    [
        new() { Name = "combat_lev_1", Flags = VoiceFlags.CombatLevel1 },
        new() { Name = "combat_lev_2", Flags = VoiceFlags.CombatLevel2 },
        new() { Name = "combat_lev_3", Flags = VoiceFlags.CombatLevel3 },
        new() { Name = "scan", Flags = VoiceFlags.Scan },
        new() { Name = "hail_hailee", Flags = VoiceFlags.HailHailee },
        new() { Name = "hail_dock", Flags = VoiceFlags.HailDock },
        new() { Name = "dockrequest_dock", Flags = VoiceFlags.DockRequestDock },
        new() { Name = "dockrequest_docker", Flags = VoiceFlags.DockRequestDocker },
        new() { Name = "behavior", Flags = VoiceFlags.Behavior },
        new() { Name = "misc_chatter", Flags = VoiceFlags.MiscChatter },
        new() { Name = "fidget", Flags = VoiceFlags.Fidget },
        new() { Name = "combat_dock", Flags = VoiceFlags.CombatDock },
        new() { Name = "random_mission_ship", Flags = VoiceFlags.RandomMissionShip },
        new() { Name = "mission_commission", Flags = VoiceFlags.MissionCommission },
    ];
}
