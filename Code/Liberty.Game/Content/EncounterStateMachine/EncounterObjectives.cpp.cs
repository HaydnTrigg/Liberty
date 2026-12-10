
namespace Liberty.Game.Content;
using static Liberty.Game.Content.EncounterObjectives_cpp;

public partial class EncounterText
{
    public virtual void read(INI_Reader ini, uint first)
    {
        strid = (uint)ini.get_value_int(first++);

        int param = 0;
        while (!ini.is_value_empty(first))
        {
            FindNamedValue(g_text_params, 15, ini.get_value_string(first++), ref param);
            @params.push_back(param);
        }
    }

    public virtual FmtStr? get_text(IEncounterTextParams? @params)
    {
        return get_text_Own(@params);
    }

    protected FmtStr? get_text_Own(IEncounterTextParams? @params)
    {
        if (text.strid == 0)
        {
            text.begin_mad_lib(strid);
            foreach (int param in this.@params)
            {
                @params!.append_param(param, text);
            }
            text.end_mad_lib();
        }
        return text;
    }

    public virtual bool is_empty()
    {
        return strid == 0;
    }
}

public partial class EncounterObjectiveBase
{
    public virtual EncounterObjectiveBase? clone()
    {
        return Clone();
    }

    public virtual MissionObjective? create(RandomMission? mission, EncounterGroup? group)
    {
        MissionObjective? objective = null;
        CreateObjective(7, mission, ref objective);
        objective!.set_type(objective_state);

        TextObjective text = (TextObjective)objective;
        text.text.CopyFrom(get_text(group)!);
        text.hidden = false;
        return text;
    }
}

public partial class EncounterObjective
{
    public EncounterObjective(EncounterText text)
    {
        strid = text.strid;
        @params.CopyFrom(text.@params);
    }

    public override EncounterObjectiveBase? clone()
    {
        return Clone();
    }

    public override bool get_system(ref uint system)
    {
        system = marker.system;
        return true;
    }

    public virtual void set_target(uint system, int ids_name, Vector position)
    {
        marker.system = system;
        marker.idsName = (uint)ids_name;
        marker.pos = position;
    }

    public override bool get_position(ref Vector position)
    {
        position = marker.pos;
        return true;
    }

    public override void set_position(Vector position)
    {
        marker.pos = position;
    }

    public override FmtStr? get_text(IEncounterTextParams? @params)
    {
        if (text.strid == 0)
        {
            text.begin_mad_lib(strid);
            foreach (int param in this.@params)
            {
                @params!.append_param(param, text);
            }
            text.end_mad_lib();
            text.append_nav_marker(marker);
        }
        return text;
    }
}

public partial class EncounterObjectsObjective
{
    public EncounterObjectsObjective(EncounterText text)
    {
        players = null;
        strid = text.strid;
        @params.CopyFrom(text.@params);
    }

    protected override void Destruct()
    {
        foreach (uint id in ids)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), id, 0);
            }
        }
        base.Destruct();
    }

    public override EncounterObjectiveBase? clone()
    {
        return Clone();
    }

    public override FmtStr? get_text(IEncounterTextParams? @params)
    {
        return get_text_Own(@params);
    }

    public virtual void set_objects(EncounterObjectList? objects, StdVector<MPlayer?>? players, uint flags, uint system, Vector position)
    {
        StdVector<uint> alive = new();
        alive.reserve(objects!.size());
        foreach (EncounterObject? @object in objects)
        {
            if ((@object!.flags & flags) != 0 && @object.state == OBJECT_ALIVE)
            {
                alive.push_back(@object.get_object());
            }
        }
        set_object_ids(alive, players, system, position);
    }

    public virtual void set_object_ids(StdVector<uint> ids, StdVector<MPlayer?>? players, uint system, Vector position)
    {
        marker.system = system;
        marker.pos = position;
        marker.idsName = 0;
        this.players = players;
        text.clear();

        foreach (uint id in this.ids)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), id, 0);
            }
        }

        this.ids.CopyFrom(ids);

        foreach (uint id in ids)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), id, 1);
            }
        }
    }
}

public partial class EncounterTimedObjective
{
    public virtual void set_target(int time, uint system, int ids_name, Vector position)
    {
        text.clear();
        if (!IsNearOrigin(position))
        {
            base.set_target(system, ids_name, position);
        }
        this.time = time;
    }

    public override bool get_position(ref Vector position)
    {
        if (IsNearOrigin(marker.pos))
        {
            return false;
        }
        position = marker.pos;
        return true;
    }

    public override FmtStr? get_text(IEncounterTextParams? @params)
    {
        if (text.strid == 0)
        {
            text.begin_mad_lib(strid);
            foreach (int param in this.@params)
            {
                @params!.append_param(param, text);
            }
            text.end_mad_lib();
            if (!IsNearOrigin(marker.pos))
            {
                text.append_nav_marker(marker);
            }
            text.append_int((uint)time);
        }
        return text;
    }
}

public partial class EncounterRuleTable
{
    protected virtual void Destruct()
    {
        foreach (ref StdPair<int, EncounterObjective?> rule in this)
        {
            rule.second?.Delete();
            rule.second = null;
        }
    }

    public void Delete() => Destruct();
}

internal static partial class EncounterObjectives_cpp
{
    internal static bool IsNearOrigin(in Vector position)
    {
        return position.Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f);
    }
}
