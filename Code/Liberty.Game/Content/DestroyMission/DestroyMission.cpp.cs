
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DestroyMission_cpp;

public partial class DestroyMission
{
    public DestroyMission(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        info = new RefPtr<DestroyMissionInfo>((DestroyMissionInfo?)parms);
        system = GetSystemInfo(info.@object!.system);
        unknown25C = false;

        mission_type = info.@object.encounters.front().@object!.mission_type;
        start();
    }

    protected override void Destruct()
    {
        foreach (uint machine in running_machines)
        {
            remove_state_machine(machine);
        }
        remove_dying_machines();
        objectives.Delete();
        info.Delete();
        base.Destruct();
    }

    public override int get_mission_system()
    {
        if (running_machines.empty())
        {
            return (int)system!.get_id();
        }
        return (int)FindEncounter(running_machines.front())!.get_system();
    }

    public override int get_jump_pref()
    {
        return info.@object!.jump_pref;
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        switch (state)
        {
            case SM_ANY_STATE:
                break;

            case (int)State.STATE_START:
                if (IsEnterEvent(@event))
                {
                    mission_title.clear();
                    mission_offer.clear();
                    mission_title.begin_mad_lib(IDS_MISSION_TITLE + info.@object!.encounters.front().@object!.mission_type);
                    mission_title.end_mad_lib();
                    mission_offer.CopyFrom(info.@object.text);

                    StateMachineMessage timeout = new(SMM_TIMEOUT);
                    send_delayed_message_to_me(timeout, START_DELAY, SM_SCOPE_CURRENT_STATE, 0);
                    return true;
                }
                if (GetStateMessage(@event, get_state(), SMM_TIMEOUT) != null)
                {
                    set_state((int)State.STATE_MAKE_ENCOUNTERS);
                    return true;
                }
                return false;

            case (int)State.STATE_MAKE_ENCOUNTERS:
                if (IsEnterEvent(@event))
                {
                    start_encounters();
                    start_next_encounter();
                    return true;
                }
                return false;

            case (int)State.STATE_RUNNING:
            {
                StateMachineMessage? failed = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_TIMER);
                if (failed != null)
                {
                    uint machine = failed.get_sender();
                    running_machines.remove(machine);
                    remove_state_machine(machine);
                    failure_reason = (int)((EncounterTimerMessage)failed).value;
                    set_state((int)State.STATE_FAILED);
                    return true;
                }
                StateMachineMessage? done = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_DONE);
                if (done != null)
                {
                    end_encounter(done.get_sender());
                    if (running_machines.empty() && starting_machines.empty())
                    {
                        if (pending_machines.empty())
                        {
                            set_state((int)State.STATE_SUCCEEDED);
                        }
                        else
                        {
                            start_next_encounter();
                        }
                    }
                    return true;
                }
                return false;
            }

            case (int)State.STATE_SUCCEEDED:
                if (IsEnterEvent(@event))
                {
                    succeed();
                    return true;
                }
                return false;

            case (int)State.STATE_FAILED:
                if (IsEnterEvent(@event))
                {
                    mission_failed(failure_reason);
                    return true;
                }
                return false;

            default:
                return false;
        }

        StateMachineMessage? started = GetStateMessage(@event, get_state(), MSG_ENCOUNTER_STARTED);
        if (started != null)
        {
            if (running_machines.empty())
            {
                set_state((int)State.STATE_RUNNING);
            }
            starting_machines.remove(started.get_sender());
            running_machines.insert(started.get_sender());
            return true;
        }

        if (GetStateMessage(@event, get_state(), MSG_UNKNOWN_1128) != null)
        {
            unknown25C = true;
            refresh_objectives();
            return true;
        }

        if (@event!.get_event_type() != SM_EVENT_USER)
        {
            return false;
        }

        SMControllerEvent controller = (SMControllerEvent)@event;

        switch (controller.@event)
        {
            case (int)CONTROLLER_MSG_HEARTBEAT:
                refresh_objectives();
                break;

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
                if (!running_machines.empty())
                {
                    return true;
                }
                break;

            case (int)CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
            {
                EncounterEventMessage message = new((uint)controller.data!);
                foreach (uint machine in running_machines)
                {
                    send_immediate_message(message, machine);
                }
                break;
            }

            case (int)CONTROLLER_MSG_WRITE_SAVE:
            {
                ContentSaveData save = (ContentSaveData)controller.data!;
                if (Pub.SinglePlayer() && save.client == owner_player!.get_client() &&
                    (running_machines.empty() || FindEncounter(running_machines.front())!.is_running()))
                {
                    CFile.fprintf(save.file!, "[RandomMission]\n");
                    CFile.fprintf(save.file!, "type = %s\n", NAME);
                    info.@object!.save(save.file);
                }
                break;
            }

            default:
                break;
        }

        base.handle_event(@event, SM_ANY_STATE);
        return true;
    }

    public void start_encounters()
    {
        foreach (RefPtr<EncounterDesc> encounter in info.@object!.encounters)
        {
            EncounterGroup? group = null;

            encounter.@object!.mission = this;
            CreateEncounter(encounter.@object, ref group);

            add_state_machine(group);
            pending_machines.insert(group!.get_id());
        }
    }

    public void start_next_encounter()
    {
        if (pending_machines.empty())
        {
            return;
        }

        uint machine = pending_machines.front();
        starting_machines.insert(machine);
        pending_machines.remove(machine);

        StateMachineMessage message = new(MSG_ENCOUNTER_START);
        send_delayed_message(message, NEXT_ENCOUNTER_DELAY, machine);
    }

    public void end_encounter(uint id)
    {
        running_machines.remove(id);
        remove_state_machine(id);
    }

    public virtual uint get_failure_text(int reason)
    {
        switch (reason)
        {
            case 0:
                return 13085;
            case 1:
                return 13086;
            case 2:
                return 13087;
            case 3:
                return 13088;
            case 4:
                return 13089;
            case 5:
                return 13090;
            case 6:
                return 13096;
            case 7:
                return 13097;
            case 8:
                return 13098;
            case 9:
                return 13091;
            case 10:
                return 13092;
            case 11:
            case 13:
                return 13093;
            case 12:
                return 13094;
            case 14:
                return 13095;
            default:
                return 1;
        }
    }

    public override void mission_failed(int reason)
    {
        FmtStr text = new();
        text.begin_mad_lib(get_failure_text(reason));
        if (!player_list.empty())
        {
            Pub.Player.DisplayMissionMessage(player_list.front()!.get_client(), text, MISSION_MESSAGE_FAILURE, true);
        }

        base.mission_failed(reason);
    }

    public override void player_failed(uint player, int reason)
    {
        FmtStr text = new();
        text.begin_mad_lib(get_failure_text(reason));
        Pub.Player.DisplayMissionMessage(player, text, MISSION_MESSAGE_FAILURE, false);

        base.player_failed(player, reason);
    }

    public override void succeed()
    {
        reward = info.@object!.reward;
        base.succeed();
    }

    public override void end_mission()
    {
        foreach (uint machine in running_machines)
        {
            FindEncounter(machine)!.clean_up();
        }

        base.end_mission();
    }
}

internal static partial class DestroyMission_cpp
{
    public enum State
    {
        STATE_START = 0,
        STATE_MAKE_ENCOUNTERS = 1,
        STATE_RUNNING = 2,
        STATE_SUCCEEDED = 3,
        STATE_FAILED = 4,
    }

    internal const float START_DELAY = 1.1f;
    internal const float NEXT_ENCOUNTER_DELAY = 0.01f;
    internal const uint IDS_MISSION_TITLE = 13050;

    internal static EncounterGroup? FindEncounter(uint id)
    {
        return (EncounterGroup?)g_message_router!.find_handler(id);
    }
}
