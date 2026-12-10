
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ConditionsSpace_cpp;

public partial class Cnd_CargoScanned
{
    public override void read(INI_Reader ini)
    {
        if (!ini.is_value_empty(0) && !ini.is_value_empty(1))
        {
            scanner = ini.get_value_string(0);
            scanned = ini.get_value_string(1);
        }
    }

    public override void activate()
    {
        if (CRuntime.StrCmp(scanner, "none") != 0)
        {
            scanner_id = mission.find_ship_id(scanner);
        }
        if (CRuntime.StrCmp(scanned, "none") != 0)
        {
            scanned_id = mission.find_ship_id(scanned);
        }
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        bool missing = false;

        if (CRuntime.StrCmp(scanner, "none") != 0 && IsNullID(scanner_id))
        {
            scanner_id = mission.find_ship_id(scanner);
            if (IsNullID(scanner_id))
            {
                missing = true;
            }
        }

        if (CRuntime.StrCmp(scanned, "none") != 0 && IsNullID(scanned_id))
        {
            scanned_id = mission.find_ship_id(scanned);
            if (IsNullID(scanned_id))
            {
                return false;
            }
        }

        if (missing || IsNullID(scanner_id))
        {
            return false;
        }

        ControllerArgPair ids = (ControllerArgPair)data;

        if (!IsNullID(scanned_id))
        {
            return scanner_id == ids.arg1 && scanned_id == ids.arg2;
        }
        return scanner_id == ids.arg1;
    }
}

public partial class Cnd_Destroyed
{
    public override void read(INI_Reader ini)
    {
        @object.id = CreateID(ini.get_value_string(0));

        if (!ini.is_value_empty(1) && ini.get_value_int(1) >= -1)
        {
            expected = ini.get_value_int(1);
        }

        if (!ini.is_value_empty(2))
        {
            string? how = ini.get_value_string(2);

            if (CRuntime.StrICmp(how, "EXPLODE") == 0)
            {
                kind = (int)FUSE;
            }
            else if (CRuntime.StrICmp(how, "SILENT") == 0)
            {
                kind = (int)VANISH;
            }
            else if (CRuntime.StrICmp(how, "ALL") == 0)
            {
                kind = 999;
            }
            else if (CRuntime.StrICmp(how, "ALL_IGNORE_LANDING") == 0)
            {
                kind = 998;
            }
        }

        if (!ini.is_value_empty(3))
        {
            killer = ini.get_value_string(3);
        }
    }

    public override void activate()
    {
        count = 0;
        if (killer.Length != 0)
        {
            killer_id = mission.find_ship_id(killer);
        }
    }

    public override bool test(int @event, object? data)
    {
        ObjectDestroyedMessage? destroyed = (ObjectDestroyedMessage?)data;

        if (data == null || FindPlayer(mission.owner_client) == null)
        {
            return false;
        }

        if (!((int)destroyed.type == kind || kind == 999 ||
            (mission.owner_player.ship != null && kind == 998)))
        {
            return false;
        }

        if (!mission.has_label(destroyed.@object, @object.id))
        {
            return false;
        }

        if (killer.Length != 0 && IsNullID(killer_id))
        {
            killer_id = mission.find_ship_id(killer);
        }

        if (!Matches(destroyed.killer, killer_id))
        {
            return false;
        }

        if (expected == -1)
        {
            return mission.label_objects.count(@object.id) <= 1;
        }
        return ++count == expected;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_Destroyed = %d\n", count);
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_Destroyed"))
            {
                count = ini.get_value_int(0);
            }
        }
    }
}

public partial class Cnd_HealthDec
{
    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        health = ini.get_value_float(1);
        if (!ini.is_value_empty(2))
        {
            attacker = ini.get_value_string(2);
        }
    }

    public override void activate()
    {
        if (@object.Length != 0)
        {
            object_id = mission.find_object_id(@object);
        }
        if (attacker.Length != 0)
        {
            attacker_id = mission.find_object_id(attacker);
        }
    }

    public override bool test(int @event, object? data)
    {
        if (data != null)
        {
            DamageMessage damage = (DamageMessage)data;
            bool missing = false;

            if (IsNullID(object_id) && @object.Length != 0)
            {
                object_id = mission.find_object_id(@object);
                if (IsNullID(object_id))
                {
                    missing = true;
                }
            }

            if (IsNullID(attacker_id) && attacker.Length != 0)
            {
                attacker_id = mission.find_object_id(attacker);
                if (IsNullID(attacker_id))
                {
                    missing = true;
                }
            }

            return !missing && object_id == damage.@object && damage.equipType == 0 && damage.groupType == 0 &&
                damage.relativeHealth <= health && (attacker.Length == 0 || attacker_id == damage.inflictor);
        }

        if (@object.Length != 0 && attacker.Length == 0 && FindPlayer(mission.owner_client) != null && mission.owner_player.ship != null)
        {
            object_id = mission.find_object_id(@object);
            if (!IsNullID(object_id))
            {
                float relative = 0.0f;

                Pub.SpaceObj.GetRelativeHealth(object_id, ref relative);
                return relative <= health;
            }
        }
        return false;
    }
}

public partial class Cnd_ProjHit
{
    public override void read(INI_Reader ini)
    {
        target = ini.get_value_string(0);
        hits = ini.get_value_int(1);
        if (!ini.is_value_empty(2))
        {
            source = ini.get_value_string(2);
        }
    }

    public override void activate()
    {
        target_id = mission.find_object_id(target);
        if (source.Length != 0)
        {
            source_id = mission.find_object_id(source);
        }
        count = 0;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        DamageMessage hit = (DamageMessage)data;

        if (IsNullID(target_id))
        {
            target_id = mission.find_object_id(target);
        }
        if (source.Length != 0 && IsNullID(source_id))
        {
            source_id = mission.find_object_id(source);
        }

        return !IsNullID(target_id) && hit.@object == target_id && Matches(hit.inflictor, source_id) && ++count >= hits;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_ProjHit = %d\n", count);
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_ProjHit"))
            {
                count = ini.get_value_int(0);
            }
        }
    }
}

public partial class Cnd_ProjHitShipToLbl
{
    public override void read(INI_Reader ini)
    {
        label.id = CreateID(ini.get_value_string(0));
        hits = ini.get_value_int(1);
        if (!ini.is_value_empty(2))
        {
            source = ini.get_value_string(2);
        }
    }

    public override void activate()
    {
        if (source.Length != 0)
        {
            source_id = mission.find_object_id(source);
        }
        count = 0;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        DamageMessage hit = (DamageMessage)data;

        if (source.Length != 0)
        {
            source_id = mission.find_object_id(source);
        }

        if (!mission.has_label(hit.@object, label.id))
        {
            return false;
        }

        return Matches(hit.inflictor, source_id) && ++count >= hits;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_ProjHitShipToLbl = %d\n", count);
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_ProjHitShipToLbl"))
            {
                count = ini.get_value_int(0);
            }
        }
    }
}

public partial class Cnd_LootAcquired
{
    public override void read(INI_Reader ini)
    {
        loot.id = CreateID(ini.get_value_string(0));
        ship = ini.get_value_string(1);
        if (!ini.is_value_empty(2))
        {
            amount = ini.get_value_int(2);
        }
    }

    public override void activate()
    {
        count = 0;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        TractoredMessage acquired = (TractoredMessage)data;
        uint ship_id = mission.find_ship_id(ship);

        if (mission.has_label(acquired.loot, loot.id) && ship_id == acquired.ship)
        {
            count++;
        }

        return (ship_id == acquired.ship && amount == -1 && count == mission.label_objects.count(loot.id)) ||
            amount == count;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_LootAcquired = %d\n", count);
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_LootAcquired"))
            {
                count = ini.get_value_int(0);
            }
        }
    }
}

public partial class Cnd_CommComplete
{
    public override void read(INI_Reader ini)
    {
        comm = Pub.GetNicknameId(ini.get_value_string(0));
        if (!ini.is_value_empty(1))
        {
            sender = ini.get_value_string(1);
        }
    }

    public override void activate()
    {
        if (sender.Length != 0)
        {
            sender_id = mission.find_ship_id(sender);
        }
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        CommCompleteMessage done = (CommCompleteMessage)data;

        if (sender.Length == 0)
        {
            return done.arg3 == comm;
        }

        sender_id = mission.find_ship_id(sender);
        return !IsNullID(sender_id) && done.arg3 == comm && done.arg1 == sender_id;
    }
}

public partial class Cnd_PlayerManeuver
{
    public override void read(INI_Reader ini)
    {
        maneuver = BehaviorTypes.get_behavior_id(ini.get_value_string(0));

        if (!ini.is_value_empty(1))
        {
            target = ini.get_value_string(1);
            if (target.IndexOf("inverse", global::System.StringComparison.Ordinal) >= 0)
            {
                inverse = true;
            }
        }
    }

    public override void activate()
    {
        if (target.Length != 0)
        {
            target_id = mission.find_ship_id(target);
        }
    }

    public override bool test(int @event, object? data)
    {
        bool result = false;

        if (FindPlayer(mission.owner_client) != null)
        {
            uint ship = mission.owner_player.get_ship_id();
            int behavior = Pub.AI.get_behavior_id(ship);
            uint targeted = 0;

            Pub.SpaceObj.GetTarget(ship, ref targeted);
            if (behavior == maneuver)
            {
                if (behavior == BEHAVIOR_FORMATION)
                {
                    PlayerShip? player = mission.owner_player.ship;
                    NpcShip? other = mission.find_ship(targeted);

                    if (other != null && player != null && other.leader == player.leader)
                    {
                        result = true;
                    }
                }
                else if (target_id == 0 || targeted == target_id)
                {
                    result = true;
                }
            }
        }

        return inverse ? !result : result;
    }
}

public partial class Cnd_PlayerLaunch
{
    public override bool test(int @event, object? data)
    {
        return data != null && ((PlayerLaunchMessage)data).client == mission.owner_client;
    }
}

public partial class Cnd_LaunchComplete
{
    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        if (!ini.is_value_empty(1))
        {
            @base = ini.get_value_string(1);
            base_id = Pub.GetNicknameId(@base);
        }
    }

    public override void activate()
    {
        ship_id = mission.find_ship_id(ship);
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        ShipEventMessage launch = (ShipEventMessage)data;

        if (IsNullID(ship_id))
        {
            ship_id = mission.find_ship_id(ship);
        }

        return !IsNullID(ship_id) && launch.ship == ship_id && Matches(launch.param, base_id);
    }
}

public partial class Cnd_JumpgateAct
{
    public override void read(INI_Reader ini)
    {
        gate = ini.get_value_string(0);
        gate_id = Pub.GetNicknameId(gate);
    }

    public override bool test(int @event, object? data)
    {
        return data != null && (uint)data == gate_id;
    }
}

public partial class Cnd_JumpInComplete
{
    public override void read(INI_Reader ini)
    {
        ReadSystem(ini.get_value_string(0), ref system);
    }

    public override bool test(int @event, object? data)
    {
        ShipEventMessage? jump = (ShipEventMessage?)data;

        return jump != null && Matches(jump.param, system) && FindPlayer(mission.owner_client) != null &&
            jump.ship == mission.owner_player.get_ship_id();
    }
}

public partial class Cnd_SpaceEnter
{
    public override void read(INI_Reader ini)
    {
        string name = Text.Fit(ini.get_value_string(0), 63);

        if (!ini.is_value_empty(0) && CRuntime.StrCmp(name, "no_params") != 0)
        {
            Pub.GetSystemID(ref system, ini.get_value_string(0));
        }
    }

    public override bool test(int @event, object? data)
    {
        return data != null && Matches(((PlayerLaunchedMessage)data).system, system);
    }
}

public partial class Cnd_SpaceExit
{
    public override void read(INI_Reader ini)
    {
        string name = Text.Fit(ini.get_value_string(0), 63);

        if (!ini.is_value_empty(0) && CRuntime.StrCmp(name, "no_params") != 0)
        {
            Pub.GetSystemID(ref system, ini.get_value_string(0));
        }
    }

    public override bool test(int @event, object? data)
    {
        return data != null && Matches(((ShipDestroyedMessage)data).system, system);
    }
}

public partial class Cnd_SystemEnter
{
    public override void read(INI_Reader ini)
    {
        ReadSystem(ini.get_value_string(0), ref system);

        if (!ini.is_value_empty(1))
        {
            ReadSystem(ini.get_value_string(1), ref from_system);
        }
    }

    public override bool test(int @event, object? data)
    {
        if (data != null)
        {
            SystemEnterMessage enter = (SystemEnterMessage)data;

            return Matches(enter.system, system) && Matches(enter.fromSystem, from_system);
        }
        return mission.owner_player.get_system_id() == system;
    }
}

public partial class Cnd_SystemExit
{
    public override void read(INI_Reader ini)
    {
        ReadSystem(ini.get_value_string(0), ref system);

        if (!ini.is_value_empty(1))
        {
            ReadSystem(ini.get_value_string(1), ref to_system);
        }
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        SystemExitMessage exit = (SystemExitMessage)data;

        return Matches(exit.system, system) && Matches(exit.toSystem, to_system);
    }
}

public partial class Cnd_TLEntered
{
    public Cnd_TLEntered(MissionBase? mission) : base(mission)
    {
        ship = "";
        ring = "";
        other_ring = "";
        ship_id = 0;
        ring_id = 0;
        other_ring_id = 0;
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        ring = ini.get_value_string(1);
        other_ring = ini.get_value_string(2);
        ring_id = Pub.GetNicknameId(ring);
        other_ring_id = Pub.GetNicknameId(other_ring);
    }

    public override void activate()
    {
        ship_id = mission.find_ship_id(ship);
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        TradelaneMessage lane = (TradelaneMessage)data;

        ship_id = mission.find_ship_id(ship);
        return !IsNullID(ship_id) && lane.ship == ship_id && lane.ring1 == ring_id && lane.ring2 == other_ring_id;
    }
}

public partial class Cnd_TLExited
{
    public Cnd_TLExited(MissionBase? mission) : base(mission)
    {
        ship = "";
        ring = "";
        ship_id = 0;
        other_ring_id = 0;
        ring_id = 0;
    }

    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        ring = ini.get_value_string(1);
        if (CRuntime.StrICmp(ring, "ANY") != 0)
        {
            ring_id = Pub.GetNicknameId(ring);
        }

        if (!ini.is_value_empty(2))
        {
            other_ring = ini.get_value_string(2);
            other_ring_id = Pub.GetNicknameId(other_ring);
        }
    }

    public override void activate()
    {
        ship_id = mission.find_ship_id(ship);
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        TradelaneMessage lane = (TradelaneMessage)data;

        ship_id = mission.find_ship_id(ship);
        return !IsNullID(ship_id) && lane.ship == ship_id && Matches(lane.ring2, ring_id) &&
            Matches(lane.ring1, other_ring_id);
    }
}

public partial class Cnd_NPCSystemEnter
{
    public Cnd_NPCSystemEnter(MissionBase? mission) : base(mission)
    {
        system = 0;
        any = false;
        waiting = false;
        start = 0.0f;
        elapsed = 0.0f;
        delay = 0.0f;
        same_system = false;
    }

    public override void read(INI_Reader ini)
    {
        if (CRuntime.StrICmp(ini.get_value_string(0), "ANY") == 0)
        {
            any = true;
        }
        else
        {
            Pub.GetSystemID(ref system, ini.get_value_string(0));
        }

        for (int i = 1; !ini.is_value_empty((uint)i) && i < 50; i++)
        {
            if (CRuntime.StrICmp(ini.get_value_string((uint)i), PLAYER_NICKNAME) != 0)
            {
                npcs.push_back(new CndNpcEntry(ini.get_value_string((uint)i)));
            }
        }
        npcs.push_back(new CndNpcEntry(PLAYER_NICKNAME));
    }

    public override void activate()
    {
        tracked.CopyFromDeep(npcs);
    }

    public override bool test(int @event, object? data)
    {
        bool result = false;

        if (@event == CONTENT_MSG_SHIP_SYSTEM_ENTER)
        {
            ShipSystemEnterEvent? jump = (ShipSystemEnterEvent?)data;

            result = true;
            for (StdList<CndNpcEntry>.Iterator it = tracked.begin(); it != tracked.end();)
            {
                uint ship = mission.find_ship_id(it.Value.name);

                if (!IsNullID(ship))
                {
                    if (ship == jump.ship)
                    {
                        if (!IsNullID(jump.system) && (jump.system == system || any))
                        {
                            it.Value.system = jump.system;
                        }
                        else
                        {
                            result = false;
                        }
                    }
                    else if (it.Value.system != jump.system)
                    {
                        result = false;
                    }
                }
                else if (expected.empty())
                {
                    it = tracked.erase(it);
                    continue;
                }
                else
                {
                    result = false;
                }
                ++it;
            }

            if (result && FindPlayer(mission.owner_client) != null && mission.owner_player.ship != null &&
                mission.owner_player.ship.get_id() == jump.ship && !IsNullID(jump.gate))
            {
                uint type = 0;

                Pub.SpaceObj.GetType(jump.gate, ref type);
                if ((type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0)
                {
                    waiting = true;
                    start = mission.script_time;
                    elapsed = 0.0f;
                    delay = 10.0f;
                    result = false;
                }
            }
        }
        else if (@event == CONTENT_MSG_NPC_CREATED)
        {
            if (!expected.empty() && (mission.owner_player.get_system_id() == system || any))
            {
                NpcShip? created = (NpcShip?)data;

                for (StdList<CndNpcEntry>.Iterator it = expected.begin(); it != expected.end(); ++it)
                {
                    if (CRuntime.StrCmp(created.nickname, it.Value.name) == 0)
                    {
                        expected.erase(it);
                        break;
                    }
                }

                if (expected.empty() || (expected.size() == 1 && CRuntime.StrCmp(expected.front().name, PLAYER_NICKNAME) == 0))
                {
                    expected.clear();
                    waiting = true;
                    start = mission.script_time;
                    elapsed = 0.0f;
                    delay = 2.0f;
                }
            }
        }
        else if (@event == (int)CONTROLLER_MSG_HEARTBEAT && waiting)
        {
            elapsed = mission.script_time - start;
            if (elapsed >= delay)
            {
                result = true;
            }
        }
        return result;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_NPCSystemEnter = ");
        foreach (CndNpcEntry npc in tracked)
        {
            CFile.fprintf(file!, "%s,%u, ", npc.name, npc.system);
        }
    }

    public override void load(INI_Reader ini)
    {
        uint first = 0;

        same_system = true;
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_NPCSystemEnter"))
            {
                tracked.clear();

                for (int i = 0; !ini.is_value_empty((uint)i) && i < 50; i += 2)
                {
                    CndNpcEntry entry = new(ini.get_value_string((uint)i));

                    entry.system = (uint)ini.get_value_int((uint)(i + 1));
                    tracked.push_back(entry);

                    if (IsNullID(first))
                    {
                        first = (uint)ini.get_value_int((uint)(i + 1));
                    }
                    if (first != (uint)ini.get_value_int((uint)(i + 1)))
                    {
                        same_system = false;
                    }
                }
                expected.CopyFromDeep(tracked);
            }
        }
    }
}

public partial class Cnd_NPCSystemExit
{
    public Cnd_NPCSystemExit(MissionBase? mission) : base(mission)
    {
        system = 0;
        any = false;
    }

    public override void read(INI_Reader ini)
    {
        if (CRuntime.StrICmp(ini.get_value_string(0), "ANY") == 0)
        {
            any = true;
        }
        else
        {
            Pub.GetSystemID(ref system, ini.get_value_string(0));
        }

        for (int i = 1; !ini.is_value_empty((uint)i) && i < 50; i++)
        {
            npcs.push_back(new CndNpcEntry(ini.get_value_string((uint)i)));
        }
    }

    public override void activate()
    {
        tracked.CopyFromDeep(npcs);
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        ShipSystemMessage exit = (ShipSystemMessage)data;
        bool result = true;

        for (StdList<CndNpcEntry>.Iterator it = tracked.begin(); it != tracked.end();)
        {
            uint ship = mission.find_ship_id(it.Value.name);

            if (!IsNullID(ship))
            {
                for (StdList<CndNpcEntry>.Iterator met = expected.begin(); met != expected.end(); ++met)
                {
                    if (CRuntime.StrCmp(it.Value.name, met.Value.name) == 0)
                    {
                        expected.erase(met);
                        break;
                    }
                }

                if (ship == exit.ship)
                {
                    if (!IsNullID(exit.system) && (exit.system == system || any))
                    {
                        it.Value.system = exit.system;
                    }
                }
                else if (it.Value.system != exit.system)
                {
                    result = false;
                }
                ++it;
            }
            else if (expected.empty())
            {
                it = tracked.erase(it);
            }
            else
            {
                result = false;
                ++it;
            }
        }
        return result;
    }

    public override void save(CFile? file)
    {
        CFile.fprintf(file!, "Cnd_NPCSystemExit = ");
        foreach (CndNpcEntry npc in tracked)
        {
            CFile.fprintf(file!, "%s,%u, ", npc.name, npc.system);
        }
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_NPCSystemExit"))
            {
                tracked.clear();

                for (int i = 0; i < 50; i += 2)
                {
                    string? name = ini.get_value_string((uint)i);
                    if (name == null || name.Length == 0)
                    {
                        break;
                    }

                    CndNpcEntry entry = new(name);

                    entry.system = (uint)ini.get_value_int((uint)(i + 1));
                    tracked.push_back(entry);
                }
                expected.CopyFromDeep(tracked);
            }
        }
    }
}

public partial class Cnd_EncLaunched
{
    public override void read(INI_Reader ini)
    {
        encounter.id = CreateID(ini.get_value_string(0));
    }

    public override bool test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        foreach (uint launched in (StdList<uint>)data)
        {
            if (launched == encounter.id)
            {
                return true;
            }
        }
        return false;
    }
}

internal static partial class ConditionsSpace_cpp
{
    internal static void ReadSystem(string? name, ref uint system)
    {
        if (CRuntime.StrICmp(name, "ANY") != 0)
        {
            Pub.GetSystemID(ref system, name);
        }
    }

    internal static bool Matches(uint id, uint expected)
    {
        return IsNullID(expected) || id == expected;
    }
}
