#include <algorithm>

#include <Common/SMControllerEvent.h>
#include <Common/SMEventData.h>
#include <Common/SMMessage.h>
#include <Common/StateMachineMessage.h>

#include "EncounterClasses.h"
#include "PlayerClasses.h"

/*
 * StateMachineHelpers.cpp
 *
 * The triggers of the encounters: StateTrigger, a state machine that waits
 * for a condition and then sends its receiver a TriggerMessage, its three
 * conditions (a player's ship near a point, a time, no player's ship near a
 * point any more), and TriggerGroup, the state machine group that keeps the
 * ids of its triggers and drops those of a state when the state changes.
 */

// The message type of TriggerMessage.
const unsigned int SMM_TRIGGER = StateMachineMessage::GenerateUniqueMessageType();

namespace
{
	// The states of a trigger.
	enum TriggerState
	{
		TRIGGER_START = 0,
		TRIGGER_WAIT = 1,
		TRIGGER_FIRE = 2,
		TRIGGER_DELAY = 3,
		TRIGGER_DONE = 4,
	};


	// Whether the event is a controller's heartbeat (the triggers test their
	// conditions on it).
	bool IsHeartbeat(const SMEventData* event)
	{
		return event->get_event_type() == SM_EVENT_USER &&
			static_cast<const SMControllerEvent*>(event)->event == CONTROLLER_MSG_HEARTBEAT;
	}

	// The squared distance of a player's ship in 'system' from 'position'
	// (false if the player has no ship there).
	bool GetPlayerDistance(const MPlayer* player, unsigned int system, const Vector& position, float& distance_sq)
	{
		if (player->get_ship() == nullptr || player->get_system()->get_id() != system)
		{
			return false;
		}
		distance_sq = (player->get_ship()->get_position() - position).magnitude_squared();
		return true;
	}
}

StateMachineMessage* TriggerMessage::clone() const
{
	return new TriggerMessage(*this);
}

// ---- StateTrigger -------------------------------------------------------

StateTrigger::StateTrigger(unsigned int id, unsigned int receiver, bool once, float delay)
	: StateMachineMessageHandler(g_message_router), receiver(receiver), object(0), once(once), delay(delay), id(id)
{
}

void StateTrigger::set_object(unsigned int object)
{
	this->object = object;
}

bool StateTrigger::handle_event(const SMEventData* event, const int& state)
{
	switch (state)
	{
	case TRIGGER_START:
		on_start(event, state);
		break;
	case TRIGGER_WAIT:
		on_wait(event, state);
		break;
	case TRIGGER_FIRE:
		on_fire(event, state);
		break;
	case TRIGGER_DELAY:
		on_delay(event, state);
		break;
	case TRIGGER_DONE:
		on_done(event, state);
		break;
	}
	return false;
}

bool StateTrigger::on_start(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_START || !IsEnterEvent(event))
	{
		return false;
	}
	set_state(TRIGGER_WAIT);
	return true;
}

bool StateTrigger::on_fire(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_FIRE || !IsEnterEvent(event))
	{
		return false;
	}

	fire();
	if (once)
	{
		set_state(TRIGGER_DONE);
	}
	else if (delay > 0.0f)
	{
		set_state(TRIGGER_DELAY);
	}
	else
	{
		set_state(TRIGGER_WAIT);
	}
	return true;
}

bool StateTrigger::on_delay(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_DELAY || !IsHeartbeat(event))
	{
		return false;
	}
	if (delay < GetTimeDifference(GetGameTime(), fire_time))
	{
		set_state(TRIGGER_WAIT);
	}
	return true;
}

bool StateTrigger::on_done(const SMEventData* event, const int& state)
{
	return false;
}

void StateTrigger::fire()
{
	fire_time = GetGameTime();

	TriggerMessage message(id, fire_time != NO_TIME && once, object);
	send_delayed_message(&message, 0.01f, receiver);
}

// ---- The conditions -----------------------------------------------------

PlayerNearTrigger::PlayerNearTrigger(unsigned int id, unsigned int receiver, unsigned int system, const Vector& position,
	float radius, const std::vector<MPlayer*>* players)
	: StateTrigger(id, receiver, true, 1.0f), position(position), radius_sq(radius * radius), system(system),
	players(players)
{
}

// Fires for the first player's ship within the radius.
bool PlayerNearTrigger::on_wait(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_WAIT || !IsHeartbeat(event))
	{
		return false;
	}

	for (const MPlayer* player : *players)
	{
		float distance_sq;
		if (GetPlayerDistance(player, system, position, distance_sq) && distance_sq <= radius_sq)
		{
			set_object(player->get_ship_id());
			set_state(TRIGGER_FIRE);
			break;
		}
	}
	return true;
}

TimerTrigger::TimerTrigger(unsigned int id, unsigned int receiver, float time)
	: StateTrigger(id, receiver, true, 1.0f), time(time)
{
}

// Armed, it sends itself a time-out; it fires when the time-out comes back
// in the same state.
bool TimerTrigger::on_wait(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_WAIT)
	{
		return false;
	}

	if (IsEnterEvent(event))
	{
		StateMachineMessage timeout(SMM_TIMEOUT);
		send_delayed_message_to_me(&timeout, time, SM_SCOPE_CURRENT_STATE, 0);
		return true;
	}

	if (GetStateMessage(event, get_state(), SMM_TIMEOUT) == nullptr)
	{
		return false;
	}
	set_state(TRIGGER_FIRE);
	return true;
}

PlayerFarTrigger::PlayerFarTrigger(unsigned int id, unsigned int receiver, unsigned int system, const Vector& position,
	float radius, const std::vector<MPlayer*>* players)
	: StateTrigger(id, receiver, true, 1.0f), position(position), radius_sq(radius * radius), system(system),
	players(players)
{
}

// Fires once no player's ship is within the radius; the object is the last
// listed ship that is still within 100000 of the point.
bool PlayerFarTrigger::on_wait(const SMEventData* event, const int& state)
{
	if (state != TRIGGER_WAIT || !IsHeartbeat(event))
	{
		return false;
	}

	const MPlayer* last = nullptr;
	for (const MPlayer* player : *players)
	{
		float distance_sq;
		if (!GetPlayerDistance(player, system, position, distance_sq))
		{
			continue;
		}
		if (distance_sq <= radius_sq)
		{
			return true;
		}
		if (distance_sq < 1.0e10f)
		{
			last = player;
		}
	}

	if (last != nullptr)
	{
		set_object(last->get_ship_id());
	}
	set_state(TRIGGER_FIRE);
	return true;
}

// ---- TriggerGroup -------------------------------------------------------

TriggerGroup::TriggerGroup(IMessageRouter* router) : StateMachineGroup(router)
{
}

TriggerGroup::~TriggerGroup()
{
	remove_all(triggers);
	remove_all(state_triggers);
}

// StateMachine's state change, with the triggers of the state that is left
// removed after its exit event.
void TriggerGroup::handle_state_change()
{
	while (is_state_change_pending())
	{
		const SMEventData exit_event(SM_EVENT_EXIT);
		handle_event(&exit_event, get_state());
		remove_all(state_triggers);

		complete_state_change();

		const SMEventData enter_event(SM_EVENT_ENTER);
		handle_event(&enter_event, get_state());
	}
}

void TriggerGroup::remove_trigger(unsigned int id)
{
	remove_state_machine(id);

	std::vector<unsigned int>::iterator it = std::remove(state_triggers.begin(), state_triggers.end(), id);
	if (it != state_triggers.end())
	{
		state_triggers.erase(it, state_triggers.end());
		return;
	}

	it = std::remove(triggers.begin(), triggers.end(), id);
	triggers.erase(it, triggers.end());
}

void TriggerGroup::add_state_trigger(StateMachineMessageHandler* machine)
{
	add_state_machine(machine);
	state_triggers.push_back(machine->get_id());
}

void TriggerGroup::add_trigger(StateMachineMessageHandler* machine)
{
	add_state_machine(machine);
	triggers.push_back(machine->get_id());
}
