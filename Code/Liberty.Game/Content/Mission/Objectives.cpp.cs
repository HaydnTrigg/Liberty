
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using System;
using Liberty.Files.Ini;
using static System.FormattableString;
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
        objective.State = 4;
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
        string value = CutText(ini.get_value_string(1), MaxLongNameLength);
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

    public override void write(TextWriter? file)
    {
        file!.Write(Invariant($"{@base}, "));
        file!.Write(Invariant($"{(int)ids}"));
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_base(@base);
        return true;
    }
}

public partial class NavMarkerObjective
{
    public override void read(INI_Reader ini)
    {
        ReadNavMarker(ini, marker, ref ids);
    }

    public override void write(TextWriter? file)
    {
        WriteNavMarker(file, marker, ids);
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_nav_marker(marker);
        return true;
    }
}

public partial class IdsObjective
{
    public override void read(INI_Reader ini)
    {
        ids = (uint)ini.get_value_int(1);
    }

    public override void write(TextWriter? file)
    {
        file!.Write(Invariant($"{(int)ids}"));
    }

    public override bool update_text()
    {
        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_string(ids);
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

    public override void write(TextWriter? file)
    {
        WriteNavMarker(file, marker, ids);
        file!.Write(", ");
        file!.Write(Invariant($"{@object}"));
    }

    public override bool update_text()
    {
        uint id = mission!.find_object_id(@object);

        int rep = -1;
        if (!IsNullID(id) && !Pub.SpaceObj.GetRep(id, ref rep))
        {
            rep = -1;
        }

        objective.text.clear();
        objective.text.begin_mad_lib(ids);
        objective.text.append_rep_instance(rep);
        objective.text.append_nav_marker(marker);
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

    public override void write(TextWriter? file)
    {
        file!.Write(Invariant($"{(int)ids}, "));
        file!.Write(Invariant($"{system}, "));
        file!.Write(Invariant($"{(uint)rep}, "));
        file!.Write(Invariant($"{(int)marker.idsName}, "));
        file!.Write(Invariant($"{marker.system}, "));
        file!.Write(Invariant($"{marker.pos.X:F6}, {marker.pos.Y:F6}, {marker.pos.Z:F6} "));
        file!.Write("END");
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
        return true;
    }
}

public partial class ObjectiveList
{
    public void delete_all()
    {
        foreach (MissionObjective? objective in this)
        {
            objective?.Delete();
        }
        Clear();
    }

    public void delete_range(int first, int last)
    {
        for (int index = first; index < last; index++)
        {
            this[index]?.Delete();
        }
        RemoveRange(first, last - first);
    }

    public void insert_clones(int where, ObjectiveList other, Mission? mission)
    {
        foreach (MissionObjective? objective in other)
        {
            MissionObjective? clone = objective!.clone();
            clone!.mission = mission;
            Insert(where++, clone);
        }
    }

    public MissionObjective? create(int type, Mission? mission)
    {
        MissionObjective? objective = null;
        CreateObjective(type, mission, ref objective);
        if (objective != null)
        {
            Add(objective);
        }
        return objective;
    }

    public void delete_front()
    {
        if (Count > 0)
        {
            this[0]?.Delete();
            RemoveAt(0);
        }
    }

    public int front_type()
    {
        return Count > 0 ? this[0]!.get_type() : 0;
    }

    public MissionObjective? front()
    {
        return Count > 0 ? this[0] : null;
    }
}

public partial class MissionPlayer
{
    protected virtual void Destruct()
    {
        sent_objectives.delete_all();
        sent_objectives.Delete();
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

        Pub.Player.MissionObjective[] list = NewMissionObjectives((int)count);
        int index = 0;

        foreach (MissionObjective? objective in objectives)
        {
            if (objective!.hidden)
            {
                objective.index = -1;
                continue;
            }

            Pub.Player.MissionObjective state = objective.objective;
            if (!resending && (state.changes & Pub.Player.ObjectiveChanges.Queued) != 0)
            {
                bool known = false;
                foreach (MissionObjective? sent in sent_objectives)
                {
                    if (sent!.equals(objective))
                    {
                        known = true;
                        break;
                    }
                }

                if (known)
                {
                    if ((state.changes & Pub.Player.ObjectiveChanges.RepeatChanges) != 0)
                    {
                        state.changes &= ~Pub.Player.ObjectiveChanges.RepeatChanges;
                    }
                    else
                    {
                        state.changes &= ~Pub.Player.ObjectiveChanges.Logged;
                        if ((state.changes & Pub.Player.ObjectiveChanges.QueueAgain) != 0)
                        {
                            state.changes &= ~Pub.Player.ObjectiveChanges.QueueAgain;
                        }
                        else
                        {
                            state.changes &= ~Pub.Player.ObjectiveChanges.Queued;
                        }
                    }
                }
                else
                {
                    state.changes &= ~Pub.Player.ObjectiveChanges.QueueAgain;
                    sent_objectives.Add(objective.clone());
                }
            }

            if (objective.ids == 1)
            {
                state.kind = Pub.Player.ObjectiveKind.Hidden;
                state.changes &= Pub.Player.ObjectiveChanges.Reset;
            }
            objective.index = index;
            list[index].CopyFrom(objective.objective);
            index++;
        }

        Pub.Player.SetMissionObjectives(id, mission.id, list, count, mission.mission_title, mission.mission_type,
            mission.mission_offer);
    }

    public virtual void set_resending(bool resending)
    {
        this.resending = resending;
        if (!resending)
        {
            sent_objectives.delete_all();
        }
    }

    public virtual bool is_resending()
    {
        return resending;
    }
}

public partial class Mission
{
    public virtual bool set_route_objectives(SystemInfo? system, List<GuideWaypoint>? path, ObjectiveList? objectives, int first_ids, int lane_ids, int point_ids, uint target, int first_state, int lane_state, int point_state, bool after_first)
    {
        int first = 0;
        while (first < objectives!.Count && objectives[first]!.get_type() != 5)
        {
            ++first;
        }
        int last = first;
        while (last < objectives.Count && objectives[last]!.get_type() == 5)
        {
            ++last;
        }

        if (path!.Count == 0)
        {
            if (first == objectives.Count)
            {
                return false;
            }
            objectives.delete_range(first, last);
            return true;
        }

        if (first != objectives.Count)
        {
            GuideWaypoint start = path[0];
            Vector position = start.kind == 1 ? start.end : start.start;
            if (position.Equal(((ObjectObjective)objectives[first]!).marker.pos, 1.0f))
            {
                return false;
            }
            objectives.delete_range(first, last);
        }

        int where = after_first && objectives.Count > 0 ? 1 : 0;

        uint connected = system!.get_id();
        if (target != 0 && !GetJumpDestination(system.get_id(), target, ref connected))
        {
            connected = system.get_id();
        }

        ObjectObjective add()
        {
            MissionObjective? objective = null;
            CreateObjective(5, this, ref objective);
            objectives.Insert(where++, objective);
            return (ObjectObjective)objective!;
        }

        void place(ObjectObjective objective, in Vector position)
        {
            objective.system = connected;
            objective.marker.idsName = 1;
            objective.marker.pos = position;
            objective.marker.system = system.get_id();
        }

        for (int index = 0; index < path.Count; index++)
        {
            GuideWaypoint waypoint = path[index];
            ObjectObjective objective = add();

            if (waypoint.kind == 0)
            {
                if (index == 0)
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
                Pub.SpaceObj.GetRep(waypoint.start_ring, ref rep);
                objective.rep = rep;
                place(objective, waypoint.start);

                ObjectObjective exit = add();
                rep = -1;
                Pub.SpaceObj.GetRep(waypoint.end_ring, ref rep);
                exit.set_type(lane_state);
                exit.ids = (uint)lane_ids;
                exit.rep = rep;
                place(exit, waypoint.end);
            }
            else if (waypoint.kind == 1)
            {
                int rep = -1;
                if (target != 0)
                {
                    Pub.SpaceObj.GetRep(target, ref rep);
                }
                objective.set_type(point_state);
                objective.ids = (uint)point_ids;
                objective.rep = rep;
                place(objective, waypoint.end);
            }
        }
        return true;
    }
}

public static partial class Globals
{
    internal static Pub.Player.MissionObjective[] NewMissionObjectives(int count)
    {
        Pub.Player.MissionObjective[] list = new Pub.Player.MissionObjective[count];
        for (int i = 0; i < count; i++)
        {
            list[i] = new Pub.Player.MissionObjective();
        }
        return list;
    }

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
                id.id = (uint)LeadingNumber.WrappingInteger(ini.get_value_string(0));
                if (id.id == 0)
                {
                    id.id = CreateID(ini.get_value_string(0));
                }
            }
            else if (ini.is_value("type"))
            {
                string value = CutText(ini.get_value_string(0), MaxLongNameLength);
                int type = 0;

                if (IsNumber(value))
                {
                    type = ini.get_value_int(0);
                }
                else if (string.Equals(ini.get_value_string(0), "navmarker", StringComparison.OrdinalIgnoreCase))
                {
                    type = 2;
                }
                else if (string.Equals(ini.get_value_string(0), "base", StringComparison.OrdinalIgnoreCase))
                {
                    type = 1;
                }
                else if (string.Equals(ini.get_value_string(0), "ids", StringComparison.OrdinalIgnoreCase))
                {
                    type = 3;
                }
                else if (string.Equals(ini.get_value_string(0), "rep_inst", StringComparison.OrdinalIgnoreCase))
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
                string value = CutText(ini.get_value_string(0), MaxLongNameLength);
                if (IsNumber(value))
                {
                    state = ini.get_value_int(0);
                }
                else
                {
                    state = 10;
                    if (string.Equals("ACTIVE", ini.get_value_string(0), StringComparison.OrdinalIgnoreCase))
                    {
                        hidden = false;
                    }
                    else if (string.Equals("HIDDEN", ini.get_value_string(0), StringComparison.OrdinalIgnoreCase))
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
            objectives.Add(objective);
        }
    }

    public static void WriteObjectives(TextWriter? file, ObjectiveList objectives)
    {
        foreach (MissionObjective? objective in objectives)
        {
            file!.WriteLine("[NNObjective]");
            file!.WriteLine(Invariant($"nickname = {objective!.id.id}"));
            file!.Write(Invariant($"type = {objective.get_type()}, "));
            objective.write(file);
            file!.WriteLine();
            file!.WriteLine(Invariant($"state = {(int)objective.objective.State}"));
            file!.WriteLine(Invariant($"hidden = {(objective.hidden ? 1 : 0)}"));
            file!.WriteLine();
        }
    }

    public static bool IsNumber(string? text)
    {
        return !string.IsNullOrEmpty(text) && (char.IsAsciiDigit(text[0]) || text[0] == '-');
    }
}

internal static partial class Objectives_cpp
{
    internal static void ReadNavMarker(INI_Reader ini, FmtStr.NavMarker marker, ref uint ids)
    {
        string value = CutText(ini.get_value_string(1), MaxLongNameLength);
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

    internal static void WriteNavMarker(TextWriter? file, FmtStr.NavMarker marker, uint ids)
    {
        file!.Write(Invariant($"{marker.system}, "));
        file!.Write(Invariant($"{(int)ids}, "));
        file!.Write(Invariant($"{(int)marker.idsName}, "));
        file!.Write(Invariant($"{marker.pos.X:F6}, {marker.pos.Y:F6}, {marker.pos.Z:F6}"));
    }
}
