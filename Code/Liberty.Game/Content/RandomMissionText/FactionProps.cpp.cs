
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System;
using static Liberty.Game.Content.FactionProps_cpp;

public partial class NameRange
{
    public uint get(uint index)
    {
        if (index >= (uint)count)
        {
            return 0;
        }

        int range = 0;
        uint size = (uint)ranges[range].Last - ranges[range].First + 1;

        while (size <= index)
        {
            ++range;
            index -= size;
            size = (uint)ranges[range].Last - ranges[range].First + 1;
        }

        return ranges[range].First + index;
    }

    public bool empty()
    {
        return count == 0;
    }
}

public partial class FactionProps
{
    public FactionProps()
    {
        jump_preference = 0;
        legality = 0;
        singular = true;
        mc_costume = 0;
    }

    public void get_formation(uint id, ref uint formation)
    {
        if (formations.TryGetValue(id, out uint found))
        {
            formation = found;
        }
    }

    public void pick_costume(int gender, ref Costume costume)
    {
        List<uint> matches = new();
        for (uint i = 0; i < (uint)costumes.Count; i++)
        {
            int costume_gender = 0;
            Pub.GF.GetCostumeSkeletonGender(costumes[(int)i], ref costume_gender);
            if (gender == costume_gender)
            {
                matches.Add(i);
            }
        }

        if (matches.Count == 0)
        {
            return;
        }

        costume = costumes[(int)matches[RandomIndex(matches.Count)]];
    }

    public void pick_voice(VoiceFlags flags, ref uint voice)
    {
        List<uint> candidates = new(voices);
        while (candidates.Count != 0)
        {
            int it = RandomElementIndex(candidates);
            VoiceInfo? info = FindVoiceInfo(candidates[it]);
            if (info != null && info.has(flags))
            {
                voice = candidates[it];
                return;
            }

            candidates.RemoveAt(it);
        }
    }

    public void pick_gender(ref int gender)
    {
        uint males = 0;
        foreach (uint voice in voices)
        {
            VoiceInfo? info = FindVoiceInfo(voice);
            if (info != null && info.has(VoiceFlags.Male))
            {
                males++;
            }
        }

        if (voices.Count == 0)
        {
            return;
        }

        gender = (uint)RandomIndex(voices.Count) < males ? 1 : 2;
    }
}

public static partial class Globals
{
    public static void LoadFactionProps(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("FactionProps"))
            {
                continue;
            }

            FactionProps props = new();
            FactionNames names = new();
            uint group = unchecked((uint)-1);

            while (ini.read_value())
            {
                if (ini.is_value("affiliation"))
                {
                    Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string());
                    names.read(ini);
                }
                else if (ini.is_value("scan_announce"))
                {
                    props.scan.announce = ini.get_value_bool(0);
                }
                else if (ini.is_value("formation"))
                {
                    uint id = CreateID(ini.get_value_string(0));
                    uint formation = CreateID(ini.get_value_string(1));
                    props.formations.TryAdd(id, formation);
                }
                else if (ini.is_value("scan_chance"))
                {
                    props.scan.chance = ini.get_value_float(0);
                }
                else if (ini.is_value("npc_ship"))
                {
                    props.npc_ships.Add(CreateID(ini.get_value_string()));
                }
                else if (ini.is_value("scan_for_cargo"))
                {
                    ScanCargo cargo = new();
                    uint good = 0;
                    Pub.GetGoodID(ref good, ini.get_value_string(0));
                    Pub.SpaceObj.GetArchetypeID(good, ref cargo.archetype);

                    int level = ini.get_value_int(1);
                    if (level >= 0 && level <= 2)
                    {
                        cargo.level = level;
                    }

                    props.scan.cargo.AddUnique(cargo);
                }
                else if (((CommReferrable)props).read_comm_ini_data(ini))
                {
                }
                else if (ini.is_value("mc_costume"))
                {
                    Pub.GetCostumeID(ref props.mc_costume, ini.get_value_string(0));
                }
                else if (ini.is_value("space_costume"))
                {
                    Costume costume = new();
                    ReadSpaceCostume(ref costume, ini);
                    props.costumes.Add(costume);
                }
                else if (ini.is_value("voice"))
                {
                    uint voice = 0;
                    Pub.GetVoiceID(ref voice, ini.get_value_string());
                    props.voices.Add(voice);
                }
                else if (names.read(ini))
                {
                }
                else if (ini.is_value("jump_preference"))
                {
                    string preference = ini.get_value_string(0) ?? "";
                    if (preference == "jumpgate")
                    {
                        props.jump_preference = 1;
                    }
                    else
                    {
                        props.jump_preference = preference == "jumphole" ? 2 : 0;
                    }
                }
                else if (ini.is_value("Legality"))
                {
                    if (string.Equals(ini.get_value_string(0), "lawful", StringComparison.OrdinalIgnoreCase))
                    {
                        props.legality = 1;
                    }
                    else if (string.Equals(ini.get_value_string(0), "unlawful", StringComparison.OrdinalIgnoreCase))
                    {
                        props.legality = 2;
                    }
                }
                else if (ini.is_value("nickname_plurality"))
                {
                    if (string.Equals(ini.get_value_string(0), "singular", StringComparison.OrdinalIgnoreCase))
                    {
                        props.singular = true;
                    }
                    else if (string.Equals(ini.get_value_string(0), "plural", StringComparison.OrdinalIgnoreCase))
                    {
                        props.singular = false;
                    }
                }
            }

            if (props.legality == 1 || props.legality == 2)
            {
                uint text = props.legality == 1 ? TEXT_LAWFUL : TEXT_UNLAWFUL;
                names.texts[7] = text;
                names.texts[3] = text;
                names.texts[2] = TEXT_LEGALITY;
                names.texts[4] = text;
            }

            if (group != unchecked((uint)-1))
            {
                ContentModule.Current.s_faction_names.TryAdd(group, names);
                ContentModule.Current.s_faction_props.TryAdd(group, props);
            }
        }

        GroupCollector collector = new();
        Pub.Reputation.EnumerateGroups(collector);
    }

    public static void LoadFactionGoods(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("FactionGood"))
            {
                continue;
            }

            FactionProps? props = null;
            uint group = unchecked((uint)-1);
            while (ini.read_value())
            {
                if (ini.is_value("faction"))
                {
                    Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(0));
                    props = FindFactionProps(group);
                }
                else if (ini.is_value("MarketGood") && props != null)
                {
                    uint good = 0;
                    Pub.GetGoodID(ref good, ini.get_value_string(0));
                    props.goods.Add(good);
                }
            }
        }
    }

    public static FactionProps? FindFactionProps(uint group)
    {
        return ContentModule.Current.s_faction_props.GetValueOrDefault(group);
    }

    public static FactionNames? FindFactionNames(uint group)
    {
        return ContentModule.Current.s_faction_names.GetValueOrDefault(group);
    }

    public static void ClearFactionProps()
    {
        ContentModule.Current.s_faction_props.Clear();
    }

    public static VectorSet<uint> GetFactionGroups()
    {
        return ContentModule.Current.s_faction_groups;
    }
}

public partial class IdPair
{
}

internal static partial class FactionProps_cpp
{
    internal const uint TEXT_LAWFUL = 16500;
    internal const uint TEXT_UNLAWFUL = 16501;
    internal const uint TEXT_LEGALITY = 16502;

    public partial class GroupCollector : Pub.Reputation.Enumerator
    {
        public override bool process(uint group)
        {
            ContentModule.Current.s_faction_groups.AddUnique(group);
            return true;
        }
    }
}

public sealed partial class ContentModule
{
    internal readonly Dictionary<uint, FactionProps> s_faction_props = new();
    internal readonly Dictionary<uint, FactionNames> s_faction_names = new();
    internal readonly VectorSet<uint> s_faction_groups = new();
}
