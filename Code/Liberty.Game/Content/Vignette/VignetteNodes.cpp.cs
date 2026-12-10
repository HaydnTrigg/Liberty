
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VignetteNodes_cpp;

public partial struct VignetteRange
{
    public readonly bool overlaps(in VignetteRange other)
    {
        return contains(other.low) || contains(other.high) || other.contains(low);
    }

    public void read(INI_Reader ini)
    {
        low = ini.get_value_float(0);
        high = ini.get_value_float(1);
    }
}

public partial class VignetteRangeList
{
    public void add(in VignetteRange range)
    {
        if (Std.find(ranges.begin(), ranges.end(), range) == ranges.end())
        {
            ranges.push_back(range);
        }
    }

    public void shift(in VignetteRange range)
    {
        if (ranges.empty())
        {
            add(in range);
            return;
        }

        foreach (ref VignetteRange it in ranges)
        {
            it.AddAssign(in range);
        }
    }
}

public partial class VignetteCommLine
{
    public void read(INI_Reader ini)
    {
        FindNamedValue(g_comm_events, 17, ini.get_value_string(0), ref @event);
        FindNamedValue(g_comm_receivers, 12, ini.get_value_string(1), ref receiver);
        unknown08 = ini.get_value_float(2);
        min_delay = ini.get_value_float(3);
        max_delay = ini.get_value_float(4);

        if ((@event == COMM_GLOBAL_SUCCESS || @event == COMM_GLOBAL_FAIL_COMBAT_RANGE ||
            @event == COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT || @event == COMM_GLOBAL_FAIL_OTHER) && max_delay > 5.0f)
        {
            max_delay = 5.0f;
            min_delay = 5.0f < min_delay ? 5.0f : min_delay;
        }

        uint i = 5;
        while (!ini.is_value_empty(i))
        {
            lines.push_back(new SceneString(COMM_BASE));
            SceneString line = lines.back();
            FindNamedValue(g_comm_receivers, 12, ini.get_value_string(i++), ref line.id);
            line.text = Text.Fit(ini.get_value_string(i++), 64 - 1);
        }
    }
}

public partial class VignetteOfferText
{
    public void read(INI_Reader ini)
    {
        string? mode = ini.get_value_string(0);
        if (CRuntime.StrICmp(mode, "append") == 0)
        {
            append_mode = true;
        }
        else if (CRuntime.StrICmp(mode, "replace") == 0)
        {
            append_mode = false;
        }

        bool new_line = true;
        VignetteOfferLine? line = null;
        uint i = 1;
        while (!ini.is_value_empty(i))
        {
            if (new_line)
            {
                new_line = false;
                lines.push_back(new VignetteOfferLine());
                line = lines.back();
            }

            string? value = ini.get_value_string(i);
            if (CRuntime.LegacyAtoi(value!) != 0)
            {
                line!.strid = (uint)ini.get_value_int(i++);

                int param = 0;
                while (!ini.is_value_empty(i) && FindNamedValue(g_text_params, 15, ini.get_value_string(i), ref param))
                {
                    line.@params.push_back(param);
                    i++;
                }
                new_line = true;
            }
            else
            {
                if (CRuntime.StrICmp(value, "singular") == 0)
                {
                    line!.number = 1;
                }
                else if (CRuntime.StrICmp(value, "plural") == 0)
                {
                    line!.number = 2;
                }
                i++;
            }
        }
    }

    public bool is_empty()
    {
        return lines.empty();
    }

    public void append(bool offer_singular, bool hostile_singular, FmtStr text, IEncounterTextParams @params)
    {
        foreach (VignetteOfferLine line in lines)
        {
            bool fits = false;
            switch (line.number)
            {
                case 1:
                    fits = (line.has_param(1) && offer_singular) || (line.has_param(2) && hostile_singular);
                    break;
                case 2:
                    fits = (line.has_param(1) && !offer_singular) || (line.has_param(2) && !hostile_singular);
                    break;
                case 3:
                    fits = true;
                    break;
            }
            if (!fits)
            {
                continue;
            }

            FmtStr part = new();
            part.begin_mad_lib(line.strid);
            foreach (int param in line.@params)
            {
                @params.append_param(param, part);
            }
            part.end_mad_lib();
            text.append_fmt_str(part);
        }
    }
}

public partial class VignetteObjectiveTexts
{
    public void read(INI_Reader ini, uint first)
    {
        int type = 0;
        FindNamedValue(OBJECTIVE_NAMES, (uint)OBJECTIVE_NAMES.Length, ini.get_value_string(first++), ref type);

        EncounterText text = this[type];
        text.@params.clear();
        text.read(ini, first);
    }
}

public partial class VignetteNodeData
{
    public bool read_value(INI_Reader ini)
    {
        if (ini.is_value("weight"))
        {
            weight = ini.get_value_float(0);
        }
        else if (ini.is_value("offer_text"))
        {
            offer_texts.push_back(new VignetteOfferText());
            offer_texts.back().read(ini);
        }
        else if (ini.is_value("objective_text"))
        {
            objective_texts.read(ini, 0);
        }
        else if (ini.is_value("failure_text"))
        {
            failure_text.read(ini, 0);
        }
        else if (ini.is_value("reward_text"))
        {
            reward_text.read(ini, 0);
        }
        else if (ini.is_value("difficulty"))
        {
            difficulty.read(ini);
        }
        else if (ini.is_value("offer_group"))
        {
            ReadVignetteGroups(ini, offer_groups);
        }
        else if (ini.is_value("hostile_group"))
        {
            ReadVignetteGroups(ini, hostile_groups);
        }
        else if (ini.is_value("comm_sequence"))
        {
            comm_sequence.push_back(new VignetteCommLine());
            comm_sequence.back().read(ini);
        }
        else if (ini.is_value("allowable_zone_types"))
        {
            zone_types = 0;
            for (uint i = 0; !ini.is_value_empty(i); i++)
            {
                string? type = ini.get_value_string(i);
                if (CRuntime.StrICmp(type, "open") == 0)
                {
                    zone_types |= 1;
                }
                else if (CRuntime.StrICmp(type, "field") == 0)
                {
                    zone_types |= 2;
                }
                else if (CRuntime.StrICmp(type, "exclusion") == 0)
                {
                    zone_types |= 4;
                }
            }
        }
        else
        {
            return false;
        }
        return true;
    }
}

public partial class VignetteNode
{
    public bool read_value(INI_Reader ini)
    {
        if (ini.is_value("node_id"))
        {
            id = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("child_node"))
        {
            children.push_back((uint)ini.get_value_int(0));
        }
        else if (ini.is_value("implemented"))
        {
            implemented = ini.get_value_bool(0);
        }
        else if (ini.is_value("nickname") || ini.is_value("documentation"))
        {
            nickname = ini.get_value_string();
        }
        else
        {
            return false;
        }
        return true;
    }

    public void read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!read_value(ini))
            {
                data.read_value(ini);
            }
        }

        if (data.weight == 0.0f)
        {
            data.weight = 1.0f;
        }
    }
}

public partial class VignetteTreePath
{
    public virtual void save(CFile? file)
    {
        CFile.fputs("tree_path = ", file!);
        for (StdVector<bool>.Iterator it = begin(); it != end(); ++it)
        {
            CFile.fputc(it.Value ? 'T' : 'F', file!);
        }
        CFile.fputc('\n', file!);
    }

    public virtual void read_value(INI_Reader ini)
    {
        if (!ini.is_value("tree_path"))
        {
            return;
        }

        clear();

        string path = Text.Fit(ini.get_value_string(0), 1024 - 1);
        for (uint i = 0; i < (uint)path.Length; i++)
        {
            push_back(CRuntime.CharAt(path, (int)i) == 'T');
        }
    }
}

internal static partial class VignetteNodes_cpp
{
    public partial class RepGroups : Pub.Reputation.Enumerator
    {
        public override bool process(uint group)
        {
            groups.insert(group);
            return true;
        }

        public VectorSet<uint> groups = new();
    }

    internal static RepGroups GetAllRepGroups_all;

    internal static bool GetAllRepGroups_enumerated = false;

    internal static VectorSet<uint> GetAllRepGroups()
    {
        GetAllRepGroups_all ??= new RepGroups();
        if (!GetAllRepGroups_enumerated)
        {
            Pub.Reputation.EnumerateGroups(GetAllRepGroups_all);
            GetAllRepGroups_enumerated = true;
        }
        return GetAllRepGroups_all.groups;
    }

    internal static void ReadVignetteGroups(INI_Reader ini, VectorSet<uint> groups)
    {
        if (CRuntime.StrICmp(ini.get_value_string(0), "all") == 0)
        {
            groups.CopyFrom(GetAllRepGroups());
            return;
        }

        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            uint group = 0;
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
            groups.insert(group);
        }
    }

    internal static readonly NamedValue[] OBJECTIVE_NAMES =
    [
        new NamedValue { name = "guide_to_main_battle", value = OBJECTIVE_GUIDE_TO_MAIN_BATTLE },
        new NamedValue { name = "guide_to_pre_battle", value = OBJECTIVE_GUIDE_TO_PRE_BATTLE },
        new NamedValue { name = "guide_to_main_from_pre", value = OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE },
        new NamedValue { name = "kill_big_solar", value = OBJECTIVE_KILL_BIG_SOLAR },
        new NamedValue { name = "kill_other_solars", value = OBJECTIVE_KILL_OTHER_SOLARS },
        new NamedValue { name = "pb_kill_ships", value = OBJECTIVE_PB_KILL_SHIPS },
        new NamedValue { name = "pb_kill_big_ships", value = OBJECTIVE_PB_KILL_BIG_SHIPS },
        new NamedValue { name = "pb_dont_kill_ships", value = OBJECTIVE_PB_DONT_KILL_SHIPS },
        new NamedValue { name = "mb_kill_ships", value = OBJECTIVE_MB_KILL_SHIPS },
        new NamedValue { name = "mb_kill_big_ships", value = OBJECTIVE_MB_KILL_BIG_SHIPS },
        new NamedValue { name = "mb_dont_kill_ships", value = OBJECTIVE_MB_DONT_KILL_SHIPS },
        new NamedValue { name = "return_to_battle", value = OBJECTIVE_RETURN_TO_BATTLE },
        new NamedValue { name = "destroy_loot", value = OBJECTIVE_DESTROY_LOOT },
        new NamedValue { name = "tractor_loot", value = OBJECTIVE_TRACTOR_LOOT },
        new NamedValue { name = "return_loot", value = OBJECTIVE_RETURN_LOOT },
        new NamedValue { name = "jettison_loot", value = OBJECTIVE_JETTISON_LOOT },
    ];
}
