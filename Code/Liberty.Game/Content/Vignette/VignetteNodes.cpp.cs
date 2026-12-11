
namespace Liberty.Game.Content;
using Liberty.Files.Ini;
using System;
using System.Runtime.InteropServices;
using System.Collections.Immutable;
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
        foreach (VignetteRange existing in ranges)
        {
            if (existing == range)
            {
                return;
            }
        }
        ranges.Add(range);
    }

    public void shift(in VignetteRange range)
    {
        if (ranges.Count == 0)
        {
            add(in range);
            return;
        }

        foreach (ref VignetteRange it in CollectionsMarshal.AsSpan(ranges))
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
            SceneString line = new(COMM_BASE);
            lines.Add(line);
            FindNamedValue(g_comm_receivers, 12, ini.get_value_string(i++), ref line.id);
            line.text = ini.get_value_string(i++)!;
        }
    }
}

public partial class VignetteOfferText
{
    public void read(INI_Reader ini)
    {
        string? mode = ini.get_value_string(0);
        if (string.Equals(mode, "append", StringComparison.OrdinalIgnoreCase))
        {
            append_mode = true;
        }
        else if (string.Equals(mode, "replace", StringComparison.OrdinalIgnoreCase))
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
                line = new VignetteOfferLine();
                lines.Add(line);
            }

            string? value = ini.get_value_string(i);
            if (LeadingNumber.WrappingInteger(value) != 0)
            {
                line!.strid = (uint)ini.get_value_int(i++);

                int param = 0;
                while (!ini.is_value_empty(i) && FindNamedValue(g_text_params, 15, ini.get_value_string(i), ref param))
                {
                    line.@params.Add(param);
                    i++;
                }
                new_line = true;
            }
            else
            {
                if (string.Equals(value, "singular", StringComparison.OrdinalIgnoreCase))
                {
                    line!.number = 1;
                }
                else if (string.Equals(value, "plural", StringComparison.OrdinalIgnoreCase))
                {
                    line!.number = 2;
                }
                i++;
            }
        }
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

        EncounterText text = at(type);
        text.@params.Clear();
        text.read(ini, first);
    }
}

public partial class VignetteNodeData
{
    public void read_value(INI_Reader ini)
    {
        if (ini.is_value("weight"))
        {
            weight = ini.get_value_float(0);
        }
        else if (ini.is_value("offer_text"))
        {
            VignetteOfferText text = new();
            offer_texts.Add(text);
            text.read(ini);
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
            VignetteCommLine line = new();
            comm_sequence.Add(line);
            line.read(ini);
        }
        else if (ini.is_value("allowable_zone_types"))
        {
            zone_types = 0;
            for (uint i = 0; !ini.is_value_empty(i); i++)
            {
                string? type = ini.get_value_string(i);
                if (string.Equals(type, "open", StringComparison.OrdinalIgnoreCase))
                {
                    zone_types |= 1;
                }
                else if (string.Equals(type, "field", StringComparison.OrdinalIgnoreCase))
                {
                    zone_types |= 2;
                }
                else if (string.Equals(type, "exclusion", StringComparison.OrdinalIgnoreCase))
                {
                    zone_types |= 4;
                }
            }
        }
        else
        {
            return;
        }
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
            children.Add((uint)ini.get_value_int(0));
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
}

internal static partial class VignetteNodes_cpp
{
    public partial class RepGroups : Pub.Reputation.Enumerator
    {
        public override bool process(uint group)
        {
            groups.AddUnique(group);
            return true;
        }

        public VectorSet<uint> groups = new();
    }

    internal static VectorSet<uint> GetAllRepGroups()
    {
        ContentModule module = ContentModule.Current;
        if (!module.GetAllRepGroups_enumerated)
        {
            Pub.Reputation.EnumerateGroups(module.GetAllRepGroups_all);
            module.GetAllRepGroups_enumerated = true;
        }
        return module.GetAllRepGroups_all.groups;
    }

    internal static void ReadVignetteGroups(INI_Reader ini, VectorSet<uint> groups)
    {
        if (string.Equals(ini.get_value_string(0), "all", StringComparison.OrdinalIgnoreCase))
        {
            groups.Clear();
            groups.AddRange(GetAllRepGroups());
            return;
        }

        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            uint group = 0;
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
            groups.AddUnique(group);
        }
    }

    internal static readonly ImmutableArray<NamedValue> OBJECTIVE_NAMES =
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

public sealed partial class ContentModule
{
    internal readonly RepGroups GetAllRepGroups_all = new();
    internal bool GetAllRepGroups_enumerated = false;
}
