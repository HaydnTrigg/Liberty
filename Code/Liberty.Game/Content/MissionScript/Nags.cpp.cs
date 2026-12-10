
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Nags_cpp;

public partial class MissionBaseObjects
{
    public void handle_message(int message, object? data)
    {
        if (message == (int)CONTROLLER_MSG_SYSTEM_ENTER)
        {
            SystemEnterMessage enter = (SystemEnterMessage)data!;
            for (StdMap<uint, MissionBaseObject?>.Iterator it = objects.begin(); it != objects.end(); ++it)
            {
                if (it.Value.second!.client == enter.client)
                {
                    it.Value.second.system = enter.system;
                }
            }
        }

        if (quiet)
        {
            return;
        }

        StdMap<uint, MissionBaseObject?>.Iterator it2 = objects.begin();
        while (it2 != objects.end())
        {
            MissionBaseObject? @object = it2.Value.second;
            if (@object!.wants(message))
            {
                @object.handle_event(message, data);
                if (@object.done)
                {
                    @object.Delete();
                    it2 = objects.erase(it2);
                    continue;
                }
            }
            ++it2;
        }
    }

    public void add(uint id, MissionBaseObject? @object)
    {
        StdMap<uint, MissionBaseObject?>.Iterator it = objects.find(id);
        if (it != objects.end())
        {
            it.Value.second?.Delete();
            objects.erase(it);
        }

        if (!objects.insert(new StdPair<uint, MissionBaseObject?>(id, @object)).second)
        {
            @object?.Delete();
        }
    }
}

public partial class MissionBaseObject
{
    public virtual void say(string? line_name)
    {
        MPlayer? player = FindPlayer(client);
        if (player == null)
        {
            return;
        }

        uint ship = player.get_ship_id();
        if (!IsNullID(ship) && Pub.AI.get_behavior_id(ship) == BEHAVIOR_DOCK)
        {
            return;
        }

        if (IsNullID(@object))
        {
            string nickname = Text.Fit(CFormat.Sprintf("%s_0%d-", line_name, 1), 63);
            line = Pub.GetNicknameId(nickname);
            Pub.Player.SendNNMessage(client, line);
            return;
        }

        string variant = "";
        if (GetLineVariant(line_name, "-", voice, ref variant) != 0)
        {
            return;
        }
        line = Pub.GetNicknameId(variant);

        MPlayer? receiver = FindPlayer(client);
        SystemInfo? info = GetSystemInfo(system);
        if (info == null || receiver == null || IsNullID(receiver.get_ship_id()))
        {
            return;
        }

        uint object_system = 0;
        Pub.SpaceObj.GetSystem(@object, ref object_system);
        if (!IsNullID(object_system) && object_system == receiver.get_system_id())
        {
            info.send_comm(@object, receiver.get_ship_id(), line, 0, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), 0.5f);
        }
        else
        {
            Costume value = costume.GetValueOrDefault();
            info.send_comm(0, receiver.get_ship_id(), line, voice, (uint)name,
                in costume.HasValue ? ref value : ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), 0.5f);
        }
    }
}

public partial class MissionGreetNag
{
    public override bool handle_event(int @event, object? data)
    {
        ShipEventMessage launch = (ShipEventMessage)data!;
        SystemInfo? info = GetSystemInfo(system);
        MPlayer? player = FindPlayer(client);

        if (!IsNullID(@object) && info != null && player != null && player.get_ship_id() == launch.ship &&
            !IsNullID(player.get_ship_id()))
        {
            NpcShip? npc = info.find_npc_ship(@object);
            if (npc != null)
            {
                if (npc.is_in_combat())
                {
                    say("nag_greet_combat");
                }
                else
                {
                    say("nag_greet_normal");
                }
            }
        }
        return true;
    }
}

public partial class MissionDistNag
{
    public MissionDistNag()
    {
        mission = null;
        target = 0;
        distance = 2000.0f;
        failure = 1;
        position = new Vector(0.0f, 0.0f, 0.0f);
        last = new Vector(0.0f, 0.0f, 0.0f);
        has_position = false;
        in_combat = false;
        out_of_combat = true;
        at_position = false;
        timer = 0;
        timing = false;
        count = NAG_COUNT;

        events.push_back((uint)CONTROLLER_MSG_HEARTBEAT);
        events.push_back((uint)CONTROLLER_MSG_COMM_COMPLETE);
        events.push_back((uint)CONTROLLER_MSG_TIMER_EXPIRED);
        events.push_back((uint)CONTROLLER_MSG_TRADELANE_ENTER);
        events.push_back((uint)CONTROLLER_MSG_JUMP_OUT);
        events.push_back((uint)CONTROLLER_MSG_DOCKED);
    }

    public override void say(string? line_name)
    {
        MPlayer? player = FindPlayer(client);
        NpcShip? npc = !IsNullID(@object) ? mission!.find_ship(@object) : null;
        PlayerShip? ship = player != null ? player.ship : null;

        if (npc == null || ship == null || npc.leader != ship.leader || npc.leader == -1)
        {
            if (!has_position)
            {
                base.say(line_name);
            }
            else if (!at_position)
            {
                base.say("nag_pos");
            }
            else
            {
                base.say("nag_leaving_mission_area");
            }
        }

        if (IsNullID(@object))
        {
            count_nag();
        }
    }

    public virtual bool count_nag()
    {
        if (--count == 0)
        {
            mission!.set_result(0, failure);
            return false;
        }
        return true;
    }

    public override bool handle_event(int @event, object? data)
    {
        SystemInfo? info = GetSystemInfo(system);
        if (info == null)
        {
            return true;
        }

        MPlayer? player = FindPlayer(client);
        if (player == null || IsNullID(player.get_ship_id()))
        {
            return true;
        }

        switch (@event)
        {
        case (int)CONTROLLER_MSG_HEARTBEAT:
            if (!IsNullID(target))
            {
                Matrix3 orientation = default;
                Pub.SpaceObj.GetLocation(target, ref position, ref orientation);
            }

            if (!timing && (position - player.get_position()).MagnitudeSquared() > distance * distance)
            {
                last = player.get_position();
                timing = true;
                approach = NAG_APPROACH;
                timer = NextTimerId();
                Pub.SetTimer(mission!.id, new Pub.Controller.TimerExpired(timer), NAG_TIME);
            }
            break;

        case (int)CONTROLLER_MSG_COMM_COMPLETE:
        {
            CommCompleteMessage comm = (CommCompleteMessage)data!;
            if ((@object == comm.arg1 || IsNullID(comm.arg1)) && line == comm.arg3 && comm.result == 0)
            {
                if (!count_nag())
                {
                    return false;
                }
            }
            break;
        }

        case (int)CONTROLLER_MSG_TIMER_EXPIRED:
        {
            Pub.Controller.TimerExpired expired = (Pub.Controller.TimerExpired)data!;
            if (!timing || expired.id != timer)
            {
                break;
            }

            float moved = (last - position).Magnitude();
            float current = (player.get_position() - position).Magnitude();
            if (moved - current >= approach || current <= distance)
            {
                timer = 0;
                timing = false;
                count = NAG_COUNT;
                break;
            }

            last = player.get_position();

            if (!IsNullID(target))
            {
                uint type = 0;
                if (Pub.SpaceObj.GetType(target, ref type) == 0)
                {
                    if ((type & OBJ_SHIPS) != 0)
                    {
                        NpcShip? npc = info.find_npc_ship(target);
                        if (npc != null)
                        {
                            if (npc.is_in_combat() && in_combat)
                            {
                                say("nag_dst_ship");
                            }
                            else if (!npc.is_in_combat() && out_of_combat)
                            {
                                say("nag_pos");
                            }
                            else
                            {
                                timing = false;
                            }
                        }
                    }
                    else if ((type & OBJ_STATION) != 0 || (type & OBJ_DOCKING_RING) != 0)
                    {
                        say("nag_dst_base");
                    }
                    else if ((type & OBJ_JUMP_HOLE) != 0)
                    {
                        say("nag_dst_hole");
                    }
                    else if ((type & OBJ_GATES) != 0)
                    {
                        say("nag_dst_gate");
                    }
                    else if ((type & OBJ_TRADELANE_RING) != 0)
                    {
                        say("nag_dst_tl");
                    }
                }
            }
            else
            {
                say("nag_pos");
            }

            if (timing)
            {
                last = player.get_position();
                approach = NAG_APPROACH;
                timer = NextTimerId();
                Pub.SetTimer(mission!.id, new Pub.Controller.TimerExpired(timer), NAG_TIME);
            }
            break;
        }

        case (int)CONTROLLER_MSG_JUMP_OUT:
        {
            JumpOutMessage jump = (JumpOutMessage)data!;
            uint type = 0;
            if (Pub.SpaceObj.GetType(target, ref type) == 0 && (type & OBJ_GATES) != 0 && target == jump.gate &&
                player.get_ship_id() == jump.ship)
            {
                done = true;
            }
            break;
        }

        case (int)CONTROLLER_MSG_TRADELANE_ENTER:
        {
            TradelaneMessage lane = (TradelaneMessage)data!;
            if (target == lane.ring1 && player.get_ship_id() == lane.ship)
            {
                done = true;
            }
            break;
        }

        case (int)CONTROLLER_MSG_DOCKED:
        {
            DockedMessage dock = (DockedMessage)data!;
            uint type = 0;
            if (dock.ship == player.get_ship_id() && !IsNullID(dock.ship) && Pub.SpaceObj.GetType(target, ref type) == 0)
            {
                uint docking_target = 0;
                Pub.SpaceObj.GetDockingTarget(target, ref docking_target);
                if (((type & OBJ_STATION) != 0 && !IsNullID(dock.target) && docking_target == dock.target) ||
                    ((type & OBJ_DOCKING_RING) != 0 && target == dock.host))
                {
                    done = true;
                }
            }
            break;
        }
        }
        return true;
    }
}

public partial class Act_NagClamp
{
    public Act_NagClamp(MissionBase? mission) : base(mission)
    {
        clamp = false;
        unknown0D = true;
        unknown0E = true;
    }

    public override void read(INI_Reader ini)
    {
        clamp = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        for (StdMap<uint, NpcShip?>.Iterator it = mission!.npc_ships.begin(); it != mission.npc_ships.end(); ++it)
        {
            it.Value.second!.set_quiet(clamp);
        }
        mission.nags.quiet = clamp;
        return true;
    }
}

public partial class Act_NagDistLeaving
{
    public Act_NagDistLeaving(MissionBase? mission) : base(mission)
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        has_position = false;
        distance = NAG_DISTANCE;
        failure = 1;
        in_combat = false;
        out_of_combat = true;
    }

    public override void read(INI_Reader ini)
    {
        nag.id = CreateID(ini.get_value_string(0));
        @object = ini.get_value_string(1);
        target = ini.get_value_string(2);

        uint index = 3;
        if (CRuntime.StrICmp(target, "position") == 0)
        {
            float z = ini.get_value_float(5);
            float y = ini.get_value_float(4);
            float x = ini.get_value_float(3);
            position = new Vector(x, y, z);
            has_position = true;
            index = 6;
        }

        if (!ini.is_value_empty(index))
        {
            failure = ini.get_value_int(index);
        }

        if (!ini.is_value_empty(index + 1))
        {
            distance = ini.get_value_float(index + 1);
            if (distance == -1.0f)
            {
                distance = NAG_DISTANCE;
            }
        }

        ReadNagCombat(ini, index + 2, ref in_combat, ref out_of_combat);
    }

    public override bool execute()
    {
        if (FindPlayer(mission!.owner_client) == null)
        {
            return true;
        }

        SpaceNpc? npc = FindNagNpc(mission, @object);

        MissionDistNag nag_object = new MissionDistNag();
        nag_object.@object = CRuntime.StrICmp(@object, "none") != 0 ? mission.find_object_id(@object) : 0;
        SetNagSpeaker(nag_object, mission, npc);
        nag_object.mission = mission;

        if (target.Length == 0 || CRuntime.StrICmp(target, "position") == 0)
        {
            nag_object.@object = 0;
            nag_object.at_position = true;
            nag_object.target = 0;
        }
        else
        {
            nag_object.target = mission.find_object_id(target);
        }

        nag_object.distance = distance;
        nag_object.failure = failure;
        nag_object.in_combat = in_combat;
        nag_object.out_of_combat = out_of_combat;
        nag_object.has_position = has_position;
        if (has_position)
        {
            nag_object.position = position;
        }

        mission.nags.add(nag.id, nag_object);
        return true;
    }
}

public partial class Act_NagDistTowards
{
    public Act_NagDistTowards(MissionBase? mission) : base(mission)
    {
        distance = NAG_DISTANCE;
        failure = 1;
        position = new Vector(0.0f, 0.0f, 0.0f);
        in_combat = false;
        out_of_combat = true;
    }

    public override void read(INI_Reader ini)
    {
        bool to_object = CRuntime.StrICmp(ini.get_value_string(0), "OBJ") == 0;

        nag.id = CreateID(ini.get_value_string(1));
        @object = ini.get_value_string(2);

        if (to_object)
        {
            target = ini.get_value_string(3);

            if (!ini.is_value_empty(4))
            {
                failure = ini.get_value_int(4);
            }

            if (!ini.is_value_empty(5))
            {
                distance = ini.get_value_float(5);
                if (distance == -1.0f)
                {
                    distance = NAG_DISTANCE;
                }
            }

            ReadNagCombat(ini, 6, ref in_combat, ref out_of_combat);
        }
        else
        {
            float z = ini.get_value_float(5);
            float y = ini.get_value_float(4);
            float x = ini.get_value_float(3);
            position = new Vector(x, y, z);

            if (!ini.is_value_empty(6))
            {
                failure = ini.get_value_int(6);
            }

            if (!ini.is_value_empty(7))
            {
                distance = ini.get_value_float(7);
                if (distance == -1.0f)
                {
                    distance = NAG_DISTANCE;
                }
            }

            ReadNagCombat(ini, 8, ref in_combat, ref out_of_combat);
        }
    }

    public override bool execute()
    {
        if (FindPlayer(mission!.owner_client) == null)
        {
            return true;
        }

        SpaceNpc? npc = FindNagNpc(mission, @object);

        MissionDistNag nag_object = new MissionDistNag();
        nag_object.@object = CRuntime.StrICmp(@object, "none") != 0 ? mission.find_object_id(@object) : 0;
        SetNagSpeaker(nag_object, mission, npc);
        nag_object.mission = mission;
        nag_object.in_combat = in_combat;
        nag_object.out_of_combat = out_of_combat;
        nag_object.has_position = true;

        if (target.Length != 0)
        {
            Matrix3 orientation = default;
            nag_object.target = mission.find_object_id(target);
            Pub.SpaceObj.GetLocation(nag_object.target, ref nag_object.position, ref orientation);
        }
        else
        {
            nag_object.position = position;
            nag_object.target = 0;
        }

        nag_object.distance = distance;
        nag_object.failure = failure;
        mission.nags.add(nag.id, nag_object);
        return true;
    }
}

public partial class Act_NagGreet
{
    public Act_NagGreet(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        nag.id = CreateID(ini.get_value_string(0));
        @object = ini.get_value_string(1);
    }

    public override bool execute()
    {
        if (FindPlayer(mission!.owner_client) == null)
        {
            return true;
        }

        SpaceNpc? npc = FindNagNpc(mission, @object);

        MissionGreetNag greet = new MissionGreetNag();
        greet.@object = mission.find_object_id(@object);
        SetNagSpeaker(greet, mission, npc);

        if (!mission.nags.objects.insert(new StdPair<uint, MissionBaseObject?>(nag.id, greet)).second)
        {
            greet.Delete();
        }
        return true;
    }
}

public partial class Act_NagOff
{
    public Act_NagOff(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        nag.id = CreateID(ini.get_value_string(0));
    }

    public override bool execute()
    {
        StdMap<uint, MissionBaseObject?>.Iterator it = mission!.nags.objects.find(nag.id);
        if (it != mission.nags.objects.end())
        {
            it.Value.second?.Delete();
            mission.nags.objects.erase(it);
        }
        return true;
    }
}

internal static partial class Nags_cpp
{
    internal const float NAG_TIME = 20.0f;
    internal const float NAG_APPROACH = 900.0f;
    internal const int NAG_COUNT = 4;

    internal static SpaceNpc? FindNagNpc(MissionBase? mission, string @object)
    {
        if (CRuntime.StrICmp(@object, "none") == 0)
        {
            return null;
        }

        MissionShip? ship = mission!.find_msn_ship(@object);
        if (ship == null)
        {
            return null;
        }

        StdMap<uint, SpaceNpc>.Iterator it = mission.npcs.find(ship.npc_nickname.id);
        if (it == mission.npcs.end())
        {
            return null;
        }
        return it.Value.second;
    }

    internal static void SetNagSpeaker(MissionBaseObject? nag, MissionBase? mission, SpaceNpc? npc)
    {
        nag!.client = mission!.owner_client;
        nag.system = mission.owner_player!.get_system()!.get_id();
        nag.costume = npc != null ? npc.costume : null;
        nag.voice = npc != null ? npc.voice : 0;
        nag.name = npc != null ? npc.individual_name : 1;
    }

    internal static void ReadNagCombat(INI_Reader ini, uint index, ref bool in_combat, ref bool out_of_combat)
    {
        if (ini.is_value_empty(index))
        {
            return;
        }

        string? value = ini.get_value_string(index);
        if (CRuntime.StrICmp(value, "NAG_IN_COMBAT") == 0)
        {
            in_combat = true;
            out_of_combat = false;
        }
        else if (CRuntime.StrICmp(value, "NAG_OUT_OF_COMBAT") == 0)
        {
            in_combat = false;
            out_of_combat = true;
        }
        else if (CRuntime.StrICmp(value, "NAG_ALWAYS") == 0)
        {
            in_combat = true;
            out_of_combat = true;
        }
    }
}
