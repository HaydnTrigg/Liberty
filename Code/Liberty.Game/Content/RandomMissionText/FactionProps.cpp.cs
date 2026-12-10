
namespace Liberty.Game.Content;
using static Liberty.Game.Content.FactionProps_cpp;

public partial class NameRange
{
    public uint get(uint index)
    {
        if (index >= (uint)count)
        {
            return 0;
        }

        StdVector<StdPair<uint, int>>.Iterator it = ranges.begin();
        uint size = (uint)it.Value.second - it.Value.first + 1;

        while (size <= index)
        {
            ++it;
            index -= size;
            size = (uint)it.Value.second - it.Value.first + 1;
        }

        return it.Value.first + index;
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
        CommReferrable.Construct(this);
        jump_preference = 0;
        legality = 0;
        singular = true;
        mc_costume = 0;
    }

    public bool get_formation(uint id, ref uint formation)
    {
        StdMap<uint, uint>.Iterator it = formations.find(id);
        if (it == formations.end())
        {
            return false;
        }

        formation = it.Value.second;
        return true;
    }

    public bool pick_costume(int gender, ref Costume costume)
    {
        StdVector<uint> matches = new();
        matches.reserve(costumes.size());
        for (uint i = 0; i < (uint)costumes.size(); i++)
        {
            int costume_gender = 0;
            Pub.GF.GetCostumeSkeletonGender(in costumes[(int)i], ref costume_gender);
            if (gender == costume_gender)
            {
                matches.push_back(i);
            }
        }

        if (matches.empty())
        {
            return false;
        }

        costume = costumes[(int)matches[RandomIndex(matches.size())]];
        return true;
    }

    public bool pick_voice(uint flags, ref uint voice)
    {
        StdVector<uint> candidates = voices.Clone();
        while (!candidates.empty())
        {
            StdVector<uint>.Iterator it = RandomElement(ref candidates);
            VoiceInfo? info = FindVoiceInfo(it.Value);
            if (info != null && info.has(flags))
            {
                voice = it.Value;
                return true;
            }

            candidates.erase(it);
        }

        return false;
    }

    public bool pick_gender(ref int gender)
    {
        uint males = 0;
        foreach (uint voice in voices)
        {
            VoiceInfo? info = FindVoiceInfo(voice);
            if (info != null && info.has(1))
            {
                males++;
            }
        }

        if (voices.empty())
        {
            return false;
        }

        gender = (uint)RandomIndex(voices.size()) < males ? 1 : 2;
        return true;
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
                    props.formations.insert(new StdPair<uint, uint>(id, formation));
                }
                else if (ini.is_value("scan_chance"))
                {
                    props.scan.chance = ini.get_value_float(0);
                }
                else if (ini.is_value("npc_ship"))
                {
                    props.npc_ships.push_back(CreateID(ini.get_value_string()));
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

                    props.scan.cargo.insert(cargo);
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
                    props.costumes.push_back(costume);
                }
                else if (ini.is_value("voice"))
                {
                    uint voice = 0;
                    Pub.GetVoiceID(ref voice, ini.get_value_string());
                    props.voices.push_back(voice);
                }
                else if (names.read(ini))
                {
                }
                else if (ini.is_value("jump_preference"))
                {
                    string preference = Text.Fit(ini.get_value_string(0) ?? "", 31);
                    if (preference == "jumpgate")
                    {
                        props.jump_preference = 1;
                    }
                    else
                    {
                        props.jump_preference = preference == "jumphole" ? 2 : 0;
                    }
                }
                else if (ini.is_value("assassinate_target"))
                {
                    props.assassinate_targets.push_back(CreateID(ini.get_value_string(0)));
                }
                else if (ini.is_value("Legality"))
                {
                    if (CRuntime.StrICmp(ini.get_value_string(0), "lawful") == 0)
                    {
                        props.legality = 1;
                    }
                    else if (CRuntime.StrICmp(ini.get_value_string(0), "unlawful") == 0)
                    {
                        props.legality = 2;
                    }
                }
                else if (ini.is_value("nickname_plurality"))
                {
                    if (CRuntime.StrICmp(ini.get_value_string(0), "singular") == 0)
                    {
                        props.singular = true;
                    }
                    else if (CRuntime.StrICmp(ini.get_value_string(0), "plural") == 0)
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
                s_faction_names.insert(new StdPair<uint, FactionNames>(group, names));
                s_faction_props.insert(new StdPair<uint, FactionProps>(group, props));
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
                    props.goods.push_back(good);
                }
            }
        }
    }

    public static FactionProps? FindFactionProps(uint group)
    {
        StdMap<uint, FactionProps>.Iterator it = s_faction_props.find(group);
        return it != s_faction_props.end() ? it.Value.second : null;
    }

    public static FactionNames? FindFactionNames(uint group)
    {
        StdMap<uint, FactionNames>.Iterator it = s_faction_names.find(group);
        return it != s_faction_names.end() ? it.Value.second : null;
    }

    public static void ClearFactionProps()
    {
        s_faction_props.clear();
    }

    public static VectorSet<uint> GetFactionGroups()
    {
        return s_faction_groups;
    }
}

public partial class IdPair
{
    public bool Equal(IdPair other)
    {
        return first == other.first && second == other.second;
    }
}

internal static partial class FactionProps_cpp
{
    internal static StdMap<uint, FactionProps> s_faction_props = new(() => new FactionProps());
    internal static StdMap<uint, FactionNames> s_faction_names = new(() => new FactionNames());
    internal static VectorSet<uint> s_faction_groups = new();
    internal const uint TEXT_LAWFUL = 16500;
    internal const uint TEXT_UNLAWFUL = 16501;
    internal const uint TEXT_LEGALITY = 16502;

    public partial class GroupCollector : Pub.Reputation.Enumerator
    {
        public override bool process(uint group)
        {
            s_faction_groups.insert(group);
            return true;
        }
    }
}
