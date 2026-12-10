
namespace Liberty.Game.Content;
using static Liberty.Game.Content.BattleEncounter_cpp;

public partial class BattleEncounter
{

    private TriggerMessage? get_trigger(SMEventData? @event, uint id)
    {
        TriggerMessage? trigger = (TriggerMessage?)GetStateMessage(@event, get_state(), SMM_TRIGGER);
        if (trigger == null || trigger.trigger != id)
        {
            return null;
        }
        if (trigger.last)
        {
            remove_trigger(trigger.get_sender());
        }
        return trigger;
    }

    private MPlayer? get_trigger_player(TriggerMessage? trigger)
    {
        return FindPlayerByShip(trigger!.@object);
    }

    private bool clear_for_end()
    {
        if (!objectives.empty() &&
            (objectives.size() != 1 || find_objective(OBJECTIVE_RETURN_TO_BATTLE) == objectives.end()))
        {
            return false;
        }
        if (objectives.size() == 1)
        {
            remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
            left_time = -1.0f;
        }
        return true;
    }

    private void go_to_main_battle(int comm_event)
    {
        desc.Arrow()!.spawner.start_conditions(comm_event, this, null);
        desc.Arrow()!.pre_battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE]!.set_target(desc.Arrow()!.system!.get_id(), OBJECTIVE_MARKER_VALUE,
            desc.Arrow()!.main_position());
        insert_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, desc.Arrow()!.pre_battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE],
            objectives.begin());
        set_state(ENCOUNTER_TO_MAIN_BATTLE);
    }

    private void drop_loot(EncounterLoot? item)
    {
        LootStateMessage drop = new(MSG_DROP_LOOT, item!.get_object(), FindPlayer(item.client)!.get_ship_id());
        send_immediate_message(drop, loot!.get_id());
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        switch (state)
        {
            case SM_ANY_STATE:
                return on_any_state(@event);
            case ENCOUNTER_START:
                on_start(@event, state);
                break;
            case ENCOUNTER_WAIT:
                on_wait(@event, state);
                break;
            case ENCOUNTER_READY:
                on_ready(@event, state);
                break;
            case ENCOUNTER_BEGIN:
                return on_begin(@event);
            case ENCOUNTER_TO_PRE_BATTLE:
                return on_to_pre_battle(@event);
            case ENCOUNTER_PRE_BATTLE:
                return on_pre_battle(@event);
            case ENCOUNTER_TO_MAIN_BATTLE:
                return on_to_main_battle(@event);
            case ENCOUNTER_MAIN_BATTLE:
                return on_main_battle(@event);
            case ENCOUNTER_LOOT:
                return on_loot(@event);
            case ENCOUNTER_SUCCESS:
            case ENCOUNTER_FAILED:
            case ENCOUNTER_DONE:
                return on_end(@event, state);
        }
        return false;
    }

    private bool on_any_state(SMEventData? @event)
    {
        if (GetControllerData(@event, (int)CONTROLLER_MSG_HEARTBEAT) != null)
        {
            update_objectives();
            return true;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_RULE);
        if (message != null)
        {
            GcsCopyableSequence? rule = ((EncounterRuleMessage)message).rule;
            if (rule!.is_valid())
            {
                GcsManager.ms_Singleton!.add_sequence(rule);
            }
            return true;
        }

        PlayerLaunchedMessage? launched =
            (PlayerLaunchedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_PLAYER_LAUNCHED);
        if (launched != null)
        {
            on_player_entered(launched.client, launched.system);
            return true;
        }

        SystemEnterMessage? entered =
            (SystemEnterMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_SYSTEM_ENTER);
        if (entered != null)
        {
            on_player_entered(entered.client, entered.system);
            return true;
        }

        object? client =
            GetControllerData(@event, (int)CONTROLLER_MSG_GROUP_MEMBER_ADDED);
        if (client != null)
        {
            StdMap<uint, MPlayer?> players = get_player_map();
            if (players.find((uint)client) != players.end())
            {
                on_player_ship((uint)client);
            }
            return true;
        }

        StateMachineMessage? message2 = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_EVENT);
        if (message2 != null)
        {
            StdMap<uint, MPlayer?> players = get_player_map();
            StdMap<uint, MPlayer?>.Iterator it =
                players.find(((EncounterEventMessage)message2).value);
            if (it != players.end())
            {
                StdVector<MPlayer?> list = new();
                list.push_back(it.Value.second);
                on_players_changed(list);
            }
            return true;
        }

        ContentLoadData? client2 =
            (ContentLoadData?)GetControllerData(@event, (int)CONTROLLER_MSG_CHARACTER_LOADED);
        if (client2 != null)
        {
            StdMap<uint, MPlayer?> players = get_player_map();
            StdMap<uint, MPlayer?>.Iterator it = players.find(client2.client);
            if (it != players.end())
            {
                on_player(it.Value.second);
            }
            return true;
        }

        DockedMessage? ship = (DockedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_DOCKED);
        if (ship != null)
        {
            if (Pub.SinglePlayer() && engaged)
            {
                MPlayer? player = FindPlayerByShip(ship.ship);
                if (player != null)
                {
                    StdMap<uint, MPlayer?> players = get_player_map();
                    if (players.find(player.get_client()) != players.end())
                    {
                        result = 13;
                        set_state(ENCOUNTER_FAILED);
                    }
                }
            }
            return true;
        }

        StateMachineMessage? message3 = GetStateMessage(@event, get_state(), MSG_LOOT_CREATED);
        if (message3 != null)
        {
            EncounterLoot item = (EncounterLoot)loot!.find(((LootStateMessage)message3).@object)!;
            if (item.kind == PART_CRITICAL_LOOT)
            {
                start_main_battle();
                start_solars();
                set_state(ENCOUNTER_LOOT);

                int type;
                switch (item.goal)
                {
                    case LOOT_GOAL_DESTROY:
                        type = OBJECTIVE_DESTROY_LOOT;
                        break;
                    case LOOT_GOAL_TRACTOR:
                    case LOOT_GOAL_RETURN:
                        type = OBJECTIVE_TRACTOR_LOOT;
                        break;
                    default:
                        return true;
                }

                Vector at = default;
                Matrix3 orientation = default;
                uint system2 = 0;
                Pub.SpaceObj.GetLocation(item.get_object(), ref at, ref orientation);
                Pub.SpaceObj.GetSystem(item.@object, ref system2);

                StdVector<EncounterObjective?>.Iterator it = find_objective(type);
                if (it != objectives.end())
                {
                    EncounterObjectList list = loot.find(item.goal, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
                    EncounterObjective? objective = it.Value;
                    ((EncounterObjectsObjective)objective!).set_objects(list, get_players(), OBJECT_TARGET,
                        system2, at);
                    restart_objective(objective.get_type());
                }
                else
                {
                    EncounterObjectList list = new();
                    list.push_back(item);
                    ((EncounterObjectsObjective)desc.Arrow()!.spawner.table[type]!).set_objects(list, get_players(),
                        OBJECT_TARGET, system2, at);
                    add_objective(type, desc.Arrow()!.spawner.table[type]);
                }
            }
            return true;
        }

        ObjectDestroyedMessage? kill =
            (ObjectDestroyedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED);
        if (kill != null)
        {
            StdMap<uint, MPlayer?> players = get_player_map();
            StdMap<uint, MPlayer?>.Iterator it = players.find(kill.ownerPlayer);
            if (it != players.end())
            {
                Vector offset = kill.position - position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < 1.0e8f && mission!.dec_players_left() <= 0)
                {
                    desc.Arrow()!.spawner.start_conditions(COMM_GLOBAL_FAIL_OTHER, this, it.Value.second);
                    result = Pub.SinglePlayer() ? 2 : 3;
                    set_state(ENCOUNTER_FAILED);
                }
            }
            return true;
        }

        uint system = desc.Arrow()!.system!.get_id();

        TriggerMessage? trigger = get_trigger(@event, TRIGGER_PLAYERS_LEFT);
        if (trigger != null)
        {
            left_time = (float)Globals.GetGameTime();
            desc.Arrow()!.spawner.start_conditions(COMM_LEFT_COMBAT_AREA, this, get_trigger_player(trigger));

            EncounterTimedObjective objective = new();
            objective.strid = desc.Arrow()!.spawner.table[OBJECTIVE_RETURN_TO_BATTLE]!.strid;
            objective.set_target(FloatToInt(g_battle_return_time), system, OBJECTIVE_MARKER_VALUE, position);
            insert_objective(OBJECTIVE_RETURN_TO_BATTLE, objective, objectives.begin());

            add_trigger(new PlayerNearTrigger(TRIGGER_PLAYERS_BACK, get_id(), system, position, radius - 250.0f,
                get_players()));
            add_trigger(new TimerTrigger(TRIGGER_GIVE_UP, get_id(), g_battle_return_time));

            StateMachineMessage update = new(MSG_RETURN_TIME);
            send_delayed_message_to_me(update, RETURN_TIME_INTERVAL, SM_SCOPE_ANY_STATE, 0);
            return true;
        }

        TriggerMessage? trigger2 = get_trigger(@event, TRIGGER_PLAYERS_BACK);
        if (trigger2 != null)
        {
            desc.Arrow()!.spawner.start_conditions(COMM_REENTERED_COMBAT_AREA, this, get_trigger_player(trigger2));
            send_temporary_objectives();

            StdVector<EncounterObjective?>.Iterator it = find_objective(OBJECTIVE_RETURN_TO_BATTLE);
            if (it != objectives.end())
            {
                EncounterObjective? objective = it.Value;
                remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
                objective!.Delete();
            }

            add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, position, radius + 250.0f,
                get_players()));
            left_time = -1.0f;
            return true;
        }

        TriggerMessage? trigger3 = get_trigger(@event, TRIGGER_GIVE_UP);
        if (trigger3 != null)
        {
            if (left_time != -1.0f && GetTimeDifference(left_time, Globals.GetGameTime()) >= g_battle_return_time - 1.0f)
            {
                desc.Arrow()!.spawner.start_conditions(COMM_GLOBAL_FAIL_COMBAT_RANGE, this, get_trigger_player(trigger3));
                result = Pub.SinglePlayer() ? 11 : 12;
                set_state(ENCOUNTER_FAILED);
                left_time = -1.0f;
            }
            return true;
        }

        if (GetStateMessage(@event, get_state(), MSG_RETURN_TIME) != null)
        {
            if (left_time == -1.0f)
            {
                return true;
            }

            StdVector<EncounterObjective?>.Iterator it = find_objective(OBJECTIVE_RETURN_TO_BATTLE);
            if (it == objectives.end())
            {
                return true;
            }
            int elapsed = DoubleToInt(GetTimeDifference(left_time, Globals.GetGameTime()));
            EncounterObjective? objective = it.Value;
            remove_objective(OBJECTIVE_RETURN_TO_BATTLE);

            float left = g_battle_return_time - elapsed;
            if (left > 0.0f)
            {
                ((EncounterTimedObjective)objective!).set_target(FloatToInt(left), system, OBJECTIVE_MARKER_VALUE,
                    position);
                insert_objective(OBJECTIVE_RETURN_TO_BATTLE, objective, objectives.begin());

                StateMachineMessage update = new(MSG_RETURN_TIME);
                send_delayed_message_to_me(update, RETURN_TIME_INTERVAL, SM_SCOPE_ANY_STATE, 0);
            }
            else
            {
                objective!.Delete();
            }
            return true;
        }

        StateMachineMessage? message4 = GetStateMessage(@event, get_state(), MSG_SHIP_DESTROYED);
        if (message4 != null)
        {
            on_ship_destroyed(ships!.find(((ShipStateMessage)message4).@object));
            return true;
        }

        return false;
    }

    private bool on_begin(SMEventData? @event)
    {
        if (!IsEnterEvent(@event))
        {
            return false;
        }

        StateMachineMessage started = new(MSG_ENCOUNTER_STARTED);
        send_immediate_message(started, mission!.get_id());

        uint system = desc.Arrow()!.system!.get_id();
        if (desc.Arrow()!.pre_battle.active)
        {
            desc.Arrow()!.spawner.table[OBJECTIVE_GUIDE_TO_PRE_BATTLE]!.set_target(system, OBJECTIVE_MARKER_VALUE, desc.Arrow()!.pre_battle.position);
            add_objective(OBJECTIVE_GUIDE_TO_PRE_BATTLE, desc.Arrow()!.spawner.table[OBJECTIVE_GUIDE_TO_PRE_BATTLE]);
            set_state(ENCOUNTER_TO_PRE_BATTLE);
        }
        else
        {
            desc.Arrow()!.spawner.table[OBJECTIVE_GUIDE_TO_MAIN_BATTLE]!.set_target(system, OBJECTIVE_MARKER_VALUE, desc.Arrow()!.main_position());
            add_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, desc.Arrow()!.spawner.table[OBJECTIVE_GUIDE_TO_MAIN_BATTLE]);
            set_state(ENCOUNTER_TO_MAIN_BATTLE);
        }
        radius = BATTLE_RADIUS;

        foreach (MPlayer? player in get_players())
        {
            if (player!.has_ship())
            {
                on_player_entered(player.get_client(), player.get_system()!.get_id());
            }
        }
        return true;
    }

    private bool on_to_pre_battle(SMEventData? @event)
    {
        uint system = desc.Arrow()!.system!.get_id();

        if (IsEnterEvent(@event))
        {
            position = desc.Arrow()!.pre_battle.position;
            add_state_trigger(new PlayerNearTrigger(TRIGGER_PRE_BATTLE_NEAR, get_id(), system, desc.Arrow()!.pre_battle.position,
                BATTLE_SHIP_SPAWN_RANGE, get_players()));
            add_state_trigger(new PlayerNearTrigger(TRIGGER_PRE_BATTLE_ALERT, get_id(), system, desc.Arrow()!.pre_battle.position,
                BATTLE_ALERT_RANGE, get_players()));
            return true;
        }

        if (get_trigger(@event, TRIGGER_PRE_BATTLE_ALERT) != null)
        {
            AddEncounterZone(desc.Arrow()!.system!.get_id(), desc.Arrow()!.pre_battle.position, BATTLE_ALERT_RANGE);
            engaged = true;
            return true;
        }

        TriggerMessage? trigger = get_trigger(@event, TRIGGER_PRE_BATTLE_NEAR);
        if (trigger != null)
        {
            desc.Arrow()!.spawner.start_conditions(COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE, this, get_trigger_player(trigger));
            remove_objective(OBJECTIVE_GUIDE_TO_PRE_BATTLE);
            set_state(ENCOUNTER_PRE_BATTLE);
            return true;
        }

        return false;
    }

    private bool on_pre_battle(SMEventData? @event)
    {
        PreBattleSpawner battle = desc.Arrow()!.pre_battle;

        if (IsEnterEvent(@event))
        {
            add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), desc.Arrow()!.system!.get_id(), battle.position,
                radius + 250.0f, get_players()));

            if (!battle.groups.empty())
            {
                spawn_group(battle.groups.front().get_id(), battle, TRIGGER_PRE_BATTLE_SPAWN);
                for (StdVector<EncounterShipGroup>.Iterator it = battle.groups.begin() + 1; it != battle.groups.end(); ++it)
                {
                    if (it.Value.spawn_kind == SPAWN_AFTER_START)
                    {
                        EncounterValueMessage spawn = new((uint)it.Value.get_id());
                        send_delayed_message_to_me(spawn, (float)it.Value.spawn_value, SM_SCOPE_CURRENT_STATE, 0);
                    }
                }
            }

            switch (battle.end_kind)
            {
                case 1:
                    add_state_trigger(new TimerTrigger(TRIGGER_PRE_BATTLE_END, get_id(), (float)battle.end_value));
                    break;
                case 2:
                    add_state_trigger(new ShipCountTrigger(TRIGGER_PRE_BATTLE_END, get_id(), ships!.ships, battle.end_value));
                    break;
                case 3:
                    add_state_trigger(new ShipHealthTrigger(TRIGGER_PRE_BATTLE_END, get_id(), ships!.ships, battle.end_value,
                        SHIP_ROLE_BIG));
                    break;
            }
            return true;
        }

        if (get_trigger(@event, TRIGGER_PRE_BATTLE_END) != null)
        {
            if (!battle.groups.has_waiting())
            {
                if (!ships!.find(0, OBJECT_ALIVE, 0).empty())
                {
                    go_to_main_battle(COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN);
                }
                else if (desc.Arrow()!.main_battle.groups.has_waiting())
                {
                    go_to_main_battle(COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN);
                }
                else
                {
                    set_state(ENCOUNTER_SUCCESS);
                }
            }
            return true;
        }

        TriggerMessage? trigger = get_trigger(@event, TRIGGER_PRE_BATTLE_SPAWN);
        if (trigger != null)
        {
            if (battle.groups.has_waiting() || has_ship_objectives())
            {
                spawn_group((int)trigger.@object, battle, TRIGGER_PRE_BATTLE_SPAWN);
            }
            return true;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_SPAWN_GROUP);
        if (message != null)
        {
            spawn_group((int)((EncounterValueMessage)message).value, battle, TRIGGER_PRE_BATTLE_SPAWN);
            return true;
        }

        if (GetStateMessage(@event, get_state(), MSG_SHIP_GROUP_DESTROYED) != null)
        {
            return true;
        }

        StateMachineMessage? message2 = GetStateMessage(@event, get_state(), MSG_SHIP_LAST_DESTROYED);
        if (message2 != null)
        {
            on_ship_group_destroyed(((ShipStateMessage)message2).@object);
            if (!battle.groups.has_waiting() && clear_for_end())
            {
                if (desc.Arrow()!.main_battle.groups.has_waiting())
                {
                    desc.Arrow()!.spawner.start_conditions(COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN, this, null);
                    add_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE, battle.table[OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE]);
                    set_state(ENCOUNTER_TO_MAIN_BATTLE);
                }
                else
                {
                    set_state(ENCOUNTER_SUCCESS);
                }
            }
            return true;
        }

        if (IsExitEvent(@event))
        {
            if (get_next_state() == ENCOUNTER_TO_MAIN_BATTLE)
            {
                radius = BATTLE_OUTER_RADIUS;

                using ComPtr<NpcDirective> stay = new();
                ref NpcDirective? stay_slot = ref stay.Out();
                object? stay_made = stay_slot;
                CreateDirective(NPC_DIRECTIVE_STAY_IN_RANGE, ref stay_made);
                stay_slot = (NpcDirective?)stay_made;
                ((NpcStayInRangeDirective)stay.ptr!).set_target(desc.Arrow()!.main_position(), BATTLE_STAY_RANGE);

                using ComPtr<NpcDirective> go = new();
                ref NpcDirective? go_slot = ref go.Out();
                object? go_made = go_slot;
                CreateDirective(NPC_DIRECTIVE_GOTO_VEC, ref go_made);
                go_slot = (NpcDirective?)go_made;
                ((NpcGotoDirective)go.ptr!).set_target(desc.Arrow()!.main_position(), 750.0f, NO_TIME, 0, false, true);

                EncounterObjectList list = ships!.find(0, OBJECT_ALIVE, 0);
                foreach (EncounterObject? ship in list)
                {
                    NpcDirectives? npc = ship!.npc;
                    BreakFormation(npc);
                    npc!.cancel_directives();
                    npc.add_directive(stay.ptr);
                    npc.add_directive(go.ptr);
                    npc.restart_directives();
                }
            }
            return true;
        }

        return false;
    }

    private bool on_to_main_battle(SMEventData? @event)
    {
        uint system = desc.Arrow()!.system!.get_id();

        if (IsEnterEvent(@event))
        {
            Vector target = desc.Arrow()!.main_position();
            Vector old = position;
            foreach (EncounterObjective? objective in objectives)
            {
                Vector at = default;
                if (objective!.get_position(ref at) && at.Equal(old, 1.0f))
                {
                    objective.set_position(target);
                }
            }
            position = target;

            if (desc.Arrow()!.pre_battle.active)
            {
                add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, desc.Arrow()!.main_position(),
                    radius + 250.0f, get_players()));
            }
            add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_APPROACH, get_id(), system, desc.Arrow()!.main_position(),
                BATTLE_SOLAR_SPAWN_RANGE, get_players()));
            add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_ALERT, get_id(), system, desc.Arrow()!.main_position(),
                BATTLE_ALERT_RANGE, get_players()));
            return true;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_SHIP_LAST_DESTROYED);
        if (message != null)
        {
            on_ship_group_destroyed(((ShipStateMessage)message).@object);
            if (!desc.Arrow()!.main_battle.groups.has_waiting() && !has_ship_objectives() && !has_loot_objectives())
            {
                set_state(ENCOUNTER_SUCCESS);
            }
            return true;
        }

        StateMachineMessage? message2 = GetStateMessage(@event, get_state(), MSG_SOLAR_DESTROYED);
        if (message2 != null)
        {
            EncounterSolar solar = (EncounterSolar)
                solars!.find(((SolarStateMessage)message2).@object)!;
            if (!solars.find(solar.kind, OBJECT_ALIVE, OBJECT_TARGET).empty())
            {
                return true;
            }
            switch (solar.kind)
            {
                case 0:
                    remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
                    break;
                case 1:
                    remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);
                    break;
            }
            if (!solars.find(-1, OBJECT_ALIVE, OBJECT_TARGET).empty())
            {
                return true;
            }
            if (objectives.size() == 1 && find_objective(OBJECTIVE_DONT_KILL_SHIPS) != objectives.end())
            {
                remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
            }
            if (!desc.Arrow()!.main_battle.groups.has_waiting() && !has_loot_objectives() && !has_ship_objectives())
            {
                if (find_objective(OBJECTIVE_RETURN_TO_BATTLE) != objectives.end())
                {
                    remove_objective(OBJECTIVE_RETURN_TO_BATTLE);
                    left_time = -1.0f;
                }
                set_state(ENCOUNTER_SUCCESS);
            }
            return true;
        }

        TriggerMessage? trigger = get_trigger(@event, TRIGGER_MAIN_BATTLE_APPROACH);
        if (trigger != null)
        {
            desc.Arrow()!.spawner.start_conditions(COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE, this, get_trigger_player(trigger));
            spawn_solars(desc.Arrow()!.main_solars.groups);
            add_state_trigger(new PlayerNearTrigger(TRIGGER_MAIN_BATTLE_CLOSE, get_id(), system, desc.Arrow()!.main_position(),
                BATTLE_SHIP_SPAWN_RANGE, get_players()));
            return true;
        }

        if (get_trigger(@event, TRIGGER_MAIN_BATTLE_ALERT) != null)
        {
            AddEncounterZone(desc.Arrow()!.system!.get_id(), desc.Arrow()!.main_position(), BATTLE_ALERT_RANGE);
            engaged = true;
            return true;
        }

        TriggerMessage? trigger2 = get_trigger(@event, TRIGGER_MAIN_BATTLE_CLOSE);
        if (trigger2 != null)
        {
            desc.Arrow()!.spawner.start_conditions(COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE, this, get_trigger_player(trigger2));
            set_state(ENCOUNTER_MAIN_BATTLE);
            return true;
        }

        if (IsExitEvent(@event))
        {
            remove_objective(OBJECTIVE_GUIDE_TO_MAIN_BATTLE);
            return true;
        }

        return false;
    }

    private bool on_main_battle(SMEventData? @event)
    {
        BattleShipSpawner battle = desc.Arrow()!.main_battle;
        uint system = desc.Arrow()!.system!.get_id();

        if (IsEnterEvent(@event))
        {
            radius = BATTLE_RADIUS;

            EncounterObjectList defensive = solars!.find(1, OBJECT_ALIVE, OBJECT_TARGET);
            if (!defensive.empty())
            {
                EncounterObjective? objective = desc.Arrow()!.main_solars.table[OBJECTIVE_KILL_OTHER_SOLARS];
                ((EncounterObjectsObjective)objective!).set_objects(defensive, get_players(), OBJECT_TARGET,
                    system, position);
                add_objective(OBJECTIVE_KILL_OTHER_SOLARS, objective);
            }

            EncounterObjectList big = solars.find(0, OBJECT_ALIVE, OBJECT_TARGET);
            if (!big.empty())
            {
                EncounterObjective? objective = desc.Arrow()!.main_solars.table[OBJECTIVE_KILL_BIG_SOLAR];
                ((EncounterObjectsObjective)objective!).set_objects(big, get_players(), OBJECT_TARGET,
                    system, position);
                add_objective(OBJECTIVE_KILL_BIG_SOLAR, objective);
            }

            if (!battle.groups.empty())
            {
                if (battle.groups.front().spawn_kind != SPAWN_AFTER_START)
                {
                    spawn_group(battle.groups.front().get_id(), battle, TRIGGER_MAIN_BATTLE_SPAWN);
                }
                foreach (EncounterShipGroup group in battle.groups)
                {
                    if (group.spawn_kind == SPAWN_AFTER_START)
                    {
                        EncounterValueMessage spawn = new((uint)group.get_id());
                        send_delayed_message_to_me(spawn, (float)group.spawn_value, SM_SCOPE_CURRENT_STATE, 0);
                    }
                }
            }

            add_state_trigger(new PlayerFarTrigger(TRIGGER_PLAYERS_LEFT, get_id(), system, desc.Arrow()!.main_position(),
                radius + 250.0f, get_players()));
            return true;
        }

        TriggerMessage? trigger = get_trigger(@event, TRIGGER_MAIN_BATTLE_SPAWN);
        if (trigger != null)
        {
            if (battle.groups.has_waiting() || has_ship_objectives())
            {
                spawn_group((int)trigger.@object, battle, TRIGGER_MAIN_BATTLE_SPAWN);
            }
            return true;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_SPAWN_GROUP);
        if (message != null)
        {
            spawn_group((int)((EncounterValueMessage)message).value, battle, TRIGGER_MAIN_BATTLE_SPAWN);
            return true;
        }

        StateMachineMessage? message2 = GetStateMessage(@event, get_state(), MSG_SHIP_LAST_DESTROYED);
        if (message2 != null)
        {
            on_ship_group_destroyed(((ShipStateMessage)message2).@object);
            if (!battle.groups.has_waiting() && clear_for_end())
            {
                set_state(ENCOUNTER_SUCCESS);
            }
            return true;
        }

        StateMachineMessage? message3 = GetStateMessage(@event, get_state(), MSG_SOLAR_DESTROYED);
        if (message3 != null)
        {
            EncounterSolar solar = (EncounterSolar)
                solars!.find(((SolarStateMessage)message3).@object)!;
            if (solars.find(solar.kind, OBJECT_ALIVE, OBJECT_TARGET).empty())
            {
                switch (solar.kind)
                {
                    case 0:
                        remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
                        break;
                    case 1:
                        remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);
                        break;
                }
                if (objectives.size() == 1 && find_objective(OBJECTIVE_DONT_KILL_SHIPS) != objectives.end())
                {
                    remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
                }
                if (!battle.groups.has_waiting() && clear_for_end())
                {
                    set_state(ENCOUNTER_SUCCESS);
                }
            }
            return true;
        }

        return false;
    }

    private bool on_loot(SMEventData? @event)
    {
        if (IsEnterEvent(@event) || GetControllerData(@event, (int)CONTROLLER_MSG_DOCKED) != null)
        {
            return true;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_EVENT);
        if (message != null)
        {
            uint client = ((EncounterEventMessage)message).value;
            StdMap<uint, MPlayer?> players = get_player_map();
            StdMap<uint, MPlayer?>.Iterator it = players.find(client);
            if (it != players.end() && it.Value.second!.has_ship())
            {
                EncounterObjectList list = loot!.find(0, PART_CRITICAL_LOOT, 0, OBJECT_CARRIED, client);
                if (!list.empty())
                {
                    drop_loot((EncounterLoot?)list.front());
                }
            }
            return false;
        }

        StateMachineMessage? message2 = GetStateMessage(@event, get_state(), MSG_LOOT_TRACTORED);
        if (message2 != null)
        {
            LootStateMessage tractored = (LootStateMessage)message2;
            EncounterLoot item = (EncounterLoot)loot!.find(tractored.@object)!;
            switch (item.goal)
            {
                case LOOT_GOAL_DESTROY:
                    drop_loot(item);
                    break;

                case LOOT_GOAL_RETURN:
                {
                    MPlayer? player = FindPlayerByShip(tractored.value);
                    StdMap<uint, MPlayer?> players = get_player_map();
                    if (players.find(player!.get_client()) == players.end())
                    {
                        drop_loot(item);
                        break;
                    }

                    remove_objective(OBJECTIVE_TRACTOR_LOOT);

                    MPlayer? owner = FindPlayer(item.client);
                    BaseInfo? @base = FindBaseInfo(desc.Arrow()!.offer_base);
                    Vector from = owner!.get_ship()!.get_position();
                    uint dock = @base!.find_dock_object(ref from);

                    Vector at = default;
                    Matrix3 orientation = default;
                    Pub.SpaceObj.GetLocation(dock, ref at, ref orientation);

                    StdVector<uint> ids = new();
                    ids.push_back(dock);
                    EncounterObjective? objective = desc.Arrow()!.spawner.table[OBJECTIVE_RETURN_LOOT];
                    ((EncounterObjectsObjective)objective!).set_object_ids(ids, get_players(),
                        @base.get_system()!.get_id(), at);
                    add_objective(OBJECTIVE_RETURN_LOOT, objective);
                    break;
                }

                case LOOT_GOAL_TRACTOR:
                {
                    MPlayer? player = FindPlayerByShip(tractored.value);
                    StdMap<uint, MPlayer?> players = get_player_map();
                    if (players.find(player!.get_client()) != players.end())
                    {
                        remove_objective(OBJECTIVE_TRACTOR_LOOT);
                        set_state(ENCOUNTER_SUCCESS);
                    }
                    else
                    {
                        drop_loot(item);
                    }
                    break;
                }
            }
            return true;
        }

        StateMachineMessage? message3 = GetStateMessage(@event, get_state(), MSG_LOOT_DROPPED);
        if (message3 != null)
        {
            EncounterLoot item = (EncounterLoot)loot!.find(((LootStateMessage)message3).@object)!;
            if (item.goal != LOOT_GOAL_DESTROY && item.goal != LOOT_GOAL_TRACTOR && item.goal != LOOT_GOAL_RETURN)
            {
                return true;
            }

            Vector at = default;
            Matrix3 orientation = default;
            uint system = 0;
            Pub.SpaceObj.GetLocation(item.@object, ref at, ref orientation);
            Pub.SpaceObj.GetSystem(item.get_object(), ref system);

            if (item.goal == LOOT_GOAL_RETURN)
            {
                remove_objective(OBJECTIVE_RETURN_LOOT);
                remove_objective(OBJECTIVE_TRACTOR_LOOT);

                EncounterObjectList list = new();
                list.push_back(item);
                EncounterObjective? objective = desc.Arrow()!.spawner.table[OBJECTIVE_TRACTOR_LOOT];
                ((EncounterObjectsObjective)objective!).set_objects(list, get_players(), OBJECT_TARGET,
                    system, at);
                add_objective(OBJECTIVE_TRACTOR_LOOT, objective);
            }
            else
            {
                int type = item.goal == LOOT_GOAL_DESTROY ? OBJECTIVE_DESTROY_LOOT : OBJECTIVE_TRACTOR_LOOT;
                StdVector<EncounterObjective?>.Iterator it = find_objective(type);
                if (it == objectives.end())
                {
                    return true;
                }
                EncounterObjectList list = loot.find(item.goal, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
                EncounterObjectsObjective objective = (EncounterObjectsObjective)it.Value!;
                objective.set_objects(list, get_players(), OBJECT_TARGET, system, at);
                restart_objective(objective.get_type());
            }
            return true;
        }

        StateMachineMessage? message4 = GetStateMessage(@event, get_state(), MSG_LOOT_DESTROYED);
        if (message4 != null)
        {
            LootStateMessage destroyed = (LootStateMessage)message4;
            switch (((EncounterLoot)loot!.find(destroyed.@object)!).goal)
            {
                case LOOT_GOAL_DESTROY:
                    remove_objective(OBJECTIVE_DESTROY_LOOT);
                    set_state(ENCOUNTER_SUCCESS);
                    break;
                case LOOT_GOAL_TRACTOR:
                    remove_objective(OBJECTIVE_TRACTOR_LOOT);
                    desc.Arrow()!.spawner.start_conditions(COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT, this,
                        FindPlayerByShip(destroyed.value));
                    result = 4;
                    set_state(ENCOUNTER_FAILED);
                    break;
                case LOOT_GOAL_RETURN:
                    remove_objective(OBJECTIVE_TRACTOR_LOOT);
                    desc.Arrow()!.spawner.start_conditions(COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT, this,
                        FindPlayerByShip(destroyed.value));
                    result = 5;
                    set_state(ENCOUNTER_FAILED);
                    break;
            }
            return true;
        }

        StateMachineMessage? message5 = GetStateMessage(@event, get_state(), MSG_LOOT_VANISHED);
        if (message5 != null)
        {
            switch (((EncounterLoot)loot!.find(((LootStateMessage)message5).@object)!).goal)
            {
                case LOOT_GOAL_DESTROY:
                    result = 6;
                    break;
                case LOOT_GOAL_TRACTOR:
                    result = 7;
                    break;
                case LOOT_GOAL_RETURN:
                    result = 8;
                    break;
            }
            set_state(ENCOUNTER_FAILED);
            return true;
        }

        ObjectDestroyedMessage? kill =
            (ObjectDestroyedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED);
        if (kill != null)
        {
            StdMap<uint, MPlayer?> players = get_player_map();
            if (players.find(kill.ownerPlayer) != players.end())
            {
                EncounterObjectList list = loot!.find(0, PART_CRITICAL_LOOT, 0, 0, 0);
                EncounterLoot? item = list.empty() ? null : (EncounterLoot?)list.front();
                if (item != null && item.state == OBJECT_CARRIED && item.client == kill.ownerPlayer)
                {
                    result = 9;
                    set_state(ENCOUNTER_FAILED);
                }
            }
            return false;
        }

        StateMachineMessage? message6 = GetStateMessage(@event, get_state(), MSG_LOOT_DOCKED);
        if (message6 != null)
        {
            LootPlayerMessage docked = (LootPlayerMessage)message6;
            if (((EncounterLoot)loot!.find(docked.@object)!).goal != LOOT_GOAL_RETURN)
            {
                return true;
            }
            if (docked.target == desc.Arrow()!.offer_base)
            {
                remove_objective(OBJECTIVE_RETURN_LOOT);
                set_state(ENCOUNTER_SUCCESS);
                return true;
            }
            result = 10;
            set_state(ENCOUNTER_FAILED);
            return true;
        }

        return false;
    }

    private bool on_end(SMEventData? @event, int state)
    {
        if (IsEnterEvent(@event))
        {
            if (state == ENCOUNTER_DONE)
            {
                clean_up();
                return true;
            }

            if (state == ENCOUNTER_SUCCESS)
            {
                desc.Arrow()!.spawner.start_conditions(COMM_GLOBAL_SUCCESS, this, null);
            }
            StateMachineMessage timeout = new(SMM_TIMEOUT);
            send_delayed_message_to_me(timeout, BATTLE_END_DELAY, SM_SCOPE_CURRENT_STATE, 0);
            return true;
        }

        if (state != ENCOUNTER_DONE && GetStateMessage(@event, get_state(), SMM_TIMEOUT) != null)
        {
            uint receiver = mission!.get_id();
            if (state == ENCOUNTER_SUCCESS)
            {
                on_timeout();

                StateMachineMessage done = new(MSG_ENCOUNTER_DONE);
                send_delayed_message(done, 0.001f, receiver);
            }
            else
            {
                EncounterTimerMessage failed = new((uint)result);
                send_delayed_message(failed, 0.001f, receiver);
            }
            set_state(ENCOUNTER_DONE);
            return true;
        }

        if (get_trigger(@event, TRIGGER_PLAYERS_BACK) != null)
        {
            return true;
        }

        return false;
    }

    public override void clean_up()
    {
        if (desc.Arrow()!.pre_battle.active)
        {
            RemoveEncounterZone(desc.Arrow()!.system!.get_id(), desc.Arrow()!.pre_battle.position, BATTLE_ALERT_RANGE);
        }
        RemoveEncounterZone(desc.Arrow()!.system!.get_id(), desc.Arrow()!.main_position(), BATTLE_ALERT_RANGE);

        EncounterObjectList ship_list = ships!.find(0, OBJECT_ALIVE, 0);
        Pub.AI.SetZoneBehaviorParams @params = new();
        @params.mode = 2;
        foreach (EncounterObject? ship in ship_list)
        {
            NpcShip? npc = ship!.npc;
            npc!.set_despawn_time(24.0f);
            Pub.AI.SubmitState(npc.get_id(), @params);
            if (!IsFollower(npc))
            {
                MetaBehaviorParams behavior = new(4, npc);
                npc.set_behavior(behavior, true);
            }
        }

        EncounterObjectList solar_list = solars!.find(-1, OBJECT_ALIVE, 0);
        foreach (EncounterObject? solar in solar_list)
        {
            desc.Arrow()!.system!.set_far_solar(solar!.get_object(), true);
        }

        EncounterObjectList loot_list = loot!.find(0, 0, 0, OBJECT_ALIVE, 0);
        foreach (EncounterObject? item in loot_list)
        {
            if (((EncounterLoot)item!).kind != PART_CRITICAL_LOOT)
            {
                Pub.SpaceObj.SetInvincible(item.get_object(), false, true, 0.0f);
            }
            else
            {
                Pub.SpaceObj.Destroy(item.get_object(), VANISH);
            }
        }

        on_players_changed(get_players());
    }

    public virtual void on_players_changed(StdVector<MPlayer?>? players)
    {
        EncounterObjectList ship_list = ships!.find(0, OBJECT_ALIVE, 0);
        foreach (EncounterObject? ship in ship_list)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), ship!.npc!.get_id(), 0);
            }
        }

        EncounterObjectList solar_list = solars!.find(-1, OBJECT_ALIVE, 0);
        foreach (EncounterObject? solar in solar_list)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), solar!.get_object(), 0);
            }
        }

        EncounterObjectList loot_list = loot!.find(0, 0, 0, OBJECT_ALIVE, 0);
        foreach (EncounterObject? item in loot_list)
        {
            foreach (MPlayer? player in players!)
            {
                Pub.Player.MarkObj(player!.get_client(), item!.get_object(), 0);
            }
        }

        foreach (MPlayer? player in players!)
        {
            EncounterObjectList carried = loot.find(0, 0, 0, OBJECT_CARRIED, player!.get_client());
            foreach (EncounterObject? @object in carried)
            {
                EncounterLoot item = (EncounterLoot)@object!;
                Pub.Player.RemoveCargo(item.client, item.cargo, 1);
            }
        }
    }

    public override bool append_param(int param, FmtStr? text)
    {
        return desc.Arrow()!.append_param(param, text);
    }

    public void on_timeout()
    {
        FmtStr? text = desc.Arrow()!.reward_text.get_text(this);
        StdVector<MPlayer?> players = get_players();

        foreach (MPlayer? player in players)
        {
            if (player!.has_ship())
            {
                Vector offset = player.get_position() - position;
                if (offset.Y * offset.Y + offset.Z * offset.Z + offset.X * offset.X < BATTLE_ALERT_RANGE * BATTLE_ALERT_RANGE)
                {
                    player.set_flags(4);
                    player.set_flags_timer(BATTLE_END_FLAGS_TIME);
                    continue;
                }
            }
            player.set_flags(0);
        }

        Pub.Player.DisplayMissionMessage(players.front()!.get_client(), text!, MISSION_MESSAGE_SUCCESS, true);
    }

    public void spawn_group(int id, BattleShipSpawner? spawner, uint trigger)
    {
        EncounterShipGroups groups = spawner!.groups;
        StdVector<EncounterShipGroup>.Iterator group = groups.begin();
        while (group != groups.end() && group.Value.get_id() != id)
        {
            ++group;
        }

        if (group == groups.end() || group.Value.spawned)
        {
            return;
        }
        if (group.Value.ends_ship_objectives)
        {
            start_main_battle();
        }
        spawn_ships(group.Value, group != groups.begin());

        EncounterObjectList list = ships!.find_group(group.Value.get_id());
        add_ship_objectives(list, spawner.table);

        if (group.Value.attitude > REP_NEUTRAL)
        {
            if (!friendly_spawned)
            {
                desc.Arrow()!.spawner.start_conditions(COMM_FIRST_FRIENDLY_SPAWN, this, null);
                friendly_spawned = true;
            }
        }
        else if (!big_ship_spawned || !defensive_spawned)
        {
            bool defensive = false;
            bool big = false;
            foreach (EncounterObject? ship in list)
            {
                int role = ((EncounterShip)ship!).role;
                if (role == SHIP_ROLE_DEFENSIVE)
                {
                    defensive = true;
                }
                else if (role == SHIP_ROLE_BIG)
                {
                    big = true;
                }
            }
            if (!big_ship_spawned && big)
            {
                desc.Arrow()!.spawner.start_conditions(COMM_FIRST_BIG_SHIP_SPAWN, this, null);
                big_ship_spawned = true;
            }
            else if (!defensive_spawned && defensive)
            {
                desc.Arrow()!.spawner.start_conditions(COMM_FIRST_DEFENSIVE_SHIP_SPAWN, this, null);
                defensive_spawned = true;
            }
        }

        StdVector<EncounterShipGroup>.Iterator next = group + 1;
        while (next != groups.end() && next.Value.spawned)
        {
            ++next;
        }
        if (next == groups.end())
        {
            return;
        }

        ShipCountTrigger none_left = new(trigger, get_id(), ships.ships, 0);
        none_left.set_object((uint)next.Value.get_id());
        add_state_trigger(none_left);
        switch (next.Value.spawn_kind)
        {
            case SPAWN_AFTER_PREVIOUS:
            {
                EncounterValueMessage spawn = new((uint)next.Value.get_id());
                send_delayed_message_to_me(spawn, (float)next.Value.spawn_value, SM_SCOPE_CURRENT_STATE, 0);
                break;
            }
            case SPAWN_SHIPS_LEFT:
            {
                ShipCountTrigger left = new(trigger, get_id(), ships.ships, next.Value.spawn_value);
                left.set_object((uint)next.Value.get_id());
                add_state_trigger(left);
                break;
            }
        }
    }

    public void on_player_entered(uint client, uint system)
    {
        StdMap<uint, MPlayer?> players = get_player_map();
        StdMap<uint, MPlayer?>.Iterator it = players.find(client);
        if (it != players.end() && it.Value.second!.has_ship())
        {
            desc.Arrow()!.spawner.start_conditions(system == get_system() ? COMM_IN_SPACE_IN_SYSTEM : COMM_IN_SPACE_NOT_IN_SYSTEM,
                this, it.Value.second);
        }
    }
}

internal static partial class BattleEncounter_cpp
{
    public const int TRIGGER_PLAYERS_LEFT = 0;
    public const int TRIGGER_PLAYERS_BACK = 1;
    public const int TRIGGER_GIVE_UP = 2;
    public const int TRIGGER_PRE_BATTLE_ALERT = 3;
    public const int TRIGGER_PRE_BATTLE_NEAR = 4;
    public const int TRIGGER_PRE_BATTLE_SPAWN = 5;
    public const int TRIGGER_PRE_BATTLE_END = 6;
    public const int TRIGGER_MAIN_BATTLE_APPROACH = 7;
    public const int TRIGGER_MAIN_BATTLE_ALERT = 8;
    public const int TRIGGER_MAIN_BATTLE_CLOSE = 9;
    public const int TRIGGER_MAIN_BATTLE_SPAWN = 10;
    internal const float RETURN_TIME_INTERVAL = 5.0f;
}
