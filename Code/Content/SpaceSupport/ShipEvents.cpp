#include <Server/ControllerMessages.h>
#include <Server/Space/SpaceMessages.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * ShipEvents.cpp
 *
 * The delayed AI events of the NPC ships: a ship that just said a line is
 * quiet for a while, and the lead and tether reports of the AI come back to
 * the ship 30 seconds later (one waiting event per ship, on SpaceSupport's
 * timer). The comm line a ship waits for the end of reports its target.
 */

NpcShipEvents NpcShipEvents::instance;

namespace
{
	// The delay of a lead or tether report.
	const float REPORT_DELAY = 30.0f;

	// No lead / follow / tether status.
	const pub::AI::ContentCallback::LeadProgressType NO_LEAD = static_cast<pub::AI::ContentCallback::LeadProgressType>(0);
	const pub::AI::ContentCallback::FollowStatusType NO_FOLLOW =
		static_cast<pub::AI::ContentCallback::FollowStatusType>(0);
	const pub::AI::ContentCallback::TetherStatusType NO_TETHER =
		static_cast<pub::AI::ContentCallback::TetherStatusType>(0);

	// The event kinds.
	const int EVENT_QUIET = 0;
	const int EVENT_LEAD = 1;
	const int EVENT_FOLLOW = 2;
	const int EVENT_TETHER = 3;

	// Starts SpaceSupport's timer of an event.
	void StartTimer(unsigned int id, float seconds)
	{
		pub::Controller::TimerExpired timer(id);

		pub::SetTimer(g_space_support_id, timer, seconds);
	}
}

void NpcShipEvents::receive(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_TIMER_EXPIRED:
	{
		const pub::Controller::TimerExpired* timer = static_cast<const pub::Controller::TimerExpired*>(data);

		for (iterator it = begin(); it != end(); ++it)
		{
			if (it->timer != timer->id)
			{
				continue;
			}

			NpcShip* npc = it->npc;

			switch (it->kind)
			{
			case EVENT_QUIET:
				npc->set_quiet(false);
				break;

			case EVENT_LEAD:
				last_lead = NO_LEAD;
				npc->lead_object_event(npc->id, it->object, it->lead, it->distance, it->position);
				break;

			case EVENT_FOLLOW:
				last_follow = NO_FOLLOW;
				npc->follow_event(npc->id, it->object, it->follow, it->distance);
				break;

			case EVENT_TETHER:
				last_tether = NO_TETHER;
				npc->tether_object_event(npc->id, it->object, it->tether, it->position);
				break;
			}
			if (it->kind >= EVENT_QUIET && it->kind <= EVENT_TETHER)
			{
				it->timer = 0;
			}
			return;
		}
		break;
	}

	case CONTROLLER_MSG_OBJECT_DESTROYED:
	{
		const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);

		for (iterator it = begin(); it != end(); ++it)
		{
			if (it->npc->id == destroyed->object)
			{
				erase(it);
				return;
			}
		}
		break;
	}

	case CONTROLLER_MSG_COMM_COMPLETE:
	{
		// The line the ship waited for was said.
		const CommCompleteMessage* done = static_cast<const CommCompleteMessage*>(data);

		for (iterator it = begin(); it != end(); ++it)
		{
			if (it->npc->id == done->arg1 && it->report_line == static_cast<int>(done->arg3) && done->result == 0)
			{
				it->npc->report_target();
				return;
			}
		}
		break;
	}
	}
}

void NpcShipEvents::set_report_line(NpcShip* npc, int value)
{
	for (iterator it = begin(); it != end(); ++it)
	{
		if (it->npc->id == npc->id)
		{
			it->report_line = value;
			return;
		}
	}

	NpcShipEvent event;

	event.npc = npc;
	event.timer = 0;
	event.report_line = value;
	push_back(event);
}

void NpcShipEvents::cancel(NpcShip* npc)
{
	for (iterator it = begin(); it != end(); ++it)
	{
		if (it->npc->id == npc->id)
		{
			it->timer = 0;
			return;
		}
	}
}

// The ship is quiet for 'delay' seconds; the statuses said are forgotten.
void NpcShipEvents::delay(NpcShip* npc, float delay)
{
	const unsigned int id = NextTimerId();

	npc->set_quiet(true);
	npc->report_countdown = 5;

	iterator it = begin();

	while (it != end() && it->npc->id != npc->id)
	{
		++it;
	}
	if (it == end())
	{
		NpcShipEvent event;

		event.npc = npc;
		event.report_line = 0;
		it = insert(end(), event);
	}
	it->timer = id;
	it->kind = EVENT_QUIET;

	last_lead = NO_LEAD;
	last_follow = NO_FOLLOW;
	last_tether = NO_TETHER;
	StartTimer(id, delay);
}

void NpcShipEvents::delay_lead(NpcShip* npc, unsigned int object, pub::AI::ContentCallback::LeadProgressType lead,
	float distance, const Vector& position)
{
	const unsigned int id = NextTimerId();
	iterator it = begin();

	while (it != end() && it->npc->id != npc->id)
	{
		++it;
	}
	if (it == end())
	{
		NpcShipEvent event;

		event.npc = npc;
		event.report_line = 0;
		it = insert(end(), event);
	}
	it->kind = EVENT_LEAD;
	it->timer = id;
	it->object = object;
	it->lead = lead;
	it->distance = distance;
	it->position = position;

	StartTimer(id, REPORT_DELAY);
	last_lead = lead;
}

void NpcShipEvents::delay_tether(NpcShip* npc, unsigned int object, pub::AI::ContentCallback::TetherStatusType tether,
	const Vector& position)
{
	const unsigned int id = NextTimerId();
	iterator it = begin();

	while (it != end() && it->npc->id != npc->id)
	{
		++it;
	}
	if (it == end())
	{
		NpcShipEvent event;

		event.npc = npc;
		event.report_line = 0;
		it = insert(end(), event);
	}
	it->kind = EVENT_TETHER;
	it->timer = id;
	it->object = object;
	it->tether = tether;
	it->position = position;

	StartTimer(id, REPORT_DELAY);
	last_tether = tether;
}
