#include <list>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ObjList/ObjListInternal.h"

/*
 * GroupDirectives.cpp
 *
 * The directives that set something of the NPC (and, most of them, of the
 * other ships of its group in its system) and move straight on to the next
 * directive: the avoidance flag, the zone the ships keep to or out of, the
 * directive priority, the life time, and the formations (a new one, the
 * player's, leaving one, cancelling the objective).
 */

namespace
{
	// Submits a state to the NPC's group: the other ships in its system with
	// the same group id (none when the NPC has no group).
	void SubmitToGroup(NpcDirectives* npc, pub::AI::BaseOp* params)
	{
		SystemInfo* system = npc->get_system();
		if (system == nullptr)
		{
			return;
		}

		for (NpcShip* ship : system->ships)
		{
			if (ship->get_id() != npc->get_id() && npc->get_leader_id() != -1 &&
				ship->get_leader_id() == npc->get_leader_id())
			{
				pub::AI::SubmitState(ship->get_id(), params);
			}
		}
	}

	// The zone of a "StayInRange" / "StayOutOfRange" line: "box: six values |
	// x, y, z, radius | object, radius, [keep]" ('mode' 0 in the zone, 1 out
	// of it; a false last value: 2, no zone).
	//
	// As shipped: a box line went on to read a position (values 6 - 9) and
	// ended up as a sphere zone.
	void ReadZone(INI_Reader& ini, int mode, pub::AI::SetZoneBehaviorParams& params, TString<48>& target_name)
	{
		unsigned int i = 0;

		params.mode = mode;

		if (!ini.is_value_empty(5))
		{
			params.zoneType = 1;
			params.corner1.x = ini.get_value_float(i++);
			params.corner1.y = ini.get_value_float(i++);
			params.corner1.z = ini.get_value_float(i++);
			params.corner2.x = ini.get_value_float(i++);
			params.corner2.y = ini.get_value_float(i++);
			params.corner2.z = ini.get_value_float(i++);
		}
		else if (!ini.is_value_empty(3))
		{
			params.zoneType = 0;
			params.position.x = static_cast<float>(ini.get_value_int(i++));
			params.position.y = static_cast<float>(ini.get_value_int(i++));
			params.position.z = static_cast<float>(ini.get_value_int(i++));
			params.radius = static_cast<float>(ini.get_value_int(i++));
		}
		else
		{
			params.zoneType = 2;
			target_name = ini.get_value_string(i++);
			params.radius = static_cast<float>(ini.get_value_int(i++));
		}

		if (!ini.is_value_empty(i) && !ini.get_value_bool(i))
		{
			params.mode = 2;
		}
	}

	// The zone for the NPC and its group; a named object that is not in the
	// system skips the directive.
	bool ExecuteZone(NpcDirectives* npc, pub::AI::SetZoneBehaviorParams& params, const TString<48>& target_name)
	{
		if (target_name.len != 0)
		{
			params.object = FindDirectiveObject(npc, target_name);
			if (IsNullID(params.object))
			{
				npc->next_directive();
				return true;
			}
		}

		SetDefaultPriority(params, npc);
		pub::AI::SubmitState(npc->get_id(), &params);
		SubmitToGroup(npc, &params);

		npc->next_directive();
		return true;
	}
}

// ---- Avoidance ----------------------------------------------------------

bool NpcAvoidanceDirective::execute(NpcDirectives* npc)
{
	pub::AI::SubmitState(npc->get_id(), &params);
	SubmitToGroup(npc, &params);

	npc->next_directive();
	return true;
}

// "Avoidance = true / false"
void NpcAvoidanceDirective::read(INI_Reader& ini)
{
	params.flag = 0;
	params.value = _stricmp(ini.get_value_string(0), "true") == 0;
}

void NpcAvoidanceDirective::set(bool on)
{
	params.flag = 0;
	params.value = on;
}

// ---- Zones --------------------------------------------------------------

bool NpcStayInRangeDirective::execute(NpcDirectives* npc)
{
	return ExecuteZone(npc, params, target_name);
}

void NpcStayInRangeDirective::set_target(const Vector& position, float range)
{
	params.position = position;
	params.radius = range;
	params.zoneType = 0;
	params.mode = 0;
}

void NpcStayInRangeDirective::read(INI_Reader& ini)
{
	ReadZone(ini, 0, params, target_name);
}

bool NpcStayOutOfRangeDirective::execute(NpcDirectives* npc)
{
	return ExecuteZone(npc, params, target_name);
}

void NpcStayOutOfRangeDirective::read(INI_Reader& ini)
{
	ReadZone(ini, 1, params, target_name);
}

// ---- Priority, life time ------------------------------------------------

bool NpcSetPriorityDirective::execute(NpcDirectives* npc)
{
	npc->set_priority(priority);
	npc->next_directive();
	return true;
}

// "SetPriority = NORMAL | ALWAYS_EXECUTE"
void NpcSetPriorityDirective::read(INI_Reader& ini)
{
	if (_stricmp(ini.get_value_string(0), "NORMAL") == 0)
	{
		priority = static_cast<pub::AI::DirectivePriority>(1);
	}
	else if (_stricmp(ini.get_value_string(0), "ALWAYS_EXECUTE") == 0)
	{
		priority = static_cast<pub::AI::DirectivePriority>(0);
	}
}

// The life time of the NPC ship and of its group's ships in its system.
bool NpcSetLifeTimeDirective::execute(NpcDirectives* npc)
{
	const float time = static_cast<float>(life_time);

	if (npc->is_npc_ship())
	{
		NpcShip* ship = static_cast<NpcShip*>(npc);
		ship->set_despawn_time(time);
		ship->set_despawn_timer(time);
	}

	SystemInfo* system = npc->get_system();
	if (system != nullptr)
	{
		for (NpcShip* ship : system->ships)
		{
			if (ship->get_id() != npc->get_id() && npc->leader != -1 && ship->leader == npc->leader)
			{
				ship->set_despawn_time(time);
				ship->set_despawn_timer(time);
			}
		}
	}

	npc->next_directive();
	return true;
}

// "SetLifeTime = seconds"
void NpcSetLifeTimeDirective::read(INI_Reader& ini)
{
	life_time = ini.get_value_int(0);
}

// ---- Formations ---------------------------------------------------------

// The NPC and the named ships of its system (their directives cancelled)
// form a new group in the formation.
bool NpcMakeNewFormationDirective::execute(NpcDirectives* npc)
{
	SystemInfo* system = npc->get_system();
	if (system != nullptr)
	{
		std::list<NpcDirectives*> ships;
		ships.push_back(npc);

		for (const TString<48>& member : members)
		{
			NpcShip* ship = system->find_npc_ship(member);
			if (ship != nullptr && ship->get_id() != npc->get_id())
			{
				ship->cancel_directives();
				ships.push_back(ship);
			}
		}

		FormShips(ships, formation, add_followers);
	}

	npc->next_directive();
	return true;
}

// "MakeNewFormation = formation, members (ship nicknames, Player),
// [ADD_FOLLOWERS]" (ADD_FOLLOWERS may stand anywhere among the members). The
// members are read only when the formation is known.
void NpcMakeNewFormationDirective::read(INI_Reader& ini)
{
	add_followers = false;
	formation = FindFormation(CreateID(ini.get_value_string(0)));
	if (formation == nullptr)
	{
		return;
	}

	for (unsigned int i = 1; !ini.is_value_empty(i); i++)
	{
		const char* member = ini.get_value_string(i);
		if (_stricmp(member, "ADD_FOLLOWERS") == 0)
		{
			add_followers = true;
		}
		else
		{
			members.push_back(TString<48>(member));
		}
	}
}

// The named ships of the NPC's system leave their groups and follow the NPC,
// each at its position of the formation relative to the formation's last
// position when that is a player position (otherwise the offset is the
// position itself). The result is the last submission's. An unknown or empty
// formation or an NPC without a system only moves on to the next directive.
bool NpcFollowPlayerDirective::execute(NpcDirectives* npc)
{
	SystemInfo* system = npc->get_system();
	bool result = true;
	if (formation == nullptr || formation->positions.empty() || system == nullptr)
	{
		npc->next_directive();
		return result;
	}

	const unsigned int last = static_cast<unsigned int>(formation->positions.size()) - 1;
	const unsigned int leader = formation->is_player_position(last) ? last : static_cast<unsigned int>(-1);

	unsigned int index = 0;
	for (const TString<48>& member : members)
	{
		NpcShip* ship = system->find_npc_ship(member);
		if (ship == nullptr || ship->get_id() == npc->get_id())
		{
			continue;
		}

		if (IsFollower(ship))
		{
			BreakFormation(ship);
		}

		pub::AI::DirectiveFollowOp follow;
		follow.target = npc->get_id();
		follow.distance = 1000.0f;
		follow.offset = formation->get_position(index) - formation->get_position(leader);
		index++;

		ship->cancel_directives();
		SetDefaultPriority(follow, ship);
		result = ship->submit_directive(&follow);
	}

	npc->next_directive();
	return result;
}

// "FollowPlayer = formation, members (ship nicknames)": as many members as
// the formation has positions, and one more.
void NpcFollowPlayerDirective::read(INI_Reader& ini)
{
	formation = FindFormation(CreateID(ini.get_value_string(0)));
	if (formation == nullptr)
	{
		return;
	}

	const int count = static_cast<int>(formation->positions.size());
	if (count == 0)
	{
		return;
	}

	for (int i = 1; i <= count + 1; i++)
	{
		if (!ini.is_value_empty(i))
		{
			members.push_back(TString<48>(ini.get_value_string(i)));
		}
	}
}

bool NpcBreakFormationDirective::execute(NpcDirectives* npc)
{
	BreakFormation(npc);
	npc->next_directive();
	return true;
}

// Without a group the NPC's directives are cancelled, otherwise it leaves its
// formation.
bool NpcCancelObjectiveDirective::execute(NpcDirectives* npc)
{
	if (npc->leader == -1)
	{
		npc->cancel_directives();
	}
	else
	{
		BreakFormation(npc);
	}
	npc->next_directive();
	return true;
}
