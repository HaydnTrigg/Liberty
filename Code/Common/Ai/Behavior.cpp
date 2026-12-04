#include <Common/PathfindManager.h>

#include "AiInternal.h"

/*
 * Behavior.cpp
 *
 * The base of the AI behaviours: what every behaviour keeps (its ship, the
 * manager and the pilot) and the defaults of the player's input.
 */

Behavior::Behavior(int type)
{
	this->type = type;
	status = 2;
	result = 1;
	owner_id = 0;
	owner = nullptr;
	state = nullptr;
	db = nullptr;
	dt = 0.0f;
	unknown29 = false;
	finished = false;
	directed = false;
}

Behavior::~Behavior()
{
}

// The part of every behaviour's init that keeps the ship, the manager and the
// pilot's state.
bool Behavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	if (!o || !s)
	{
		return false;
	}

	owner = o;
	owner_id = o->get_id();
	state = s;
	mgr = m;
	return true;
}

void Behavior::activate()
{
	status = 1;
	result = 1;
	finished = false;
	dt = 0.0f;
}

void Behavior::deactivate()
{
	if (PathfindManager* pathfind = mgr->pathfindManager)
	{
		pathfind->target = 0;
	}
	unknown29 = false;
}

// The afterburner, not while the ship cruises - only while its cruise engine
// is still charging.
void Behavior::update_afterburner(bool on)
{
	bool cruise = false;
	bool charging = false;

	state->ship.get()->is_cruise_active(cruise, charging);
	if (!cruise || charging)
	{
		if (on)
		{
			state->thrust.engage_afterburner(true);
			state->thrust.set_throttle(1.0f, charging ? 2 : 0);
		}
		else
		{
			state->thrust.engage_afterburner(false);
		}
	}
}

// The player's maneuvers: a behaviour the player cannot pick answers 2.
int Behavior::check(float)
{
	return 2;
}

void Behavior::update_slide_strafe_burst(StrafeDir dir)
{
	state->thrust.set_strafe_dir(dir);
}

void Behavior::finish()
{
	finished = true;
	directed = false;
}

void Behavior::set_avoidance(bool enable, int what)
{
	mgr->pathfindManager->set_avoidance(enable, what);
}
