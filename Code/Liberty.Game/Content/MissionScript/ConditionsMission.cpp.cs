
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.ConditionsMission_cpp;

public partial class Cnd_BaseEnter
{
    public override void read(INI_Reader ini)
    {
        ReadBase(ini, ref @base);
    }

    public override bool test(int @event, object? data)
    {
        return MatchesData(data, @base);
    }
}

public partial class Cnd_BaseExit
{
    public override void read(INI_Reader ini)
    {
        ReadBase(ini, ref @base);
    }

    public override bool test(int @event, object? data)
    {
        return MatchesData(data, @base);
    }
}

public partial class Cnd_LocEnter
{
    public override void read(INI_Reader ini)
    {
        ReadRoom(ini, ref @base, ref location);
    }

    public override bool test(int @event, object? data)
    {
        return IsInRoom(mission, data, @base, location);
    }
}

public partial class Cnd_LocExit
{
    public override void read(INI_Reader ini)
    {
        ReadRoom(ini, ref @base, ref location);
    }

    public override bool test(int @event, object? data)
    {
        return IsInRoom(mission, data, @base, location);
    }
}

public partial class Cnd_CharSelect
{
    public override void read(INI_Reader ini)
    {
        string place = fixture;

        ReadCharacterPlace(ini, ref place, ref @base, ref location);
        fixture = place;
    }

    public override bool test(int @event, object? data)
    {
        if (data != null && FindPlayer(mission.owner_client) != null)
        {
            BaseInfo? info = mission.owner_player.get_base();

            if (info != null && info.@base == @base && location == mission.location)
            {
                RoomInfo? room = info.find_room(mission.location);
                Character? character = null;

                return room != null && room.find_character(fixture, mission.owner_client, ref character) &&
                    character.handle == ((ControllerArgs)data).id;
            }
        }
        return false;
    }
}

public partial class Cnd_RumorHeard
{
    public override void read(INI_Reader ini)
    {
        string place = fixture;
        uint @base = 0;

        ReadCharacterPlace(ini, ref place, ref @base, ref location);
        fixture = place;
    }

    public override bool test(int @event, object? data)
    {
        RumorHeardMessage? rumor = (RumorHeardMessage?)data;

        return data != null && mission.owner_client == rumor.client && location == mission.location &&
            string.Equals(fixture, rumor.fixture, StringComparison.OrdinalIgnoreCase);
    }
}

public partial class Cnd_RTCDone
{
    public override void read(INI_Reader ini)
    {
        rtc = ini.get_value_string(0);
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        foreach (MissionRtc running in mission.rtcs)
        {
            if (running.info != null && (uint)data == running.info.rtc &&
                string.Equals(running.file, rtc, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}

public partial class Cnd_MsnResponse
{
    public override void read(INI_Reader ini)
    {
        if (string.Equals(ini.get_value_string(0), "accept", StringComparison.OrdinalIgnoreCase))
        {
            accept = true;
        }
        else if (string.Equals(ini.get_value_string(0), "reject", StringComparison.OrdinalIgnoreCase))
        {
            accept = false;
        }
    }

    public override bool test(int @event, object? data)
    {
        MissionResponseMessage? args = (MissionResponseMessage?)data;

        return args != null && args.accepted == accept;
    }
}

public partial class Cnd_PopUpDialog
{
    public override void read(INI_Reader ini)
    {
        string name = CutText(ini.get_value_string(0), MaxLongNameLength);

        if (string.Equals(name, "YES", StringComparison.OrdinalIgnoreCase))
        {
            button = 1;
        }
        else if (string.Equals(name, "NO", StringComparison.OrdinalIgnoreCase))
        {
            button = 2;
        }
        else if (string.Equals(name, "LATER", StringComparison.OrdinalIgnoreCase))
        {
            button = 4;
        }
        else if (string.Equals(name, "CLOSE", StringComparison.OrdinalIgnoreCase))
        {
            button = 8;
        }
    }

    public override bool test(int @event, object? data)
    {
        return data != null && (((PopUpDialogMessage)data).button & (uint)button) != 0;
    }
}

public partial class Cnd_HasMsn
{
    public override void read(INI_Reader ini)
    {
        string name = CutText(ini.get_value_string(0), MaxLongNameLength);

        if (name == "yes")
        {
            has = true;
        }
        else if (name == "no")
        {
            has = false;
        }
    }

    public override bool test(int @event, object? data)
    {
        if (FindPlayer(mission.owner_client) != null)
        {
            if (IsNullID(mission.owner_player.get_mission()))
            {
                return !has;
            }
            return has;
        }
        return false;
    }
}

public partial class Cnd_InSpace
{
    public override void read(INI_Reader ini)
    {
        in_space = ini.get_value_bool(0);
    }

    public override bool test(int @event, object? data)
    {
        return FindPlayer(mission.owner_client) != null && (mission.owner_player.ship != null) == in_space;
    }
}

public partial class Cnd_Timer
{
    public Cnd_Timer(MissionBase? mission) : base(mission)
    {
        run_on_base = true;
    }

    public override void read(INI_Reader ini)
    {
        time = ini.get_value_float(0);

        if (!ini.is_value_empty(1))
        {
            float max = ini.get_value_float(1);
            float min = time;

            time = RandomBetween(min, max);
        }

        if (!ini.is_value_empty(2))
        {
            if (string.Equals(ini.get_value_string(2), "RUN_ON_BASE", StringComparison.OrdinalIgnoreCase))
            {
                run_on_base = true;
            }
            else if (string.Equals(ini.get_value_string(2), "RUN_IN_SPACE_ONLY", StringComparison.OrdinalIgnoreCase))
            {
                run_on_base = false;
            }
        }
    }

    public override void activate()
    {
        elapsed = 0.0f;
    }

    public override bool test(int @event, object? data)
    {
        if (FindPlayer(mission.owner_client) != null && (mission.owner_player.ship != null || run_on_base))
        {
            if (data != null)
            {
                elapsed += (float)data;
            }
            return elapsed >= time;
        }
        return false;
    }

    public override void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_Timer = {elapsed:F6}"));
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_Timer"))
            {
                elapsed = ini.get_value_float(0);
            }
        }
    }
}

public partial class Cnd_True
{
    public Cnd_True(MissionBase? mission) : base(mission)
    {
    }

    public override bool test(int @event, object? data)
    {
        return true;
    }
}

public partial class Cnd_WatchTrigger
{
    public Cnd_WatchTrigger(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        watched.id = CreateID(ini.get_value_string(0));
        state.id = CreateID(ini.get_value_string(1));
    }

    public override bool test(int @event, object? data)
    {
        if (!mission.triggers.TryGetValue(watched.id, out MissionTrigger? trigger))
        {
            return false;
        }

        int current = trigger.state;

        return (state.id == ID_ACTIVE && current == MissionTrigger.ACTIVE) ||
            (state.id == ID_INACTIVE && current == MissionTrigger.INACTIVE) ||
            (state.id == ID_COMPLETE && current == MissionTrigger.COMPLETE) ||
            (state.id == ID_ON && current == MissionTrigger.ACTIVE) ||
            (state.id == ID_OFF && (current == MissionTrigger.INACTIVE || current == MissionTrigger.COMPLETE));
    }
}

public partial class Cnd_WatchVibe
{
    public Cnd_WatchVibe(MissionBase? mission) : base(mission)
    {
        compare = 0;
        @object = "";
        other_object = "";
        object_id = 0;
        other_object_id = 0;
        value = 0.0f;
    }

    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        other_object = ini.get_value_string(1);

        if (IsNumber(ini.get_value_string(2)))
        {
            value = ini.get_value_float(2);
        }
        else
        {
            value = mission.get_rep_value(CutText(ini.get_indexed_value(2), MaxLongNameLength));
        }

        if (!ini.is_value_empty(3))
        {
            if (string.Equals(ini.get_value_string(3), "lt", StringComparison.OrdinalIgnoreCase))
            {
                compare = 0;
            }
            else if (string.Equals(ini.get_value_string(3), "gt", StringComparison.OrdinalIgnoreCase))
            {
                compare = 1;
            }
            else if (string.Equals(ini.get_value_string(3), "eq", StringComparison.OrdinalIgnoreCase))
            {
                compare = 2;
            }
        }
    }

    public override void activate()
    {
        object_id = mission.find_object_id(@object);
        other_object_id = mission.find_object_id(other_object);
    }

    public override bool test(int @event, object? data)
    {
        if (IsNullID(object_id))
        {
            object_id = mission.find_object_id(@object);
        }
        if (IsNullID(other_object_id))
        {
            other_object_id = mission.find_object_id(other_object);
        }

        if (IsNullID(object_id) || IsNullID(other_object_id))
        {
            return false;
        }

        int rep = 0;
        int other_rep = 0;
        float attitude = 0.0f;

        Pub.SpaceObj.GetRep(object_id, ref rep);
        Pub.SpaceObj.GetRep(other_object_id, ref other_rep);
        Pub.Reputation.GetAttitude(rep, other_rep, ref attitude);

        switch (compare)
        {
            case 0:
                return attitude <= value;

            case 1:
                return attitude >= value;

            case 2:
                return attitude == value;
        }
        return false;
    }
}

internal static partial class ConditionsMission_cpp
{
    internal static void ReadBase(INI_Reader ini, ref uint @base)
    {
        string name = CutText(ini.get_value_string(0), MaxShortNameLength);

        if (name != "ANY")
        {
            Pub.GetBaseID(ref @base, name);
        }
    }

    internal static bool MatchesData(object? data, uint id)
    {
        return data != null && (IsNullID(id) || ((ControllerArgs)data).id == id);
    }

    internal static void ReadCharacterPlace(INI_Reader ini, ref string fixture, ref uint @base, ref uint location)
    {
        fixture = CutText(ini.get_value_string(0), MaxShortNameLength);
        Pub.GetBaseID(ref @base, ini.get_value_string(2));
        location = Pub.GF.FindLocation(@base, ini.get_value_string(1));
    }

    internal static void ReadRoom(INI_Reader ini, ref uint @base, ref uint location)
    {
        Pub.GetBaseID(ref @base, ini.get_value_string(1));
        location = Pub.GF.FindLocation(@base, ini.get_value_string(0));
    }

    internal static bool IsInRoom(MissionBase? mission, object? data, uint @base, uint location)
    {
        if (data != null && FindPlayer(mission.owner_client) != null)
        {
            BaseInfo? info = mission.owner_player.get_base();

            return info != null && info.@base == @base && location == ((ControllerArgs)data).id;
        }
        return false;
    }

    internal static readonly uint ID_ACTIVE = CreateID("ACTIVE");
    internal static readonly uint ID_INACTIVE = CreateID("INACTIVE");
    internal static readonly uint ID_COMPLETE = CreateID("COMPLETE");
    internal static readonly uint ID_ON = CreateID("ON");
    internal static readonly uint ID_OFF = CreateID("OFF");
}
