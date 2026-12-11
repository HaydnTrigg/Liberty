
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System;
using static Liberty.Game.Content.GroupDirectives_cpp;

public partial class NpcAvoidanceDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        Pub.AI.SubmitState(npc!.get_id(), @params);
        SubmitToGroup(npc, @params);

        npc.next_directive();
        return true;
    }

    public override void read(INI_Reader ini)
    {
        @params.flag = 0;
        @params.value = string.Equals(ini.get_value_string(0), "true", StringComparison.OrdinalIgnoreCase);
    }

    public void set(bool on)
    {
        @params.flag = 0;
        @params.value = on;
    }
}

public partial class NpcStayInRangeDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        return ExecuteZone(npc, @params, target_name);
    }

    public void set_target(in Vector position, float range)
    {
        @params.position = position;
        @params.radius = range;
        @params.zoneType = 0;
        @params.mode = 0;
    }

    public override void read(INI_Reader ini)
    {
        string name = target_name;
        ReadZone(ini, 0, @params, ref name);
        target_name = name;
    }
}

public partial class NpcStayOutOfRangeDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        return ExecuteZone(npc, @params, target_name);
    }

    public override void read(INI_Reader ini)
    {
        string name = target_name;
        ReadZone(ini, 1, @params, ref name);
        target_name = name;
    }
}

public partial class NpcSetPriorityDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        npc!.set_priority(priority);
        npc.next_directive();
        return true;
    }

    public override void read(INI_Reader ini)
    {
        if (string.Equals(ini.get_value_string(0), "NORMAL", StringComparison.OrdinalIgnoreCase))
        {
            priority = (Pub.AI.DirectivePriority)1;
        }
        else if (string.Equals(ini.get_value_string(0), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
        {
            priority = (Pub.AI.DirectivePriority)0;
        }
    }
}

public partial class NpcSetLifeTimeDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        float time = (float)life_time;

        if (npc!.is_npc_ship())
        {
            NpcShip ship = (NpcShip)npc;
            ship.set_despawn_time(time);
            ship.set_despawn_timer(time);
        }

        SystemInfo? system = npc.get_system();
        if (system != null)
        {
            foreach (NpcShip? ship in system.ships)
            {
                if (ship!.get_id() != npc.get_id() && npc.leader != -1 && ship.leader == npc.leader)
                {
                    ship.set_despawn_time(time);
                    ship.set_despawn_timer(time);
                }
            }
        }

        npc.next_directive();
        return true;
    }

    public override void read(INI_Reader ini)
    {
        life_time = ini.get_value_int(0);
    }
}

public partial class NpcMakeNewFormationDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        SystemInfo? system = npc!.get_system();
        if (system != null)
        {
            List<NpcDirectives?> ships = [npc];

            foreach (string member in members)
            {
                NpcShip? ship = system.find_npc_ship(member);
                if (ship != null && ship.get_id() != npc.get_id())
                {
                    ship.cancel_directives();
                    ships.Add(ship);
                }
            }

            FormShips(ships, formation, add_followers);
        }

        npc.next_directive();
        return true;
    }

    public override void read(INI_Reader ini)
    {
        add_followers = false;
        formation = FindFormation(CreateID(ini.get_value_string(0)));
        if (formation == null)
        {
            return;
        }

        for (uint i = 1; !ini.is_value_empty(i); i++)
        {
            string? member = ini.get_value_string(i);
            if (string.Equals(member, "ADD_FOLLOWERS", StringComparison.OrdinalIgnoreCase))
            {
                add_followers = true;
            }
            else
            {
                members.Add(CutText(member, MaxNicknameLength));
            }
        }
    }
}

public partial class NpcFollowPlayerDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        SystemInfo? system = npc!.get_system();
        bool result = true;
        if (formation == null || formation.positions.Count == 0 || system == null)
        {
            npc.next_directive();
            return result;
        }

        uint last = (uint)formation.positions.Count - 1;
        uint leader = formation.is_player_position(last) ? last : unchecked((uint)-1);

        uint index = 0;
        foreach (string member in members)
        {
            NpcShip? ship = system.find_npc_ship(member);
            if (ship == null || ship.get_id() == npc.get_id())
            {
                continue;
            }

            if (IsFollower(ship))
            {
                BreakFormation(ship);
            }

            Pub.AI.DirectiveFollowOp follow = new();
            follow.target = npc.get_id();
            follow.distance = 1000.0f;
            follow.offset = formation.get_position(index) - formation.get_position(leader);
            index++;

            ship.cancel_directives();
            SetDefaultPriority(follow, ship);
            result = ship.submit_directive(follow);
        }

        npc.next_directive();
        return result;
    }

    public override void read(INI_Reader ini)
    {
        formation = FindFormation(CreateID(ini.get_value_string(0)));
        if (formation == null)
        {
            return;
        }

        int count = formation.positions.Count;
        if (count == 0)
        {
            return;
        }

        for (int i = 1; i <= count + 1; i++)
        {
            if (!ini.is_value_empty((uint)i))
            {
                members.Add(CutText(ini.get_value_string((uint)i), MaxNicknameLength));
            }
        }
    }
}

public partial class NpcBreakFormationDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        BreakFormation(npc);
        npc!.next_directive();
        return true;
    }
}

public partial class NpcCancelObjectiveDirective
{
    public override bool execute(NpcDirectives? npc)
    {
        if (npc!.leader == -1)
        {
            npc.cancel_directives();
        }
        else
        {
            BreakFormation(npc);
        }
        npc.next_directive();
        return true;
    }
}

internal static partial class GroupDirectives_cpp
{
    internal static void SubmitToGroup(NpcDirectives? npc, Pub.AI.BaseOp? @params)
    {
        SystemInfo? system = npc!.get_system();
        if (system == null)
        {
            return;
        }

        foreach (NpcShip? ship in system.ships)
        {
            if (ship!.get_id() != npc.get_id() && npc.get_leader_id() != -1 &&
                ship.get_leader_id() == npc.get_leader_id())
            {
                Pub.AI.SubmitState(ship.get_id(), @params);
            }
        }
    }

    internal static void ReadZone(INI_Reader ini, int mode, Pub.AI.SetZoneBehaviorParams @params, ref string target_name)
    {
        uint i = 0;

        @params.mode = mode;

        if (!ini.is_value_empty(5))
        {
            @params.zoneType = 1;
            @params.corner1.X = ini.get_value_float(i++);
            @params.corner1.Y = ini.get_value_float(i++);
            @params.corner1.Z = ini.get_value_float(i++);
            @params.corner2.X = ini.get_value_float(i++);
            @params.corner2.Y = ini.get_value_float(i++);
            @params.corner2.Z = ini.get_value_float(i++);
        }
        else if (!ini.is_value_empty(3))
        {
            @params.zoneType = 0;
            @params.position.X = (float)ini.get_value_int(i++);
            @params.position.Y = (float)ini.get_value_int(i++);
            @params.position.Z = (float)ini.get_value_int(i++);
            @params.radius = (float)ini.get_value_int(i++);
        }
        else
        {
            @params.zoneType = 2;
            target_name = CutText(ini.get_value_string(i++), MaxNicknameLength);
            @params.radius = (float)ini.get_value_int(i++);
        }

        if (!ini.is_value_empty(i) && !ini.get_value_bool(i))
        {
            @params.mode = 2;
        }
    }

    internal static bool ExecuteZone(NpcDirectives? npc, Pub.AI.SetZoneBehaviorParams @params, string target_name)
    {
        if (target_name.Length != 0)
        {
            @params.@object = FindDirectiveObject(npc, target_name);
            if (IsNullID(@params.@object))
            {
                npc!.next_directive();
                return true;
            }
        }

        SetDefaultPriority(@params, npc);
        Pub.AI.SubmitState(npc!.get_id(), @params);
        SubmitToGroup(npc, @params);

        npc.next_directive();
        return true;
    }
}
