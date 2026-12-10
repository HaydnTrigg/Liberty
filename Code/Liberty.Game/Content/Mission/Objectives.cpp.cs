
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Objectives_cpp;

public partial class MissionObjective
{
    public MissionObjective(Mission? mission)
    {
        hidden = false;
        ids = 0;
        index = -1;
        this.mission = mission;
        player = null;
        objective.unknown00 = 4;
        if (mission != null)
        {
            player = mission.owner_player;
        }
    }

    public virtual bool equals(MissionObjective other)
    {
        return get_type() == other.get_type() && objective.text.Equal(other.objective.text);
    }
}

public partial class BaseObjective
{
    public override void read(INI_Reader ini)
    {
        string value = Text.Fit(ini.get_value_string(1), 63);
        if (IsNumber(value))
        {
            @base = (uint)ini.get_value_int(1);
        }
        else
        {
            Pub.GetBaseID(ref @base, value);
        }
        ids = (uint)ini.get_value_int(2);
    }

    public override void write(CFile? file)
    {
        CFile.fprintf(file!, "%u, ", @base);
        CFile.fprintf(file!, "%d", ids);
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_base(@base);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class NavMarkerObjective
{
    public override void read(INI_Reader ini)
    {
        ReadNavMarker(ini, marker, ref ids);
    }

    public override void write(CFile? file)
    {
        WriteNavMarker(file, marker, ids);
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_nav_marker(marker);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class IdsObjective
{
    public override void read(INI_Reader ini)
    {
        ids = (uint)ini.get_value_int(1);
    }

    public override void write(CFile? file)
    {
        CFile.fprintf(file!, "%d", ids);
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_string(ids);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class RepInstObjective
{
    public override void read(INI_Reader ini)
    {
        ReadNavMarker(ini, marker, ref ids);
        @object = ini.get_value_string(7);
    }

    public override void write(CFile? file)
    {
        WriteNavMarker(file, marker, ids);
        CFile.fprintf(file!, ", ");
        CFile.fprintf(file!, "%s", @object);
    }

    public override bool update_text()
    {
        uint id = mission!.find_object_id(@object);

        int rep = -1;
        if (!IsNullID(id) && Pub.SpaceObj.GetRep(id, ref rep) != 0)
        {
            rep = -1;
        }

        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_rep_instance(rep);
        objective.text.append_nav_marker(marker);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class ObjectObjective
{
    public override void read(INI_Reader ini)
    {
        ids = (uint)ini.get_value_int(1);
        system = (uint)ini.get_value_int(2);
        rep = ini.get_value_int(3);
        marker.idsName = (uint)ini.get_value_int(4);
        marker.system = (uint)ini.get_value_int(5);
        float z = (float)ini.value_num(8);
        float y = (float)ini.value_num(7);
        float x = (float)ini.value_num(6);
        marker.pos = new Vector(x, y, z);
    }

    public override void write(CFile? file)
    {
        CFile.fprintf(file!, "%d, ", ids);
        CFile.fprintf(file!, "%u, ", system);
        CFile.fprintf(file!, "%u, ", rep);
        CFile.fprintf(file!, "%d, ", marker.idsName);
        CFile.fprintf(file!, "%u, ", marker.system);
        CFile.fprintf(file!, "%f, %f, %f ", marker.pos.X, marker.pos.Y, marker.pos.Z);
        CFile.fprintf(file!, "END");
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_system(system);
        if (FindPlayer(mission!.owner_client) != null && player!.ship != null && rep != -1)
        {
            objective.text.append_rep_instance(rep);
        }
        objective.text.append_nav_marker(marker);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class TextObjective
{
    public override bool update_text()
    {
        objective.text.clear();
        objective.text.CopyFrom(text);
        return true;
    }
}

public partial class NumberObjective
{
    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_int(number);
        objective.text.end_mad_lib();
        return true;
    }
}

public partial class ObjectiveList
{
    public ObjectiveList()
    {
    }

    public void delete_all()
    {
        for (StdList<MissionObjective?>.Iterator it = begin(); it != end(); it = erase(it))
        {
            it.Value?.Delete();
        }
    }

    public void delete_range(StdList<MissionObjective?>.Iterator first, StdList<MissionObjective?>.Iterator last)
    {
        while (first != last)
        {
            first.Value?.Delete();
            first = erase(first);
        }
    }

    public void insert_clones(StdList<MissionObjective?>.Iterator where, ObjectiveList other, Mission? mission)
    {
        foreach (MissionObjective? objective in other)
        {
            MissionObjective? clone = objective!.clone();
            clone!.mission = mission;
            base.insert(where, clone);
        }
    }

    public MissionObjective? create(int type, Mission? mission)
    {
        MissionObjective? objective = null;
        CreateObjective(type, mission, ref objective);
        if (objective != null)
        {
            push_back(objective);
        }
        return objective;
    }

    public void delete_front()
    {
        if (!empty())
        {
            base.front()?.Delete();
            pop_front();
        }
    }

    public int front_type()
    {
        return !empty() ? base.front()!.get_type() : 0;
    }

    public new MissionObjective? front()
    {
        return !empty() ? base.front() : null;
    }
}

public partial class MissionPlayer
{
    protected virtual void Destruct()
    {
        objectives28.delete_all();
        objectives28.Delete();
        objectives.Delete();
    }

    public void Delete() => Destruct();

    public void clear_objectives()
    {
        objectives.delete_all();
    }

    public void send_temporary_objective()
    {
        ObjectiveListEx saved = objectives.Clone();
        ObjectiveListEx temporary = new();
        temporary.create(7, mission)!.set_type(137);

        objectives.CopyFrom(temporary);
        send_objectives();
        objectives.CopyFrom(saved);

        temporary.Delete();
        saved.Delete();
    }

    public void send_objectives()
    {
        if (mission == null || FindPlayer(mission.owner_client) == null)
        {
            return;
        }
        if (record!.get_mission() != mission.id && record.get_mission() != 0)
        {
            return;
        }

        mission.resend_timer = 0.0f;

        uint count = 0;
        foreach (MissionObjective? objective in objectives)
        {
            if (!objective!.hidden && objective.update_text())
            {
                count++;
            }
        }

        if (count == 0)
        {
            Pub.Player.SetMissionObjectives(id, mission.id, default, 0, mission.mission_title, mission.mission_type,
                mission.mission_offer);
            return;
        }

        StdVector<Pub.Player.MissionObjective> list = new((int)count, () => new Pub.Player.MissionObjective());
        int index = 0;

        foreach (MissionObjective? objective in objectives)
        {
            if (objective!.hidden)
            {
                objective.index = -1;
                continue;
            }

            ref uint state = ref objective.objective.unknown00;
            if (!resending && (state & 0x10) != 0)
            {
                bool known = false;
                foreach (MissionObjective? sent in objectives28)
                {
                    if (sent!.equals(objective))
                    {
                        known = true;
                        break;
                    }
                }

                if (known)
                {
                    if ((state & 0x100) != 0)
                    {
                        state &= ~0x100u;
                    }
                    else
                    {
                        if ((state & 0x20) != 0)
                        {
                            state &= ~0x20u;
                        }
                        if ((state & 0x40) != 0)
                        {
                            state &= ~0x40u;
                        }
                        else
                        {
                            state &= ~0x10u;
                        }
                    }
                }
                else
                {
                    if ((state & 0x40) != 0)
                    {
                        state &= ~0x40u;
                    }
                    objectives28.push_back(objective.clone());
                }
            }

            if (objective.ids == 1)
            {
                state = (state & 0x80) | 9;
            }
            objective.index = index;
            list[index].CopyFrom(objective.objective);
            index++;
        }

        Pub.Player.SetMissionObjectives(id, mission.id, list.data(), count, mission.mission_title, mission.mission_type,
            mission.mission_offer);
    }

    public virtual void set_resending(bool flag)
    {
        resending = flag;
        if (!flag)
        {
            objectives28.delete_all();
        }
    }

    public virtual bool is_resending()
    {
        return resending;
    }
}

public partial class Mission
{
    public virtual bool set_route_objectives(SystemInfo? system, StdList<GuideWaypoint>? path, ObjectiveList? objectives, int first_ids, int lane_ids, int point_ids, uint target, int first_state, int lane_state, int point_state, StdList<MissionObjective?>.Iterator? after)
    {
        StdList<MissionObjective?>.Iterator first = objectives!.begin();
        while (first != objectives.end() && first.Value!.get_type() != 5)
        {
            ++first;
        }
        StdList<MissionObjective?>.Iterator last = first;
        while (last != objectives.end() && last.Value!.get_type() == 5)
        {
            ++last;
        }

        if (path!.empty())
        {
            if (first == objectives.end())
            {
                return false;
            }
            objectives.delete_range(first, last);
            return true;
        }

        if (first != objectives.end())
        {
            GuideWaypoint start = path.front();
            Vector position = start.kind == 1 ? start.end : start.start;
            if (position.Equal(((ObjectObjective)first.Value!).marker.pos, 1.0f))
            {
                return false;
            }
            objectives.delete_range(first, last);
        }

        StdList<MissionObjective?>.Iterator where = after != null ? Std.next(after.Value) : objectives.begin();

        uint connected = system!.get_id();
        if (target != 0 && GetJumpDestination(system.get_id(), target, ref connected) != 0)
        {
            connected = system.get_id();
        }

        ObjectObjective add()
        {
            MissionObjective? objective = null;
            CreateObjective(5, this, ref objective);
            objectives.insert(where, objective);
            return (ObjectObjective)objective!;
        }

        void place(ObjectObjective objective, in Vector position)
        {
            objective.system = connected;
            objective.marker.idsName = 1;
            objective.marker.pos = position;
            objective.marker.system = system.get_id();
        }

        for (StdList<GuideWaypoint>.Iterator waypoint = path.begin(); waypoint != path.end(); ++waypoint)
        {
            ObjectObjective objective = add();

            if (waypoint.Value.kind == 0)
            {
                if (waypoint == path.begin())
                {
                    objective.set_type(first_state);
                    objective.ids = (uint)first_ids;
                }
                else
                {
                    objective.set_type(lane_state);
                    objective.ids = (uint)lane_ids;
                }

                int rep = -1;
                Pub.SpaceObj.GetRep(waypoint.Value.start_ring, ref rep);
                objective.rep = rep;
                place(objective, waypoint.Value.start);

                ObjectObjective exit = add();
                rep = -1;
                Pub.SpaceObj.GetRep(waypoint.Value.end_ring, ref rep);
                exit.set_type(lane_state);
                exit.ids = (uint)lane_ids;
                exit.rep = rep;
                place(exit, waypoint.Value.end);
            }
            else if (waypoint.Value.kind == 1)
            {
                int rep = -1;
                if (target != 0)
                {
                    Pub.SpaceObj.GetRep(target, ref rep);
                }
                objective.set_type(point_state);
                objective.ids = (uint)point_ids;
                objective.rep = rep;
                place(objective, waypoint.Value.end);
            }
        }
        return true;
    }
}

public static partial class Globals
{
    public static bool CreateObjective(int type, Mission? mission, ref MissionObjective? objective)
    {
        switch (type)
        {
        case 1:
            objective = new BaseObjective(mission);
            break;
        case 2:
            objective = new NavMarkerObjective(mission);
            break;
        case 3:
            objective = new IdsObjective(mission);
            break;
        case 4:
            objective = new RepInstObjective(mission);
            break;
        case 5:
            objective = new ObjectObjective(mission);
            break;
        case 6:
            objective = new ObjectObjective6(mission);
            break;
        case 7:
            objective = new TextObjective(mission);
            break;
        case 8:
            objective = new NumberObjective(mission);
            break;
        }
        return objective != null;
    }

    public static void ReadObjective(INI_Reader ini, Mission? mission, ObjectiveList objectives)
    {
        ID_String id = new();
        bool hidden = false;
        MissionObjective? objective = null;
        int state = 4;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                id.id = (uint)CRuntime.LegacyAtoi(ini.get_value_string(0)!);
                if (id.id == 0)
                {
                    id.id = CreateID(ini.get_value_string(0));
                }
            }
            else if (ini.is_value("type"))
            {
                string value = Text.Fit(ini.get_value_string(0), 63);
                int type = 0;

                if (IsNumber(value))
                {
                    type = ini.get_value_int(0);
                }
                else if (CRuntime.StrICmp(ini.get_value_string(0), "navmarker") == 0)
                {
                    type = 2;
                }
                else if (CRuntime.StrICmp(ini.get_value_string(0), "base") == 0)
                {
                    type = 1;
                }
                else if (CRuntime.StrICmp(ini.get_value_string(0), "ids") == 0)
                {
                    type = 3;
                }
                else if (CRuntime.StrICmp(ini.get_value_string(0), "rep_inst") == 0)
                {
                    type = 4;
                }

                if (type != 0)
                {
                    objective?.Delete();
                    objective = null;
                    if (CreateObjective(type, mission, ref objective))
                    {
                        objective!.read(ini);
                    }
                }
            }
            else if (ini.is_value("state"))
            {
                string value = Text.Fit(ini.get_value_string(0), 63);
                if (IsNumber(value))
                {
                    state = ini.get_value_int(0);
                }
                else
                {
                    state = 10;
                    if (CRuntime.StrICmp("ACTIVE", ini.get_value_string(0)) == 0)
                    {
                        hidden = false;
                    }
                    else if (CRuntime.StrICmp("HIDDEN", ini.get_value_string(0)) == 0)
                    {
                        hidden = true;
                    }
                }
            }
            else if (ini.is_value("hidden"))
            {
                hidden = ini.get_value_bool(0);
            }
        }

        if (objective != null)
        {
            objective.id = id;
            objective.set_type(state);
            objective.hidden = hidden;
            objectives.insert(objectives.end(), objective);
        }
    }

    public static void WriteObjectives(CFile? file, ObjectiveList objectives)
    {
        foreach (MissionObjective? objective in objectives)
        {
            CFile.fprintf(file!, "[NNObjective]\n");
            CFile.fprintf(file!, "nickname = %u\n", objective!.id.id);
            CFile.fprintf(file!, "type = %d, ", objective.get_type());
            objective.write(file);
            CFile.fprintf(file!, "\n");
            CFile.fprintf(file!, "state = %d\n", objective.objective.unknown00);
            CFile.fprintf(file!, "hidden = %d\n", objective.hidden ? 1 : 0);
            CFile.fprintf(file!, "\n");
        }
    }

    public static bool IsNumber(string? text)
    {
        return text != null && CRuntime.CharAt(text, 0) != 0 &&
            ((CRuntime.CharAt(text, 0) >= '0' && CRuntime.CharAt(text, 0) <= '9') || CRuntime.CharAt(text, 0) == '-');
    }
}

internal static partial class Objectives_cpp
{
    internal static void ReadNavMarker(INI_Reader ini, FmtStr.NavMarker marker, ref uint ids)
    {
        string value = Text.Fit(ini.get_value_string(1), 63);
        if (IsNumber(value))
        {
            marker.system = (uint)ini.get_value_int(1);
        }
        else
        {
            Pub.GetSystemID(ref marker.system, value);
        }
        ids = (uint)ini.get_value_int(2);
        marker.idsName = (uint)ini.get_value_int(3);
        float z = (float)ini.value_num(6);
        float y = (float)ini.value_num(5);
        float x = (float)ini.value_num(4);
        marker.pos = new Vector(x, y, z);
    }

    internal static void WriteNavMarker(CFile? file, FmtStr.NavMarker marker, uint ids)
    {
        CFile.fprintf(file!, "%u, ", marker.system);
        CFile.fprintf(file!, "%d, ", ids);
        CFile.fprintf(file!, "%d, ", marker.idsName);
        CFile.fprintf(file!, "%f, %f, %f", marker.pos.X, marker.pos.Y, marker.pos.Z);
    }
}
