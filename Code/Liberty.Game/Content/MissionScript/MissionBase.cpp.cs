
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionBase_cpp;

public partial class MissionBase
{
    public MissionBase(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        MissionCreateParms? create = (MissionCreateParms?)parms;

        unknown2B0 = false;
        story_cue = 0;
        state_num = 2;
        new_state_num = 2;
        player_held = false;
        state_loaded = false;
        base.set_client(create!.client);
        story = create.owner;
        base.get_player(owner_client);
        script_time = 0.0f;
        result_text = 1;
    }

    protected override void Destruct()
    {
        reset_triggers();
        end_rtcs();
        nags.delete_objects();
        friendly_fire_excused.clear();

        foreach (MissionAmbiScene script in ambi_scenes)
        {
            script.end_ambient_script();
        }
        ambi_scenes.clear();

        nav_path.Delete();
        base.Destruct();
    }

    public override void end_mission()
    {
        nags.delete_objects();
        timers.clear();

        if (!IsNullID(owner_player!.get_ship_id()))
        {
            Pub.AI.lock_maneuvers(owner_player.get_ship_id(), false);
        }

        foreach (StdMap<uint, MissionTrigger>.Iterator trigger in active_triggers)
        {
            trigger.Value.second.condition!.deactivate();
        }

        end_rtcs();
        friendly_fire_excused.clear();
        random_encounters.clear();
        g_dialogs.clear();
        g_att_clamp = false;
        g_scan_clamp = false;

        SetTradelaneAttacks(true);
        SetRandomPop(true);
        ClearEncounterZones();
        SetHostileClamp(true);

        if (FindPlayer(owner_client) != null)
        {
            owner_player.set_dock(true, null);
            owner_player.set_trade_lanes(true, null);
            Pub.Audio.CancelMusic(owner_client);
        }

        invulnerables.clear();
        decloaked_objects.clear();
        marked_objects.clear();
        base.end_mission();
    }

    public override int parse_state(string? state)
    {
        if (CRuntime.StrICmp(state, "FAIL") == 0)
        {
            return 0;
        }
        if (CRuntime.StrICmp(state, "SUCCEED") == 0)
        {
            return 1;
        }
        if (CRuntime.StrICmp(state, "NO_STATE") == 0)
        {
            return 2;
        }
        return -1;
    }

    public void activate_trigger(uint id)
    {
        StdMap<uint, MissionTrigger>.Iterator trigger = triggers.find(id);
        if (trigger == triggers.end())
        {
            return;
        }

        foreach (StdMap<uint, MissionTrigger>.Iterator active in active_triggers)
        {
            if (active.Value.first == id)
            {
                return;
            }
        }

        MissionTrigger value = trigger.Value.second;
        value.activate();

        if (value.state == MissionTrigger.ACTIVE && value.condition!.test(-1, null))
        {
            value.state = MissionTrigger.COMPLETE;
            foreach (TriggerAction? action in value.actions)
            {
                action!.execute();
            }

            if (value.repeatable)
            {
                value.activate();
            }
        }

        if (value.state != MissionTrigger.COMPLETE)
        {
            active_triggers.push_back(trigger);
        }
    }

    public void deactivate_trigger(uint id)
    {
        for (StdList<StdMap<uint, MissionTrigger>.Iterator>.Iterator it = active_triggers.begin();
            it != active_triggers.end(); ++it)
        {
            if (it.Value.Value.first == id && it.Value.Value.second.state != MissionTrigger.COMPLETE)
            {
                it.Value.Value.second.state = MissionTrigger.INACTIVE;
                active_triggers.erase(it);
                break;
            }
        }

        for (StdMap<uint, uint>.Iterator pending = pending_triggers.begin(); pending != pending_triggers.end();)
        {
            if (pending.Value.first == id)
            {
                pending = pending_triggers.erase(pending);
            }
            else
            {
                ++pending;
            }
        }
    }

    public override void on_message(int message, object? data)
    {
        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        switch (message)
        {
        case (int)CONTROLLER_MSG_HEARTBEAT:
        {
            float time = (float)data!;

            script_time += time;
            update_timers(time);
            fire_event((int)CONTROLLER_MSG_HEARTBEAT, time);
            fire_event(CONTENT_MSG_SHIP_TETHER, null);
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_LOGOUT:
            reset_triggers();
            owner_player = FindPlayer(owner_client);
            if (owner_player == null)
            {
                ended = true;
                set_client(0);
            }
            else
            {
                base.on_message(message, data);
            }
            break;

        case (int)CONTROLLER_MSG_BASE_ENTER:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (args.client == owner_client)
            {
                base_enter(args);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_BASE_EXIT:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (args.client == owner_client)
            {
                base_exit(args);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_LOGIN:
        case (int)CONTROLLER_MSG_SYSTEM_LOADED:
        case (int)CONTROLLER_MSG_LOAD_GAME:
            break;

        case (int)CONTROLLER_MSG_SCAN_CARGO:
        case (int)CONTROLLER_MSG_COMM_COMPLETE:
        case (int)CONTROLLER_MSG_DAMAGE:
        case (int)CONTROLLER_MSG_TRADELANE_ENTER:
        case (int)CONTROLLER_MSG_TRADELANE_LEAVE:
        case (int)CONTROLLER_MSG_RTC_DONE:
        case (int)CONTROLLER_MSG_JUMP_IN_COMPLETE:
        case (int)CONTROLLER_MSG_LAUNCH_COMPLETE:
        case (int)CONTROLLER_MSG_MANEUVER:
        case CONTENT_MSG_JUMPGATE_ACTIVATED:
        case CONTENT_MSG_NPC_SYSTEM_EXIT:
        case CONTENT_MSG_ENCOUNTER_LAUNCHED:
        case CONTENT_MSG_RUMOR_HEARD:
        case CONTENT_MSG_SHIP_TETHER:
            fire_event(message, data);
            base.on_message(message, data);
            break;

        case (int)CONTROLLER_MSG_MISSION_RESPONSE:
        {
            MissionResponseMessage response = (MissionResponseMessage)data!;
            if (response.client == owner_client && response.id == id)
            {
                on_mission_response(data);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_POPUP_DIALOG:
        {
            ControllerArgPair values = (ControllerArgPair)data!;
            if (values.arg1 == owner_client)
            {
                if (rep_request.offered)
                {
                    if ((values.arg2 & 1) != 0)
                    {
                        int rep = -1;

                        Pub.Player.GetRep(owner_client, ref rep);
                        foreach (uint group in rep_request.groups)
                        {
                            Pub.Reputation.SetReputation(rep, group, REP_FRIENDLY);
                        }
                        rep_request.pending = false;
                    }
                    rep_request.offered = false;
                }
                fire_event((int)CONTROLLER_MSG_POPUP_DIALOG, data);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            object_destroyed(data);
            base.on_message(message, data);
            break;

        case (int)CONTROLLER_MSG_TRACTORED:
        {
            fire_event((int)CONTROLLER_MSG_TRACTORED, data);

            MissionLoot? loot = find_loot(((TractoredMessage)data!).loot);
            if (loot != null)
            {
                loot.cargo_id = ((TractoredMessage)data!).id;
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_SYSTEM_EXIT:
            if (((SystemExitMessage)data!).client == owner_client)
            {
                fire_event((int)CONTROLLER_MSG_SYSTEM_EXIT, data);
            }
            base.on_message(message, data);
            break;

        case (int)CONTROLLER_MSG_PLAYER_LAUNCH:
            if (((PlayerLaunchMessage)data!).client == owner_client)
            {
                fire_event((int)CONTROLLER_MSG_PLAYER_LAUNCH, data);
            }
            base.on_message(message, data);
            break;

        case (int)CONTROLLER_MSG_LOCATION_ENTER:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (owner_client == args.client && FindPlayer(owner_client) != null)
            {
                if (owner_player!.get_base() != null)
                {
                    location = args.id;
                }
                fire_event((int)CONTROLLER_MSG_LOCATION_ENTER, data);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_LOCATION_EXIT:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (owner_client == args.client)
            {
                location_exit(args);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_GF_OBJ_SELECTED:
        {
            ControllerArgs args = (ControllerArgs)data!;
            if (owner_client == args.client)
            {
                obj_select(args);
            }
            base.on_message(message, data);
            break;
        }

        case (int)CONTROLLER_MSG_SYSTEM_ENTER:
            base.on_message(message, data);
            on_system_enter(data);
            show_reputation_offer(data);
            break;

        case (int)CONTROLLER_MSG_WRITE_SAVE:
        {
            ContentSaveData save_data = (ContentSaveData)data!;

            if (save_data.client == owner_client && Pub.SinglePlayer())
            {
                CFile.fprintf(save_data.file!, "\n[MissionState]\n");
                save(save_data.file);
                base.on_message(message, data);
                CFile.fprintf(save_data.file!, "\n[BStoryMissionDone]\n");
                at_save_point = false;
            }
            break;
        }

        case (int)CONTROLLER_MSG_CHARACTER_LOADED:
        {
            ContentLoadData load_data = (ContentLoadData)data!;

            owner_player = FindPlayer(owner_client);
            if (owner_player == null)
            {
                ended = true;
                set_client(0);
            }
            else if (load_data.client == owner_client)
            {
                INI_Reader.State state = new();

                load_data.ini!.get_state(state);
                load_data.ini.reset();
                load(load_data.ini);
                load_data.ini.set_state(state);
            }

            if (FindPlayer(owner_client) != null)
            {
                base.on_message(message, data);
            }
            break;
        }

        case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
            base.on_message(message, data);
            if (((PlayerLaunchedMessage)data!).client == owner_client)
            {
                on_player_launched(data);
            }
            break;

        case (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
            base.on_message(message, data);
            if (((ShipDestroyedMessage)data!).client == owner_client)
            {
                fire_event((int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED, data);
            }
            break;

        case (int)CONTROLLER_MSG_ABORT_MISSION:
            base.on_message(message, data);
            on_abort_mission(data);
            break;

        case CONTENT_MSG_MISSION_START:
            activate_start_triggers();
            break;

        case CONTENT_MSG_MISSION_STARTED:
            on_mission_started(data);
            base.on_message(message, data);
            break;

        case CONTENT_MSG_NPC_CREATED:
        {
            NpcShip? ship = (NpcShip?)data;

            if (ship!.get_controller() == id)
            {
                add_ship(ship);
                set_pilot_params(ship, 0);
                fire_event(CONTENT_MSG_NPC_CREATED, data);
            }
            base.on_message(message, data);
            break;
        }

        case CONTENT_MSG_SHIP_TARGET:
        {
            ShipTargetMessage target = (ShipTargetMessage)data!;

            if (target.unknown04 == 0)
            {
                if (target.target == 1)
                {
                    result_text = 21602;
                }
                else
                {
                    result_text = (int)target.target;
                }
            }
            base.on_message(message, data);
            break;
        }

        case CONTENT_MSG_FRIENDLY_FIRE:
            if (FindPlayer(owner_client) != null && owner_player!.get_mission() == id)
            {
                on_friendly_fire((AngerMessage?)data);
            }
            break;

        default:
            base.on_message(message, data);
            break;
        }

        if (!ended)
        {
            if (!state_loaded && nav_path.active &&
                (owner_player!.get_mission() == id || IsNullID(owner_player.get_mission())))
            {
                nav_path.handle_message(message, data);
            }
            nags.handle_message(message, data);
        }

        update_result();
    }

    public virtual void set_result(int state, int text)
    {
        if (unknown2B0 != true || state != 0)
        {
            new_state_num = state;
            result_text = text;
        }
    }

    public override void succeed()
    {
        if (result_text != 0 && FindPlayer(owner_client) != null)
        {
            if (result_text == 1)
            {
                result_text = 1231;
            }

            FmtStr text = new();

            text.begin_mad_lib((uint)result_text);
            text.end_mad_lib();
            Pub.Player.DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_SUCCEEDED, true);
            owner_player!.add_rm_completed(7);
            reset_solars();
        }

        base.succeed();
    }

    public override void fail()
    {
        if (result_text == 1)
        {
            result_text = 1042;
        }

        FmtStr text = new();

        text.begin_mad_lib((uint)result_text);
        text.end_mad_lib();
        Pub.Player.DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_FAILED, true);

        foreach (ref StdPair<uint, NpcShip?> ship in npc_ships)
        {
            ship.second!.set_quiet(true);
        }

        reset_solars();
        base.fail();
    }

    public void on_friendly_fire(AngerMessage? args)
    {
        if (FindPlayer(owner_client) != null && owner_player!.ship != null && args!.playerShip == owner_player.ship.get_id() && args.hostile == 1)
        {
            foreach (string name in friendly_fire_excused)
            {
                if (find_object_id(name) == args.@object)
                {
                    return;
                }
            }

            int target_rep = 0;
            int attacker_rep = 0;
            float attitude = 0.0f;

            Pub.SpaceObj.GetRep(args.@object, ref target_rep);
            Pub.SpaceObj.GetRep(args.playerShip, ref attacker_rep);
            Pub.Reputation.GetAttitude(target_rep, attacker_rep, ref attitude);
            if (attitude > ATTITUDE_NEUTRAL_MAX)
            {
                set_result(0, 21600);
            }
            else if (attitude >= ATTITUDE_NEUTRAL_MIN)
            {
                set_result(0, 21603);
            }
        }
    }

    public virtual void update_result()
    {
        if (new_state_num == state_num)
        {
            return;
        }

        state_num = new_state_num;
        if (state_num == 0)
        {
            fail();
        }
        else if (state_num == 1)
        {
            succeed();
            if (story != null)
            {
                story.mission_event(MISSION_EVENT_END, story_state, id);
            }
        }
    }

    public void fire_event(int @event, object? data)
    {
        StdList<StdMap<uint, MissionTrigger>.Iterator>.Iterator it = active_triggers.begin();

        while (it != active_triggers.end())
        {
            MissionTrigger trigger = it.Value.Value.second;
            bool completed = false;

            foreach (int listened in trigger.events)
            {
                if (listened == @event)
                {
                    if (trigger.state == MissionTrigger.ACTIVE)
                    {
                        trigger.fire(@event, data);
                        completed = trigger.state == MissionTrigger.COMPLETE;
                    }
                    break;
                }
            }

            if (completed)
            {
                it = active_triggers.erase(it);
            }
            else
            {
                ++it;
            }
        }

        while (!pending_triggers.empty())
        {
            activate_pending_trigger(pending_triggers.begin());
        }

        pending_triggers.clear();
    }

    public void update_timers(float time)
    {
        for (StdList<MissionTimer>.Iterator timer = timers.begin(); timer != timers.end();)
        {
            timer.Value.time -= time;
            if (timer.Value.time <= 0.0f)
            {
                if (timer.Value.action != null)
                {
                    timer.Value.action.execute();
                }
                timer = timers.erase(timer);
            }
            else
            {
                ++timer;
            }
        }
    }

    public void on_abort_mission(object? data)
    {
        if (FindPlayer(owner_client) != null && ((ControllerArgPair)data!).arg1 == owner_client && owner_player!.get_mission() == id)
        {
            FmtStr text = new();

            text.begin_mad_lib((uint)result_text);
            text.end_mad_lib();
            Pub.Player.DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_FAILED, true);
            ended = true;
        }
    }

    public override void update_objective_resend(int message, object? data)
    {
        if (nav_path.active)
        {
            return;
        }
        base.update_objective_resend(message, data);
    }

    public void on_mission_response(object? data)
    {
        MissionResponseMessage args = (MissionResponseMessage)data!;

        if (args.accepted && FindPlayer(owner_client) != null)
        {
            {
                FmtStr text = new();

                Pub.Player.DisplayMissionMessage(owner_client, text, MISSION_MESSAGE_START, true);
            }

            fire_event((int)CONTROLLER_MSG_MISSION_RESPONSE, args);
            if (story != null)
            {
                story.mission_event(MISSION_EVENT_STATE, story_state, id);
            }

            uint mission = owner_player!.get_mission();
            if (!IsNullID(mission) && mission != id)
            {
                Pub.Controller.Destroy(mission);
                owner_player.end_mission(mission, MISSION_ABORTED, true);
            }

            rep_request.offered = false;
            rep_request.pending = false;
            rep_request.system = 0;
            rep_request.groups.clear();

            g_att_clamp = true;
            SetTradelaneAttacks(false);
            g_scan_clamp = true;

            ID_String npc = new();
            owner_player.start_mission(id, 0, in npc, true, (uint)save_strid);
        }
        else
        {
            fire_event((int)CONTROLLER_MSG_MISSION_RESPONSE, args);
        }
    }

    public void show_reputation_offer(object? data)
    {
        SystemEnterMessage enter = (SystemEnterMessage)data!;

        if (rep_request.pending && enter.system == rep_request.system && enter.client == owner_client)
        {
            FmtStr title = new();

            title.begin_mad_lib(21700);
            title.end_mad_lib();

            FmtStr text = new();

            text.begin_mad_lib(21701);
            text.end_mad_lib();
            Pub.Player.PopUpDialog(owner_client, title, text, 5);
            rep_request.offered = true;
        }
    }

    public void on_system_enter(object? data)
    {
        SystemEnterMessage enter = (SystemEnterMessage)data!;

        if (enter.client == owner_client && FindPlayer(owner_client) != null)
        {
            fire_event((int)CONTROLLER_MSG_SYSTEM_ENTER, data);

            PlayerShip? ship = owner_player!.ship;
            if (ship != null)
            {
                ShipSystemEnterEvent @event = new();

                @event.ship = ship.get_id();
                if (!IsNullID(enter.fromSystem))
                {
                    @event.gate = enter.gate;
                }
                else
                {
                    @event.gate = 0;
                }
                @event.system = enter.system;
                fire_event(CONTENT_MSG_SHIP_SYSTEM_ENTER, @event);
            }
        }
    }

    public void object_destroyed(object? data)
    {
        fire_event((int)CONTROLLER_MSG_OBJECT_DESTROYED, data);

        for (StdList<string>.Iterator name = friendly_fire_excused.begin(); name != friendly_fire_excused.end(); ++name)
        {
            if (find_object_id(name.Value) == ((ObjectDestroyedMessage)data!).@object)
            {
                friendly_fire_excused.erase(name);
                break;
            }
        }

        if (!is_docked_client(owner_client) && FindPlayer(owner_client) != null && owner_player!.ship == null)
        {
            ended = true;
        }
    }

    public override void on_ship_system_enter(object? data)
    {
        fire_event(CONTENT_MSG_SHIP_SYSTEM_ENTER, data);
    }

    public void move_player(in Vector position, float range)
    {
        if (FindPlayer(owner_client) == null || owner_player!.ship == null)
        {
            return;
        }

        Vector distance = owner_player.get_ship()!.get_position() - position;

        if (distance.MagnitudeSquared() > range)
        {
            Vector location = default;
            Matrix3 orientation = default;

            Pub.SpaceObj.GetLocation(owner_player.get_ship()!.get_id(), ref location, ref orientation);

            uint system = owner_player.get_system()!.get_id();
            uint ship = owner_player.get_ship()!.get_id();

            RelocateShip(ship, system, position, orientation);
        }
    }

    public void set_pilot_params(NpcShip? ship, int mode)
    {
        if (ship == null)
        {
            return;
        }

        Pub.AI.Personality personality = new();

        if (!Pub.AI.get_personality(ship.get_id(), personality))
        {
            return;
        }

        switch (mode)
        {
        case 1:
        {
            Pub.AI.Personality pilot = new();
            bool loaded;

            if (ship.pilot.IsEmpty())
            {
                NpcShipArch? arch = FindNpcShipArchByShip(ship.ship_arch, g_npc_ship_archs);
                if (arch == null)
                {
                    break;
                }
                loaded = LoadPilotPersonality(arch.pilot.id, pilot);
            }
            else
            {
                loaded = LoadPilotPersonality(ship.pilot.id, pilot);
            }

            if (loaded == true)
            {
                personality.job.flee_scene_threat_style = pilot.job.flee_scene_threat_style;
                personality.job.flee_when_hull_damaged_percent = pilot.job.flee_when_hull_damaged_percent;
                personality.job.flee_when_leader_flees_style = pilot.job.flee_when_leader_flees_style;
                personality.job.flee_no_weapons_style = pilot.job.flee_no_weapons_style;
                personality.job.scene_toughness_threshold = pilot.job.scene_toughness_threshold;
                personality.job.range_threshold = pilot.job.range_threshold;
                personality.job.loot_preference = pilot.job.loot_preference;
            }
            break;
        }

        case 0:
            personality.job.flee_scene_threat_style = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.flee_when_hull_damaged_percent = 0.0f;
            personality.job.flee_when_leader_flees_style = false;
            personality.job.flee_no_weapons_style = false;
            personality.job.scene_toughness_threshold = Pub.AI.Personality.TOUGHNESS_TYPE.HARDEST;
            personality.job.range_threshold = 0;
            personality.job.loot_preference = 0;
            break;
        }

        Pub.AI.SetPersonalityParams @params = new();

        @params.personalityValid = true;
        @params.personality.CopyFrom(personality);
        @params.stateGraph = Pub.AI.get_state_graph_id(ship.get_id());
        @params.contentCallback = ship;
        @params.directiveCallback = ship;
        Pub.AI.SubmitState(ship.get_id(), @params);
    }

    public void hold_player()
    {
        if (FindPlayer(owner_client) != null)
        {
            player_held = true;

            uint ship = owner_player!.get_ship_id();
            if (!IsNullID(ship))
            {
                Pub.SpaceObj.SetInvincible(ship, true, false, 0.0f);
            }

            nags.quiet = true;
            foreach (ref StdPair<uint, NpcShip?> npc in npc_ships)
            {
                npc.second!.set_quiet(true);
            }

            SetGcsDisabled(true);
        }
    }

    public void release_player()
    {
        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        player_held = false;
        Pub.SpaceObj.SetInvincible(owner_player!.get_ship_id(), false, true, 0.0f);
        nags.quiet = false;

        foreach (ref StdPair<uint, NpcShip?> npc in npc_ships)
        {
            npc.second!.set_quiet(false);
        }

        NpcDirectives? ship = owner_player.ship;
        if (ship != null)
        {
            DirectiveList directives = new();
            ComPtr<NpcDirective> directive = new();

            ref NpcDirective? slot = ref directive.Out();
            object? created = slot;
            CreateDirective(NPC_DIRECTIVE_AVOIDANCE, ref created);
            slot = (NpcDirective?)created;
            ((NpcAvoidanceDirective)directive.ptr!).set(true);
            directives.add(directive.ptr);
            ship.set_directives(directives, (Pub.AI.DirectivePriority)0);

            directive.Dispose();
            directives.Delete();
        }

        SetGcsDisabled(false);
    }
}

internal static partial class MissionBase_cpp
{
}
