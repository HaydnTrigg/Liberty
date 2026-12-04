#include <stdio.h>

#include <vector>

#include <Common/INI_Reader.h>
#include <Server/Space/SpaceMessages.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/NavPath.cpp
 *
 * The nav path of a story mission ("nnpath" of [MissionState]): objectives
 * that lead the player to a target - a position in a system, or an object
 * of the mission by name - through the jump gates and holes on the way
 * (GetNextJump) and the trade lanes of each system (PlanWaypoints). The
 * path is planned again every second and whenever the player launches,
 * comes into a system or starts a mission.
 *
 * The state (path_state): 1 loaded, 2 the path is new, 3 sent, 4 the player
 * is in a trade lane or docked (the path waits), 5 he has arrived.
 */

namespace
{
	// How often the path is planned again, in seconds.
	const float NAV_PATH_INTERVAL = 1.0f;

	// The most legs PlanWaypoints may give, and how much farther from the
	// target object than its radius the path ends.
	const int NAV_PATH_MAX_LEGS = 25;
	const float NAV_PATH_TARGET_MARGIN = 200.0f;
}

// The mission's messages while a path is set; the state.
int MissionNavPath::handle_message(int message, const void* data)
{
	if (!active)
	{
		return path_state;
	}

	// Plans the path again in a second.
	auto start_timer = [this]()
	{
		timer_id = NextTimerId();
		pub::Controller::TimerExpired timer(timer_id);
		pub::SetTimer(owner->id, timer, NAV_PATH_INTERVAL);
	};

	switch (message)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		if (path_state == 1)
		{
			start_timer();
			path_state = 2;
		}
		break;

	case CONTROLLER_MSG_TRADELANE_ENTER:
		if (path_state == 3 && FindPlayer(owner->owner_client))
		{
			const unsigned int ship = static_cast<const TradelaneMessage*>(data)->ship;
			if (ship == owner->owner_player->get_ship_id() && !IsNullID(ship))
			{
				path_state = 4;
				send_path_objectives(true, false);
			}
		}
		break;

	case CONTROLLER_MSG_BASE_EXIT:
	{
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		if (path_state == 3 && owner->owner_client == args->client && !IsNullID(owner->owner_client))
		{
			path_state = 4;
		}
		break;
	}

	case CONTROLLER_MSG_TRADELANE_LEAVE:
		if (path_state == 4 && FindPlayer(owner->owner_client))
		{
			const unsigned int ship = static_cast<const TradelaneMessage*>(data)->ship;
			if (ship == owner->owner_player->get_ship_id() && !IsNullID(ship))
			{
				start_timer();
				path_state = 3;
			}
		}
		break;

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		if (owner->owner_client == static_cast<const PlayerLaunchedMessage*>(data)->client &&
			!IsNullID(owner->owner_client))
		{
			if (path_state == 4)
			{
				start_timer();
				path_state = 3;
			}
			if (owner->owner_player->get_system_id() == target_system)
			{
				target_id = owner->find_object_id(target_name);
			}

			plan_path();
			send_path_objectives(false, true);
			start_timer();
		}
		break;

	case CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
		if (owner->owner_client == static_cast<const ShipDestroyedMessage*>(data)->client &&
			!IsNullID(owner->owner_client))
		{
			target_id = 0;
		}
		break;

	case CONTROLLER_MSG_SYSTEM_EXIT:
		clear_path();
		send_path_objectives(false, false);
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
	{
		const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);
		if (owner->owner_client == enter->client && FindPlayer(owner->owner_client))
		{
			if (enter->system != target_system)
			{
				target_id = 0;
				break;
			}
			if (target_name.len != 0)
			{
				target_id = owner->find_object_id(target_name);
			}

			plan_path();
			send_path_objectives(false, true);
			start_timer();
		}
		break;
	}

	case CONTROLLER_MSG_TIMER_EXPIRED:
		if (static_cast<const pub::Controller::TimerExpired*>(data)->id == timer_id && path_state != 4)
		{
			plan_path();
			send_path_objectives(false, false);
			start_timer();
		}
		break;

	case CONTENT_MSG_MISSION_STARTED:
	{
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		if (args->client == owner->owner_client && (args->id == owner->id || IsNullID(args->id)))
		{
			plan_path();
			send_path_objectives(false, false);
			start_timer();
		}
		break;
	}
	}

	return path_state;
}

void MissionNavPath::save(FILE* file)
{
	fprintf(file, "nnpath = %u, %u, %f, %f, %f, %s, %u\n", path_ids, arrival_ids, target_position.x, target_position.y, target_position.z,
		target_name.data, target_system);
}

// "nnpath = <first ids>, <last ids>, <x>, <y>, <z>, <object>, <system>"
void MissionNavPath::load_path(INI_Reader& ini, Mission* mission)
{
	path_ids = ini.get_value_int(0);
	arrival_ids = ini.get_value_int(1);
	target_position = Vector(ini.get_value_float(2), ini.get_value_float(3), ini.get_value_float(4));
	if (!ini.is_value_empty(5))
	{
		target_name = ini.get_value_string(5);
	}
	target_system = ini.get_value_int(6);
	path_state = 1;
	active = true;
	owner = mission;
}

// The path from the player to the target - in the target's system to the
// target object (its place and radius) or position, elsewhere to the jump
// gate (or else hole) towards it - and its objectives. In the target's
// system a path of one leg is the arrival: the last objective's ids, and
// the state 5 once.
void MissionNavPath::plan_path()
{
	if (!FindPlayer(owner->owner_client))
	{
		return;
	}

	SystemInfo* system = owner->owner_player->get_system();
	if (!system)
	{
		return;
	}

	unsigned int target = 0;
	Vector position;

	if (system->get_id() == target_system)
	{
		if (owner->owner_player->ship && target_name.len != 0)
		{
			if (IsNullID(target_id))
			{
				target_id = owner->find_object_id(target_name);
				if (!IsNullID(target_id))
				{
					Vector center;
					pub::SpaceObj::GetRadius(target_id, target_radius, center);
				}
			}
			target = target_id;

			Matrix orientation;
			pub::SpaceObj::GetLocation(target, target_position, orientation);
		}
		position = target_position;
	}
	else
	{
		target = GetNextJump(system->get_id(), target_system, 1);
		if (IsNullID(target))
		{
			target = GetNextJump(system->get_id(), target_system, 0);
		}
		GetJumpPosition(system->get_id(), target, position);
	}

	clear_path();
	PlanWaypoints(system, owner->owner_player->get_position(), position, legs, NAV_PATH_MAX_LEGS,
		target_radius + NAV_PATH_TARGET_MARGIN, false);

	int ids = path_ids;
	if (legs.size() <= 1 && system->get_id() == target_system)
	{
		ids = arrival_ids;
		if (!has_arrived)
		{
			has_arrived = true;
			path_state = 5;
		}
	}

	owner->set_route_objectives(system, &legs, &objectives, path_ids, ids, ids, target, NAV_STATE_FIRST, NAV_STATE_NEXT,
		NAV_STATE_FIRST, nullptr);
}

// Sends the path's objectives to the player (without the first one with
// 'skip_first'). The first one sent is the current one: state 58 when the
// path is new or the player has arrived (then the state is 3), 26 with
// 'arrived', else 10; the others 9.
void MissionNavPath::send_path_objectives(bool skip_first, bool arrived)
{
	const int count = static_cast<int>(objectives.size()) - (skip_first ? 1 : 0);
	if (count <= 0)
	{
		return;
	}

	// As shipped: 'count' is sent even when fewer objectives have a text
	// (the rest stay empty).
	std::vector<pub::Player::MissionObjective> list(count);
	int shown = 0;

	for (ObjectiveList::List::iterator it = objectives.begin(); it != objectives.end(); ++it)
	{
		if (skip_first && it == objectives.begin())
		{
			continue;
		}
		if (!(*it)->update_text())
		{
			continue;
		}

		int state;
		if (path_state == 2 || path_state == 5)
		{
			state = shown == 0 ? NAV_STATE_NEW_PATH : NAV_STATE_NEXT;
			path_state = 3;
		}
		else if (arrived)
		{
			state = shown == 0 ? NAV_STATE_ARRIVED : NAV_STATE_NEXT;
			path_state = 3;
		}
		else
		{
			state = shown == 0 ? NAV_STATE_CURRENT : NAV_STATE_NEXT;
		}
		(*it)->objective.unknown00 = state;

		list[shown] = (*it)->objective;
		shown++;
	}

	pub::Player::SetMissionObjectives(owner->owner_client, owner->id, list.data(), count, owner->mission_title,
		owner->mission_type, owner->mission_offer);
}

// Clears the path.
void MissionNavPath::reset()
{
	active = false;
	clear_path();
	target_id = 0;
	target_name = nullptr;
	target_radius = 0.0f;
	path_ids = 1;
	arrival_ids = 1;
	target_position = Vector(0.0f, 0.0f, 0.0f);
	target_system = 0;
	path_state = 0;
	has_arrived = false;
	timer_id = 0;
	owner = nullptr;
}
