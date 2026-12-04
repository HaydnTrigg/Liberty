#include <stdio.h>

#include <Common/FmtStr.h>
#include <Common/SMControllerEvent.h>
#include <Common/SMMessage.h>
#include <Common/StateMachineMessage.h>
#include <Server/pub.h>

#include "DestroyMission/DestroyMission.h"
#include "PlayerClasses.h"

/*
 * DestroyMission.cpp
 *
 * A random destroy mission: a state machine group of its own (RandomMission)
 * whose members are the encounters of its description, one state machine
 * group each (CreateEncounter). The states:
 *
 *	0	the mission's texts; a second later state 1
 *	1	the encounters are made and the first one is started
 *	2	they run: each reports that it has started (MSG_ENCOUNTER_STARTED)
 *		and that it has ended (MSG_ENCOUNTER_DONE; the next one starts when
 *		none runs any more) or failed (MSG_ENCOUNTER_TIMER: state 4)
 *	3	all have ended: success
 *	4	one failed: failure, for the reason it gave
 */

const char DestroyMission::NAME[] = "DestroyMission";

// The one vignette generator.
VignetteGenerator* g_vignette_generator = nullptr;

namespace
{
	// The mission's states.
	enum State
	{
		STATE_START = 0,
		STATE_MAKE_ENCOUNTERS = 1,
		STATE_RUNNING = 2,
		STATE_SUCCEEDED = 3,
		STATE_FAILED = 4,
	};

	// The time from the start to the encounters, and from one encounter's
	// end to the next one's start.
	const float START_DELAY = 1.1f;
	const float NEXT_ENCOUNTER_DELAY = 0.01f;

	// The title of the mission: one text per mission type.
	const unsigned int IDS_MISSION_TITLE = 13050;



	// The state machine group of an encounter by its id.
	EncounterGroup* FindEncounter(unsigned int id)
	{
		return static_cast<EncounterGroup*>(g_message_router->find_handler(id));
	}
}

DestroyMission::DestroyMission(const unsigned int& id, const pub::Controller::CreateParms* parms)
	: RandomMission(id, parms), info(static_cast<DestroyMissionInfo*>(const_cast<pub::Controller::CreateParms*>(parms))),
	system(GetSystemInfo(info->system)), unknown25C(false)
{
	mission_type = info->encounters.front()->mission_type;
	start();
}

DestroyMission::~DestroyMission()
{
	for (unsigned int machine : running_machines)
	{
		remove_state_machine(machine);
	}
	remove_dying_machines();
}

// The system of the first encounter that has started, else the mission's.
int DestroyMission::get_mission_system()
{
	if (running_machines.empty())
	{
		return system->get_id();
	}
	return FindEncounter(running_machines.front())->get_system();
}

int DestroyMission::get_jump_pref()
{
	return info->jump_pref;
}

bool DestroyMission::handle_event(const SMEventData* event, const int& state)
{
	switch (state)
	{
	case SM_ANY_STATE:
		break;

	case STATE_START:
		if (IsEnterEvent(event))
		{
			mission_title.clear();
			mission_offer.clear();
			mission_title.begin_mad_lib(IDS_MISSION_TITLE + info->encounters.front()->mission_type);
			mission_title.end_mad_lib();
			mission_offer = info->text;

			StateMachineMessage timeout(SMM_TIMEOUT);
			send_delayed_message_to_me(&timeout, START_DELAY, SM_SCOPE_CURRENT_STATE, 0);
			return true;
		}
		if (GetStateMessage(event, get_state(), SMM_TIMEOUT) != nullptr)
		{
			set_state(STATE_MAKE_ENCOUNTERS);
			return true;
		}
		return false;

	case STATE_MAKE_ENCOUNTERS:
		if (IsEnterEvent(event))
		{
			start_encounters();
			start_next_encounter();
			return true;
		}
		return false;

	case STATE_RUNNING:
		if (const StateMachineMessage* failed = GetStateMessage(event, get_state(), MSG_ENCOUNTER_TIMER))
		{
			const unsigned int machine = failed->get_sender();
			running_machines.remove(machine);
			remove_state_machine(machine);
			failure_reason = static_cast<const EncounterTimerMessage*>(failed)->value;
			set_state(STATE_FAILED);
			return true;
		}
		if (const StateMachineMessage* done = GetStateMessage(event, get_state(), MSG_ENCOUNTER_DONE))
		{
			end_encounter(done->get_sender());
			if (running_machines.empty() && starting_machines.empty())
			{
				if (pending_machines.empty())
				{
					set_state(STATE_SUCCEEDED);
				}
				else
				{
					start_next_encounter();
				}
			}
			return true;
		}
		return false;

	case STATE_SUCCEEDED:
		if (IsEnterEvent(event))
		{
			succeed();
			return true;
		}
		return false;

	case STATE_FAILED:
		if (IsEnterEvent(event))
		{
			mission_failed(failure_reason);
			return true;
		}
		return false;

	default:
		return false;
	}

	// Every state: the encounters' reports and the controller's messages.
	if (const StateMachineMessage* started = GetStateMessage(event, get_state(), MSG_ENCOUNTER_STARTED))
	{
		if (running_machines.empty())
		{
			set_state(STATE_RUNNING);
		}
		starting_machines.remove(started->get_sender());
		running_machines.insert(started->get_sender());
		return true;
	}

	if (GetStateMessage(event, get_state(), MSG_UNKNOWN_1128) != nullptr)
	{
		unknown25C = true;
		refresh_objectives();
		return true;
	}

	if (event->get_event_type() != SM_EVENT_USER)
	{
		return false;
	}

	const SMControllerEvent* controller = static_cast<const SMControllerEvent*>(event);

	switch (controller->event)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		refresh_objectives();
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
		// A player's ship counts only while no encounter runs.
		if (!running_machines.empty())
		{
			return true;
		}
		break;

	case CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
	{
		EncounterEventMessage message(*static_cast<const unsigned int*>(controller->data));
		for (unsigned int machine : running_machines)
		{
			send_immediate_message(&message, machine);
		}
		break;
	}

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		// Single player only: before the first encounter has started or while
		// it runs.
		const ContentSaveData* save = static_cast<const ContentSaveData*>(controller->data);
		if (pub::SinglePlayer() && save->client == owner_player->get_client() &&
			(running_machines.empty() || FindEncounter(running_machines.front())->is_running()))
		{
			fprintf(save->file, "[RandomMission]\n");
			fprintf(save->file, "type = %s\n", NAME);
			info->save(save->file);
		}
		break;
	}

	default:
		break;
	}

	RandomMission::handle_event(event, SM_ANY_STATE);
	return true;
}

// A state machine group for each encounter of the description, added to the
// mission's group; they wait in pending_machines to be started.
void DestroyMission::start_encounters()
{
	for (RefPtr<EncounterDesc>& encounter : info->encounters)
	{
		EncounterGroup* group = nullptr;

		encounter->mission = this;
		CreateEncounter(encounter.object, group);

		add_state_machine(group);
		pending_machines.insert(group->get_id());
	}
}

void DestroyMission::start_next_encounter()
{
	if (pending_machines.empty())
	{
		return;
	}

	const unsigned int machine = pending_machines.front();
	starting_machines.insert(machine);
	pending_machines.remove(machine);

	StateMachineMessage message(MSG_ENCOUNTER_START);
	send_delayed_message(&message, NEXT_ENCOUNTER_DELAY, machine);
}

void DestroyMission::end_encounter(unsigned int id)
{
	running_machines.remove(id);
	remove_state_machine(id);
}

// The failure reasons are EncounterTimerMessage's values and RandomMission's
// results (1 aborted, 2 / 3 the players' ships destroyed, 14 the player left
// the game).
unsigned int DestroyMission::get_failure_text(int reason)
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

// The players hear why the mission failed (the first player's client gets
// the message).
void DestroyMission::mission_failed(int reason)
{
	FmtStr text;
	text.begin_mad_lib(get_failure_text(reason));
	if (!player_list.empty())
	{
		pub::Player::DisplayMissionMessage(player_list.front()->get_client(), text, MISSION_MESSAGE_FAILURE, true);
	}

	RandomMission::mission_failed(reason);
}

void DestroyMission::player_failed(unsigned int player, int reason)
{
	FmtStr text;
	text.begin_mad_lib(get_failure_text(reason));
	pub::Player::DisplayMissionMessage(player, text, MISSION_MESSAGE_FAILURE, false);

	RandomMission::player_failed(player, reason);
}

void DestroyMission::succeed()
{
	reward = info->reward;
	RandomMission::succeed();
}

void DestroyMission::end_mission()
{
	for (unsigned int machine : running_machines)
	{
		FindEncounter(machine)->clean_up();
	}

	RandomMission::end_mission();
}
