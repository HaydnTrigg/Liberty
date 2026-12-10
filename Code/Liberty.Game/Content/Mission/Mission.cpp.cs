
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Mission_cpp;

public partial class Mission
{
    public Mission(uint id, Pub.Controller.CreateParms? parms)
    {
        this.id = id;
        owner_player = null;
        owner_client = 0;
        reward = 0;
        heartbeat = HEARTBEAT_INTERVAL;
        at_save_point = false;
        ended = false;
        jump_system = 0;
        jump_gate = 0;
        jumpers_waiting = false;
        jump_in_timer = -1.0f;
        mission_type = 7;
        destroyed = false;
        resend_timer = 0.0f;
        unknown88 = 0;
        jump_in_delay = 3;

        _ = parms;

        Pub.Controller.SetHeartbeatInterval(this.id, HEARTBEAT_INTERVAL);
    }

    protected override void Destruct()
    {
        foreach (MissionRandomEncounter encounter in random_encounters)
        {
            encounter.Delete();
        }
        random_encounters.clear();

        for (MissionPlayer? player = first_player(); player != null; player = first_player())
        {
            remove_player_id(player.id);
        }

        foreach (MissionOwnedObject owned in jumpers)
        {
            if (owned.@object != null && owned.owned != 0)
            {
                owned.@object.Delete();
                owned.@object = null;
                owned.owned = 0;
            }
        }

        foreach (MissionFormation formation in stored_formations)
        {
            formation.Delete();
        }
        foreach (StdPair<uint, RefList> behaviors in meta_behaviors)
        {
            behaviors.second.Delete();
        }
        foreach (StdPair<uint, RefList> objects in obj_lists)
        {
            objects.second.Delete();
        }
        foreach (MissionSolar solar in solars)
        {
            solar.Delete();
        }
        foreach (MissionFormation formation in formations)
        {
            formation.Delete();
        }
        foreach (MissionStoredEncounter encounter in stored_encounters)
        {
            encounter.Delete();
        }
        mission_offer.Delete();
        mission_title.Delete();

        base.Destruct();
    }

    public override void handle_message(int message, object? data)
    {
        if (destroyed)
        {
            return;
        }

        if (!ended)
        {
            on_message(message, data);
        }
        if (ended)
        {
            Pub.Controller.Destroy(id);
            destroyed = true;
        }
    }

    public virtual void on_message(int message, object? data)
    {
        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        if (message != (int)CONTROLLER_MSG_LOGOUT && message != (int)CONTROLLER_MSG_GROUP_MEMBER_REMOVED)
        {
            update_wings(message, data);
        }

        switch (message)
        {
        case (int)CONTROLLER_MSG_GROUP_MEMBER_ADDED:
        {
            uint client = (uint)data!;
            if (FindPlayer(owner_client) != null && owner_player!.is_group_member(client))
            {
                FindPlayer(client)!.set_mission(id, owner_client, false, 0);
            }
            break;
        }

        case (int)CONTROLLER_MSG_LOGOUT:
        case (int)CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
        {
            uint client = (uint)data!;
            remove_player_id(client);
            EraseClient(docked_clients, client);
            on_player_left(client);
            break;
        }

        case (int)CONTROLLER_MSG_WRITE_SAVE:
        {
            ContentSaveData save_data = (ContentSaveData)data!;
            if (FindPlayer(owner_client) != null && save_data.client == owner_client && Pub.SinglePlayer() && !at_save_point)
            {
                if (owner_player!.ship != null)
                {
                    store_objects();
                }
                save(save_data.file);
                save_random_encounters(save_data.file);
            }
            break;
        }

        case (int)CONTROLLER_MSG_CHARACTER_LOADED:
        {
            ContentLoadData load_data = (ContentLoadData)data!;
            if (FindPlayer(owner_client) != null && load_data.client == owner_client)
            {
                INI_Reader.State state = new();
                load_data.ini!.get_state(state);
                load_data.ini.reset();
                load(load_data.ini);
                load_data.ini.set_state(state);
            }
            break;
        }

        case (int)CONTROLLER_MSG_PLAYER_LAUNCH:
            if (Pub.SinglePlayer() && ((PlayerLaunchMessage)data!).client == owner_client)
            {
                foreach (string name in stored_solars)
                {
                    spawn_solar(name, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Transform>());
                }
                stored_solars.clear();
            }
            break;

        case (int)CONTROLLER_MSG_HEARTBEAT:
            update_jumpers((float)data!);
            break;

        case (int)CONTROLLER_MSG_SHIP_JUMPED:
            on_jump_gate(((ShipJumpedMessage)data!).ship);
            break;

        case (int)CONTROLLER_MSG_JUMP_IN_COMPLETE:
            if (jumpers_waiting)
            {
                jump_in_timer = 0.0f;
            }
            break;

        case (int)CONTROLLER_MSG_DOCKED:
        {
            MPlayer? player = FindPlayerByShip(((DockedMessage)data!).ship);
            if (player != null)
            {
                docked_clients.push_back(player.get_client());
            }
            break;
        }

        case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
        {
            PlayerLaunchedMessage launched = (PlayerLaunchedMessage)data!;
            EraseClient(docked_clients, launched.client);
            on_launch(launched);
            break;
        }

        case (int)CONTROLLER_MSG_ABORT_MISSION:
            if (((ControllerArgPair)data!).arg1 == owner_client && FindPlayer(owner_client) != null &&
                owner_player!.get_mission() == id)
            {
                fail();
            }
            break;

        case (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
            if (Pub.SinglePlayer() && ((ShipDestroyedMessage)data!).client == owner_client)
            {
                store_objects();
            }
            break;

        case (int)CONTROLLER_MSG_SYSTEM_ENTER:
            on_player_jumped((SystemEnterMessage)data!);
            break;

        case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            on_object_destroyed((ObjectDestroyedMessage)data!);
            break;

        case CONTENT_MSG_SHIP_TARGET:
            if (((ShipTargetMessage)data!).unknown04 == 0)
            {
                fail();
            }
            break;

        case CONTENT_MSG_NPC_CREATED:
            on_npc_created((NpcShip?)data);
            break;

        case CONTENT_MSG_NEW_LEADER:
            on_new_leader((NpcShip?[])data!);
            break;
        }

        if (FindPlayer(owner_client) != null && owner_player!.get_mission() == id)
        {
            update_objective_resend(message, data);
        }
    }

    public void on_player_left(uint client)
    {
        if (owner_client == client)
        {
            if (fail_on_owner_left())
            {
                fail();
                set_client(0);
            }
            else
            {
                MissionPlayer? player = first_player();
                set_client(player != null ? player.id : 0);
            }
        }
        else if (FindPlayer(owner_client) != null && owner_player!.is_group_member(client) && fail_on_member_left((int)client))
        {
            fail();
            set_client(0);
        }

        if (owner_player == null)
        {
            ended = true;
        }
    }

    public void on_launch(PlayerLaunchedMessage message)
    {
        if (message.client != owner_client || !Pub.SinglePlayer())
        {
            return;
        }

        bool keep_hit_points = true;
        if (!IsNullID(message.dockObject))
        {
            uint type = 0;
            Pub.SpaceObj.GetType(message.dockObject, ref type);
            if ((type & OBJ_DOCKING_RING) != 0 || (type & OBJ_STATION) != 0)
            {
                keep_hit_points = false;
            }
        }
        restore_objects(keep_hit_points);
        apply_vibes();
    }

    public void on_object_destroyed(ObjectDestroyedMessage message)
    {
        NpcShip? npc = find_ship(message.@object);
        if (npc != null)
        {
            MissionShip? record = find_msn_ship(npc.nickname);
            if (record != null)
            {
                record.jumper = record.original_jump_flag;
            }
        }

        remove_owned_ship(message.@object);
        remove_from_groups(message.@object);

        if (Pub.SinglePlayer() && FindPlayer(owner_client) != null)
        {
            SystemInfo? system = owner_player!.get_system();
            if (system != null)
            {
                system.remove_solar(message.@object);
            }
        }

        StdMap<uint, NpcShip?>.Iterator ship = npc_ships.find(message.@object);
        if (ship != npc_ships.end())
        {
            if (IsNullID(message.system) && ship.Value.second != null)
            {
                ship.Value.second.Delete();
            }
            npc_ships.erase(ship);
        }
        else if (find_solar(message.@object) is MissionSolar solar)
        {
            solar.state = 2;
            solar.id = 0;
        }
        else if (find_loot(message.@object) is MissionLoot loot)
        {
            loot.state = 2;
            loot.id = 0;
        }

        for (StdMultiMap<uint, uint>.Iterator label = label_objects.begin(); label != label_objects.end();)
        {
            if (label.Value.second == message.@object)
            {
                label = label_objects.erase(label);
            }
            else
            {
                ++label;
            }
        }

        if (is_docked_client(message.ownerPlayer) || FindPlayer(owner_client) == null)
        {
            return;
        }

        uint own_ship = owner_player!.ship != null ? owner_player.ship.id : 0;
        bool own_ship_lost = owner_client == message.ownerPlayer && own_ship == message.@object;
        if (own_ship_lost && fail_on_ship_lost())
        {
            fail();
        }
        else if (owner_player.is_group_member(message.ownerPlayer) && fail_on_member_ship_lost((int)message.ownerPlayer))
        {
            fail();
        }
        else if (own_ship_lost && owner_player.get_group_size() == 1 && fail_on_solo_ship_lost())
        {
            fail();
        }
    }

    public void on_npc_created(NpcShip? npc)
    {
        if (npc!.controller != id || FindPlayer(owner_client) == null)
        {
            return;
        }

        if (Std.find(marked_objects.begin(), marked_objects.end(), npc.nickname) != marked_objects.end())
        {
            Pub.Player.MarkObj(owner_client, npc.get_id(), 1);
        }

        MissionShip? record = find_msn_ship(npc.nickname);
        if (record != null && record.jumper)
        {
            jumpers.push_back(new MissionOwnedObject(npc));
        }

        add_to_wing(npc);

        foreach (uint label in npc.labels)
        {
            label_objects.insert(new StdPair<uint, uint>(label, npc.get_id()));
        }
    }

    public void on_new_leader(NpcShip?[] leaders)
    {
        if (leaders[1]!.controller != id)
        {
            return;
        }

        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            MissionPlayer? player = it.Value.second;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective? objective in player.objectives)
            {
                if (!objective!.hidden && objective.get_type() == 4)
                {
                    uint target = find_object_id(((RepInstObjective)objective).@object);
                    if (!IsNullID(target) && target == leaders[0]!.id)
                    {
                        update_objectives();
                        break;
                    }
                }
            }
        }
    }

    public virtual void update_objective_resend(int message, object? data)
    {
        switch (message)
        {
        case (int)CONTROLLER_MSG_BASE_EXIT:
            if (((ControllerArgs)data!).client == owner_client && !IsNullID(owner_client))
            {
                s_resend_objectives = false;
            }
            break;

        case (int)CONTROLLER_MSG_HEARTBEAT:
            if (s_resend_objectives)
            {
                resend_timer += (float)data!;
                if (resend_timer >= OBJECTIVE_RESEND_TIME)
                {
                    for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
                    {
                        MissionPlayer? player = find_player(it.Value.first);
                        if (player != null)
                        {
                            player.set_resending(true);
                            player.send_objectives();
                            player.set_resending(false);
                        }
                    }
                }
            }
            break;

        case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
            if (((PlayerLaunchedMessage)data!).client == owner_client && !IsNullID(owner_client))
            {
                s_resend_objectives = true;
            }
            break;
        }
    }

    public virtual void set_client(uint client)
    {
        owner_client = client;
        owner_player = FindPlayer(client);
    }

    public virtual void end_mission()
    {
        for (MissionPlayer? player = first_player(); player != null; player = first_player())
        {
            remove_player_id(player.id);
        }

        mission_title.clear();
        mission_offer.clear();

        npcs.clear();
        npc_ships.clear();
        foreach (MissionFormation formation in formations)
        {
            formation.Delete();
        }
        formations.clear();
        foreach (StdPair<uint, RefList> objects in obj_lists)
        {
            objects.second.Delete();
        }
        obj_lists.clear();
        foreach (StdPair<uint, RefList> behaviors in meta_behaviors)
        {
            behaviors.second.Delete();
        }
        meta_behaviors.clear();
        foreach (MissionSolar solar in solars)
        {
            solar.Delete();
        }
        solars.clear();
        foreach (MissionRandomEncounter encounter in random_encounters)
        {
            encounter.Delete();
        }
        random_encounters.clear();

        ended = true;
    }

    public virtual void succeed()
    {
        MPlayer? owner = FindPlayer(owner_client);
        if (owner == null)
        {
            end_mission();
            return;
        }

        owner.reward_group((int)((uint)reward / owner.get_group_size()));

        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            it.Value.second!.clear_objectives();
            it.Value.second.send_objectives();
        }

        end_mission();
        owner.end_mission(id, MISSION_SUCCEEDED, true);
    }

    public virtual void fail()
    {
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            it.Value.second!.clear_objectives();
            it.Value.second.send_objectives();
        }

        MPlayer? owner = FindPlayer(owner_client);
        if (owner != null && owner.get_mission() == id)
        {
            end_mission();
            owner.end_mission(id, MISSION_FAILED, true);
        }
        else
        {
            end_mission();
        }
    }

    public virtual MissionPlayer? get_player(uint id)
    {
        StdMap<uint, MissionPlayer?>.Iterator it = players.find(id);
        if (it != players.end())
        {
            return it.Value.second;
        }

        MPlayer? record = FindPlayer(id);
        if (record == null || (!Pub.SinglePlayer() && record.get_system() == null))
        {
            return null;
        }

        MissionPlayer player = new(id, this);
        players.insert(new StdPair<uint, MissionPlayer?>(id, player));
        return player;
    }

    public virtual MissionPlayer? find_player(uint id)
    {
        StdMap<uint, MissionPlayer?>.Iterator it = players.find(id);
        return it != players.end() ? it.Value.second : null;
    }

    public virtual MissionPlayer? first_player()
    {
        StdMap<uint, MissionPlayer?>.Iterator it = players.begin();
        return it != players.end() ? it.Value.second : null;
    }

    public virtual void remove_player_id(uint id)
    {
        remove_player(find_player(id));
    }

    public virtual void remove_player(MissionPlayer? player)
    {
        if (player == null)
        {
            return;
        }

        player.objectives.delete_all();
        player.send_objectives();
        players.erase(player.id);
        player.Delete();
    }

    public bool show_objective(in ID_String objective, bool show)
    {
        bool found = false;
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            MissionPlayer? player = it.Value.second;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective? shown in player.objectives)
            {
                if (objective.id == shown!.id.id)
                {
                    shown.hidden = !show;
                    found = true;
                    break;
                }
            }
        }
        return found;
    }

    public void set_objective_state(in ID_String objective, int state)
    {
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            MissionPlayer? player = it.Value.second;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective? shown in player.objectives)
            {
                if (objective.id == shown!.id.id)
                {
                    shown.objective.unknown00 = (uint)state;
                    if (shown.index > -1)
                    {
                        Pub.Player.SetMissionObjectiveState(player.id, id, shown.index, (uint)state);
                    }
                }
            }
        }
    }

    public void clear_objectives()
    {
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            it.Value.second!.objectives.delete_all();
            it.Value.second.send_objectives();
        }
    }

    public void hide_objectives()
    {
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            MissionPlayer? player = it.Value.second;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective? objective in player.objectives)
            {
                objective!.hidden = true;
            }
        }
    }

    public void update_objectives()
    {
        for (StdMap<uint, MissionPlayer?>.Iterator it = players.begin(); it != players.end(); ++it)
        {
            update_player_objectives(it.Value.first);
        }
    }

    public void update_player_objectives(uint id)
    {
        MissionPlayer player = find_player(id)!;
        int index = 0;

        foreach (MissionObjective? objective in player.objectives)
        {
            if (objective!.hidden)
            {
                objective.index = -1;
                continue;
            }

            if (index != 0)
            {
                objective.objective.unknown00 = 10;
            }
            objective.index = index++;
        }
        player.send_objectives();
    }

    public bool mark_obj(uint @object, int mark, string name)
    {
        name = Text.Fit(name, 47);

        if (FindPlayer(owner_client) == null)
        {
            return true;
        }

        bool result = Pub.Player.MarkObj(owner_player!.get_client(), @object, mark) == 0;

        StdList<string>.Iterator it = Std.find(marked_objects.begin(), marked_objects.end(), name);
        if (mark == 0)
        {
            if (it != marked_objects.end())
            {
                marked_objects.erase(it);
            }
        }
        else if (mark == 1)
        {
            if (it == marked_objects.end())
            {
                marked_objects.push_back(name);
            }
        }
        else
        {
            return false;
        }
        return result;
    }

    public bool has_label(uint @object, uint label)
    {
        NpcShip? ship = find_ship(@object);
        MissionSolar? solar = find_solar(@object);
        MissionLoot? loot = find_loot(@object);

        if (ship != null && ship.has_label(label))
        {
            return true;
        }
        if (solar != null && solar.has_label(label))
        {
            return true;
        }
        return loot != null && loot.has_label(label);
    }
}

public partial class MissionSolar
{
    public bool has_label(uint label)
    {
        return Std.find(labels.begin(), labels.end(), label) != labels.end();
    }
}

public partial class MissionLoot
{
    public bool has_label(uint label)
    {
        return Std.find(labels.begin(), labels.end(), label) != labels.end();
    }
}

internal static partial class Mission_cpp
{
    internal const float HEARTBEAT_INTERVAL = (float)(1.0f / 30.0f);
    internal const float OBJECTIVE_RESEND_TIME = 180.0f;
    internal static bool s_resend_objectives = true;

    internal static void EraseClient(StdVector<uint> clients, uint client)
    {
        StdVector<uint>.Iterator it = Std.find(clients.begin(), clients.end(), client);
        if (it != clients.end())
        {
            clients.erase(it);
        }
    }
}
