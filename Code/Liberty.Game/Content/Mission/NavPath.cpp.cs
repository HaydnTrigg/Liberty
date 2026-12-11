
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.NavPath_cpp;

public partial class MissionNavPath
{
    public void handle_message(int message, object? data)
    {
        if (!active)
        {
            return;
        }

        void start_timer()
        {
            timer_id = NextTimerId();
            Pub.Controller.TimerExpired timer = new(timer_id);
            Pub.SetTimer(owner!.id, timer, NAV_PATH_INTERVAL);
        }

        switch (message)
        {
        case (int)CONTROLLER_MSG_HEARTBEAT:
            if (path_state == 1)
            {
                start_timer();
                path_state = 2;
            }
            break;

        case (int)CONTROLLER_MSG_TRADELANE_ENTER:
            if (path_state == 3 && FindPlayer(owner!.owner_client) != null)
            {
                uint ship = ((TradelaneMessage)data!).ship;
                if (ship == owner.owner_player!.get_ship_id() && !IsNullID(ship))
                {
                    path_state = 4;
                    send_path_objectives(true, false);
                }
            }
            break;

        case (int)CONTROLLER_MSG_BASE_EXIT:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (path_state == 3 && owner!.owner_client == args.client && !IsNullID(owner.owner_client))
            {
                path_state = 4;
            }
            break;
        }

        case (int)CONTROLLER_MSG_TRADELANE_LEAVE:
            if (path_state == 4 && FindPlayer(owner!.owner_client) != null)
            {
                uint ship = ((TradelaneMessage)data!).ship;
                if (ship == owner.owner_player!.get_ship_id() && !IsNullID(ship))
                {
                    start_timer();
                    path_state = 3;
                }
            }
            break;

        case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
            if (owner!.owner_client == ((PlayerLaunchedMessage)data!).client &&
                !IsNullID(owner.owner_client))
            {
                if (path_state == 4)
                {
                    start_timer();
                    path_state = 3;
                }
                if (owner.owner_player!.get_system_id() == target_system)
                {
                    target_id = owner.find_object_id(target_name);
                }

                plan_path();
                send_path_objectives(false, true);
                start_timer();
            }
            break;

        case (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
            if (owner!.owner_client == ((ShipDestroyedMessage)data!).client &&
                !IsNullID(owner.owner_client))
            {
                target_id = 0;
            }
            break;

        case (int)CONTROLLER_MSG_SYSTEM_EXIT:
            clear_path();
            send_path_objectives(false, false);
            break;

        case (int)CONTROLLER_MSG_SYSTEM_ENTER:
        {
            SystemEnterMessage enter = (SystemEnterMessage)data!;
            if (owner!.owner_client == enter.client && FindPlayer(owner.owner_client) != null)
            {
                if (enter.system != target_system)
                {
                    target_id = 0;
                    break;
                }
                if (target_name.Length != 0)
                {
                    target_id = owner.find_object_id(target_name);
                }

                plan_path();
                send_path_objectives(false, true);
                start_timer();
            }
            break;
        }

        case (int)CONTROLLER_MSG_TIMER_EXPIRED:
            if (((Pub.Controller.TimerExpired)data!).id == timer_id && path_state != 4)
            {
                plan_path();
                send_path_objectives(false, false);
                start_timer();
            }
            break;

        case CONTENT_MSG_MISSION_STARTED:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (args.client == owner!.owner_client && (args.id == owner.id || IsNullID(args.id)))
            {
                plan_path();
                send_path_objectives(false, false);
                start_timer();
            }
            break;
        }
        }
    }

    public void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"nnpath = {(uint)path_ids}, {(uint)arrival_ids}, {target_position.X:F6}, {target_position.Y:F6}, {target_position.Z:F6}, {target_name}, {target_system}"));
    }

    public void load_path(INI_Reader ini, Mission? mission)
    {
        path_ids = ini.get_value_int(0);
        arrival_ids = ini.get_value_int(1);
        float z = ini.get_value_float(4);
        float y = ini.get_value_float(3);
        float x = ini.get_value_float(2);
        target_position = new Vector(x, y, z);
        if (!ini.is_value_empty(5))
        {
            target_name = ini.get_value_string(5);
        }
        target_system = (uint)ini.get_value_int(6);
        path_state = 1;
        active = true;
        owner = mission;
    }

    public void plan_path()
    {
        if (FindPlayer(owner!.owner_client) == null)
        {
            return;
        }

        SystemInfo? system = owner.owner_player!.get_system();
        if (system == null)
        {
            return;
        }

        uint target = 0;
        Vector position = default;

        if (system.get_id() == target_system)
        {
            if (owner.owner_player.ship != null && target_name.Length != 0)
            {
                if (IsNullID(target_id))
                {
                    target_id = owner.find_object_id(target_name);
                    if (!IsNullID(target_id))
                    {
                        Vector center = default;
                        Pub.SpaceObj.GetRadius(target_id, ref target_radius, ref center);
                    }
                }
                target = target_id;

                Matrix3 orientation = default;
                Pub.SpaceObj.GetLocation(target, ref target_position, ref orientation);
            }
            position = target_position;
        }
        else
        {
            target = GetNextJump(system.get_id(), target_system, 1);
            if (IsNullID(target))
            {
                target = GetNextJump(system.get_id(), target_system, 0);
            }
            GetJumpPosition(system.get_id(), target, ref position);
        }

        clear_path();
        PlanWaypoints(system, owner.owner_player.get_position(), position, legs, target_radius + NAV_PATH_TARGET_MARGIN);

        int ids = path_ids;
        if (legs.Count <= 1 && system.get_id() == target_system)
        {
            ids = arrival_ids;
            if (!has_arrived)
            {
                has_arrived = true;
                path_state = 5;
            }
        }

        owner.set_route_objectives(system, legs, objectives, path_ids, ids, ids, target, NAV_STATE_FIRST, NAV_STATE_NEXT,
            NAV_STATE_FIRST, false);
    }

    public void send_path_objectives(bool skip_first, bool arrived)
    {
        int count = objectives.Count - (skip_first ? 1 : 0);
        if (count <= 0)
        {
            return;
        }

        Pub.Player.MissionObjective[] list = NewMissionObjectives(count);
        int shown = 0;

        for (int index = skip_first ? 1 : 0; index < objectives.Count; index++)
        {
            MissionObjective objective = objectives[index]!;
            if (!objective.update_text())
            {
                continue;
            }

            int state;
            if (path_state == 2 || path_state == 5)
            {
                state = shown == 0 ? NAV_STATE_NEW_PATH : NAV_STATE_NEXT;
                path_state = 3;
            }
            else if (arrived)
            {
                state = shown == 0 ? NAV_STATE_ARRIVED : NAV_STATE_NEXT;
                path_state = 3;
            }
            else
            {
                state = shown == 0 ? NAV_STATE_CURRENT : NAV_STATE_NEXT;
            }
            objective.objective.State = (uint)state;

            list[shown].CopyFrom(objective.objective);
            shown++;
        }

        Pub.Player.SetMissionObjectives(owner!.owner_client, owner.id, list, (uint)count, owner.mission_title,
            owner.mission_type, owner.mission_offer);
    }

    public void reset()
    {
        active = false;
        clear_path();
        target_id = 0;
        target_name = "";
        target_radius = 0.0f;
        path_ids = 1;
        arrival_ids = 1;
        target_position = new Vector(0.0f, 0.0f, 0.0f);
        target_system = 0;
        path_state = 0;
        has_arrived = false;
        timer_id = 0;
        owner = null;
    }
}

internal static partial class NavPath_cpp
{
    internal const float NAV_PATH_INTERVAL = 1.0f;
    internal const float NAV_PATH_TARGET_MARGIN = 200.0f;
}
