#include <stdlib.h>
#include <string.h>

#include <iterator>

#include <Common/AIOps.h>
#include <Common/ObjectType.h>
#include <Common/StateGraph.h>

#include "ContentInternal.h"
#include "Directives.h"
#include "PlayerClasses.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * EncounterGroup.cpp
 *
 * The running encounter: the state machine group that owns the solar, ship
 * and loot machines, keeps the encounter's objectives and the mission
 * objectives made of them (the players' tasks and their nav path to the
 * first objective), finds the speakers and audiences of the comm lines, and
 * spawns the encounter's solars, groups of ships and loot.
 */

namespace
{
	// The objects that a "return the loot" objective's base can be docked at.
	const unsigned int DOCK_OBJECTS = OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_TRADELANE_RING | OBJ_STATION |
		OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_CAPITAL | OBJ_MINING;

	// The nav path objectives (type 5) at the front of a player's list go.
	void DropPathObjectives(ObjectiveList& list, bool& changed)
	{
		if (list.front_type() == 5)
		{
			changed = true;
		}
		while (!list.empty() && list.front_type() == 5)
		{
			list.delete_front();
		}
	}

	// Whether two ranges of objectives are equal element by element.
	bool EqualObjectives(ObjectiveList::List::const_iterator first, ObjectiveList::List::const_iterator last,
		ObjectiveList::List::const_iterator first2, ObjectiveList::List::const_iterator last2)
	{
		for (; first != last && first2 != last2; ++first, ++first2)
		{
			if (!(*first)->equals(**first2))
			{
				return false;
			}
		}
		return first == last && first2 == last2;
	}

	// The index of the task an objective has: the objectives' index, after a
	// nav path objective the task list may start with.
	ObjectiveList::List::iterator FindTask(ObjectiveList& tasks, int index)
	{
		for (MissionObjective* task : tasks)
		{
			if (task->get_type() == 5)
			{
				index++;
				break;
			}
		}
		ObjectiveList::List::iterator at = tasks.begin();
		std::advance(at, index);
		return at;
	}
}

EncounterGroup::EncounterGroup(EncounterDesc* desc)
	: TriggerGroup(g_message_router), objectives_changed(false), mission(desc->mission), description(desc),
	position(0.0f, 0.0f, 0.0f), radius(BATTLE_RADIUS), defensive_spawned(false), big_ship_spawned(false),
	friendly_spawned(false), engaged(false), result(0)
{
	if (!pub::SinglePlayer())
	{
		g_battle_return_time = BATTLE_RETURN_TIME_MP;
	}

	solars = new EncounterSolarMachine(get_id());
	add_state_machine(solars);
	ships = new EncounterShipMachine(get_id());
	add_state_machine(ships);
	loot = new EncounterLootMachine(get_id());
	add_state_machine(loot);
}

// ---- States -----------------------------------------------------------------

bool EncounterGroup::handle_event(const SMEventData* event, const int& state)
{
	switch (state)
	{
	case ENCOUNTER_START:
		on_start(event, state);
		break;
	case ENCOUNTER_WAIT:
		on_wait(event, state);
		break;
	case ENCOUNTER_READY:
		on_ready(event, state);
		break;
	}
	return false;
}

// The base encounter has nothing to do when it ends.
void EncounterGroup::clean_up()
{
}

bool EncounterGroup::is_running()
{
	return get_state() != ENCOUNTER_SUCCESS && get_state() != ENCOUNTER_FAILED && get_state() != ENCOUNTER_DONE;
}

bool EncounterGroup::on_start(const SMEventData* event, const int& state)
{
	if (state == ENCOUNTER_START && IsEnterEvent(event))
	{
		set_state(ENCOUNTER_WAIT);
		return true;
	}
	return false;
}

// The mission starts the encounter.
bool EncounterGroup::on_wait(const SMEventData* event, const int& state)
{
	if (state == ENCOUNTER_WAIT && GetStateMessage(event, get_state(), MSG_ENCOUNTER_START) != nullptr)
	{
		set_state(ENCOUNTER_READY);
		return true;
	}
	return false;
}

bool EncounterGroup::on_ready(const SMEventData* event, const int& state)
{
	if (state == ENCOUNTER_READY && IsEnterEvent(event))
	{
		set_state(ENCOUNTER_BEGIN);
		return true;
	}
	return false;
}

// ---- Queries ----------------------------------------------------------------

unsigned int EncounterGroup::get_system()
{
	if (!tasks.empty())
	{
		unsigned int system = 0;
		for (EncounterObjective* objective : objectives)
		{
			if (objective->get_system(system))
			{
				return system;
			}
		}
	}
	return description.desc->system->get_id();
}

EncounterObject* EncounterGroup::find_solar(TString<48> name)
{
	return solars->solars.find(name);
}

EncounterObject* EncounterGroup::find_ship(TString<48> name)
{
	return ships->ships.find(name);
}

std::vector<MPlayer*>& EncounterGroup::get_players()
{
	return mission->get_players();
}

std::map<unsigned int, MPlayer*>& EncounterGroup::get_player_map()
{
	return mission->get_player_map();
}

// 'done': the speaker of the line (the base, an object of the encounter);
// otherwise its audience.
bool EncounterGroup::test_rule(bool done, EncounterCommLine* rule, MPlayer* player)
{
	if (done)
	{
		switch (rule->speaker)
		{
		case COMM_BASE:
			rule->sender = 0;
			rule->costume = description.desc->mc_costume;
			rule->voice = description.desc->voice;
			rule->sender_name = 13015;
			return true;

		case COMM_BIG_SOLAR:
		{
			const EncounterObjectList list = solars->find(0, OBJECT_ALIVE, 0);
			if (list.empty())
			{
				return false;
			}
			rule->sender = list.front()->get_object();
			return true;
		}

		case COMM_BIG_SHIP:
			// As shipped: the big ship speaks whether it is alive or not.
			for (EncounterObject* ship : ships->ships)
			{
				if (static_cast<EncounterShip*>(ship)->role == SHIP_ROLE_BIG)
				{
					rule->sender = ship->get_object();
					return true;
				}
			}
			return false;

		case COMM_DEFENSIVE_SHIP:
			for (EncounterObject* ship : ships->ships)
			{
				if (static_cast<EncounterShip*>(ship)->role == SHIP_ROLE_DEFENSIVE && ship->state == OBJECT_ALIVE)
				{
					rule->sender = ship->get_object();
					return true;
				}
			}
			return false;

		case COMM_FRIENDLY_SHIP:
			for (EncounterObject* ship : ships->ships)
			{
				if (ship->attitude > REP_NEUTRAL && ship->state == OBJECT_ALIVE)
				{
					rule->sender = ship->get_object();
					return true;
				}
			}
			return false;
		}
		return false;
	}

	switch (rule->audience)
	{
	case COMM_PLAYER:
		rule->clients.push_back(player->get_client());
		return true;

	case COMM_ALL_PLAYERS:
		for (MPlayer* other : get_players())
		{
			rule->clients.push_back(other->get_client());
		}
		return true;

	case COMM_PLAYERS_IN_SYSTEM:
	case COMM_PLAYERS_OUT_OF_SYSTEM:
	{
		const bool in_system = rule->audience == COMM_PLAYERS_IN_SYSTEM;
		for (MPlayer* other : get_players())
		{
			if (other->has_ship() && (other->get_system()->get_id() == get_system()) == in_system)
			{
				rule->clients.push_back(other->get_client());
			}
		}
		return true;
	}

	case COMM_PLAYERS_IN_RANGE:
	case COMM_PLAYERS_OUT_OF_RANGE:
	{
		// From the player, else from the encounter's centre.
		const bool in_range = rule->audience == COMM_PLAYERS_IN_RANGE;
		const Vector center = player != nullptr ? player->get_ship()->get_position() : position;
		for (MPlayer* other : get_players())
		{
			if (other->has_ship())
			{
				const float distance = (other->get_ship()->get_position() - center).magnitude_squared();
				if (in_range ? distance <= BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
				{
					rule->clients.push_back(other->get_client());
				}
			}
		}
		return true;
	}
	}
	return false;
}

// ---- Objectives -------------------------------------------------------------

// Starts an objective: its mission objective goes to the end of the tasks.
void EncounterGroup::add_objective(int type, EncounterObjective* objective)
{
	objective->type = type;

	MissionObjective* task = objective->create(mission, this);
	task->update_text();
	objectives.push_back(objective);
	tasks.push_back(task);
	objectives_changed = true;
	update_objectives();
}

// Starts an objective in front of 'where'.
void EncounterGroup::insert_objective(int type, EncounterObjective* objective,
	std::vector<EncounterObjective*>::iterator where)
{
	objective->type = type;

	MissionObjective* task = objective->create(mission, this);
	task->update_text();

	ObjectiveList::List::iterator at = FindTask(tasks, static_cast<int>(where - objectives.begin()));
	objectives.insert(where, objective);
	tasks.insert(at, task);
	objectives_changed = true;
	update_objectives();
}

// Makes the mission objective of an objective again (at its place).
bool EncounterGroup::restart_objective(int type)
{
	std::vector<EncounterObjective*>::iterator it = find_objective(type);
	if (it == objectives.end())
	{
		return false;
	}

	ObjectiveList::List::iterator at = FindTask(tasks, static_cast<int>(it - objectives.begin()));
	EncounterObjective* objective = *it;
	it = objectives.erase(it);
	tasks.delete_range(at, std::next(at));
	insert_objective(type, objective, it);
	return true;
}

// Ends an objective (the objective itself stays its table's).
bool EncounterGroup::remove_objective(int type)
{
	std::vector<EncounterObjective*>::iterator it = find_objective(type);
	if (it == objectives.end())
	{
		return false;
	}

	ObjectiveList::List::iterator at = FindTask(tasks, static_cast<int>(it - objectives.begin()));
	objectives.erase(it);
	tasks.delete_range(at, std::next(at));
	objectives_changed = true;
	update_objectives();
	return true;
}

std::vector<EncounterObjective*>::iterator EncounterGroup::find_objective(int type)
{
	for (std::vector<EncounterObjective*>::iterator it = objectives.begin(); it != objectives.end(); ++it)
	{
		if ((*it)->get_type() == type)
		{
			return it;
		}
	}
	return objectives.end();
}

bool EncounterGroup::has_ship_objectives()
{
	return find_objective(OBJECTIVE_KILL_BIG_SHIPS) != objectives.end() ||
		find_objective(OBJECTIVE_KILL_BIG_SOLAR) != objectives.end() ||
		find_objective(OBJECTIVE_KILL_SHIPS) != objectives.end() ||
		find_objective(OBJECTIVE_KILL_OTHER_SOLARS) != objectives.end();
}

bool EncounterGroup::has_loot_objectives()
{
	return find_objective(OBJECTIVE_DESTROY_LOOT) != objectives.end() ||
		find_objective(OBJECTIVE_TRACTOR_LOOT) != objectives.end() ||
		find_objective(OBJECTIVE_RETURN_LOOT) != objectives.end() ||
		find_objective(OBJECTIVE_JETTISON_LOOT) != objectives.end();
}

// The objectives of the players in the encounter's system.
void EncounterGroup::update_objectives()
{
	const std::vector<MPlayer*> players = get_players();
	for (MPlayer* player : players)
	{
		if (player->get_system_id() == get_system())
		{
			update_player(player->get_client());
		}
	}
	objectives_changed = false;
}

void EncounterGroup::send_temporary_objectives()
{
	const std::vector<MPlayer*> players = get_players();
	for (MPlayer* player : players)
	{
		mission->get_player(player->get_client())->send_temporary_objective();
	}
}

// A player's objectives: the encounter's tasks replace what the player has
// after his nav path, then the nav path to the first objective.
void EncounterGroup::update_player(unsigned int client)
{
	MissionPlayer* player = mission->get_player(client);
	if (player == nullptr)
	{
		return;
	}

	ObjectiveListEx& list = player->objectives;
	MPlayer* owner = player->record;
	bool changed = false;

	// Without a ship the first objective is not the encounter's. (An empty
	// list stays at its end: the shipped DLL's list was circular.)
	ObjectiveList::List::iterator first = list.begin();
	if (!owner->has_ship() && first != list.end())
	{
		++first;
	}
	while (first != list.end() && (*first)->get_type() == 5)
	{
		++first;
	}

	ObjectiveList::List::iterator last = first;
	while (last != list.end() && (*last)->get_type() != 8 && (*last)->get_type() != 5)
	{
		++last;
	}

	if (!EqualObjectives(first, last, tasks.begin(), tasks.end()))
	{
		list.delete_range(first, last);
		list.insert_clones(last, tasks, mission);
		changed = true;
	}

	if (owner->get_system()->get_id() != get_system())
	{
		return;
	}

	bool path_changed = false;
	if (owner->has_ship() && owner->get_ship()->in_trade_lane())
	{
		// The nav path's first point goes once the player is within 1000 of
		// it.
		if (!player->in_trade_lane)
		{
			player->in_trade_lane = true;
			if (!list.empty())
			{
				ObjectObjective* objective = static_cast<ObjectObjective*>(list.front());
				if (objective->get_type() == 5 &&
					(owner->get_position() - objective->marker.pos).magnitude_squared() < 1000000.0f)
				{
					list.delete_front();
					path_changed = true;
				}
			}
		}
	}
	else
	{
		player->in_trade_lane = false;
		update_path(player, path_changed);
		if (path_changed)
		{
			// A path of one point: the objective after it is shown with it.
			ObjectiveList::List::iterator it = list.begin();
			int count = 0;
			while (it != list.end() && (*it)->get_type() == 5)
			{
				++it;
				++count;
			}
			if (count == 1 && it != list.end())
			{
				(*it)->objective.unknown00 |= 0x50;
			}
		}
	}

	bool mission_changed = false;
	if (!pub::SinglePlayer())
	{
		mission->update_players_left_objective(player, mission_changed);
	}
	if (changed || path_changed || mission_changed)
	{
		player->send_objectives();
	}
}

// The nav path of a player to the encounter's first objective, in front of
// his objectives.
bool EncounterGroup::update_path(MissionPlayer* player, bool& changed)
{
	ObjectiveList& list = player->objectives;

	Vector target;
	if (objectives.empty() || !objectives.front()->get_position(target))
	{
		if (!list.empty())
		{
			DropPathObjectives(list, changed);
		}
		return changed;
	}

	EncounterObjective* objective = objectives.front();
	SystemInfo* system = GetSystemInfo(get_system());
	MPlayer* owner = player->record;
	if (owner->get_position().equal(Vector(0.0f, 0.0f, 0.0f), 1.0f))
	{
		return changed;
	}

	std::list<GuideWaypoint> waypoints;
	PlanWaypoints(system, owner->get_position(), target, waypoints, 25, 0.1f, true);

	// The text of the path's first point, by the kind of battle.
	int first_ids = 0;
	switch (description.desc->kind)
	{
	case 1:
		first_ids = RandomIndex(3) + 13063;
		break;
	case 2:
		first_ids = RandomIndex(3) + 13060;
		break;
	case 3:
		first_ids = RandomIndex(3) + 13066;
		break;
	}

	// Without a ship the path goes after the first objective (none: at the
	// front).
	ObjectiveList::List::iterator first = list.begin();
	const ObjectiveList::List::iterator* after = nullptr;
	if (!owner->has_ship() && !list.empty())
	{
		after = &first;
	}

	// The loot is returned to the dock object nearest to the target.
	unsigned int nearest = 0;
	if (objective->type == OBJECTIVE_RETURN_LOOT)
	{
		unsigned int found[32] = {};
		unsigned int count;
		pub::System::ScanObjects(system->get_id(), found, 32, target, 0.0f, DOCK_OBJECTS, count);
		nearest = found[0];
	}

	changed = mission->set_route_objectives(system, &waypoints, &list, first_ids, 1, 1, nearest, (owner->has_ship() ? 0x50 : 0) | 0x0A, 9,
		10, after);
	return changed;
}

// ---- Players ----------------------------------------------------------------

// The ships and solars of the encounter take their attitude to the player.
void EncounterGroup::on_player(MPlayer* player)
{
	const EncounterObjectList ship_list = ships->find(0, OBJECT_ALIVE, 0);
	for (EncounterObject* ship : ship_list)
	{
		if (ship->attitude != ENCOUNTER_NO_ATTITUDE)
		{
			pub::Reputation::SetAttitude(ship->npc->get_rep(), player->get_rep(), ship->attitude);
		}
	}

	const EncounterObjectList solar_list = solars->find(-1, OBJECT_ALIVE, 0);
	for (EncounterObject* solar : solar_list)
	{
		if (solar->attitude != ENCOUNTER_NO_ATTITUDE)
		{
			pub::Reputation::SetAttitude(static_cast<EncounterSolar*>(solar)->rep, player->get_rep(), solar->attitude);
		}
	}
}

// The player as on_player, then the objects objectives marked again.
void EncounterGroup::on_player_ship(unsigned int client)
{
	on_player(FindPlayer(client));

	// (restart_objective takes an objective out and puts it back at its
	// place: the indices stay.)
	for (size_t i = 0; i < objectives.size(); i++)
	{
		if (objectives[i]->get_kind() == 3)
		{
			EncounterObjectsObjective* objective = static_cast<EncounterObjectsObjective*>(objectives[i]);
			unsigned int system;
			Vector at;
			objective->get_system(system);
			objective->get_position(at);
			objective->set_object_ids(objective->ids, &get_players(), system, at);
			restart_objective(objective->type);
		}
	}
	update_objectives();
}

// ---- The battle's progress --------------------------------------------------

// The ship objectives end: their ships are no targets any more.
void EncounterGroup::start_main_battle()
{
	remove_objective(OBJECTIVE_KILL_SHIPS);
	remove_objective(OBJECTIVE_KILL_BIG_SHIPS);

	const EncounterObjectList list = ships->find(0, OBJECT_ALIVE, OBJECT_TARGET);
	for (EncounterObject* it : list)
	{
		EncounterObject* ship = ships->find(it->object);
		ship->flags = 0;
		for (MPlayer* player : get_players())
		{
			pub::Player::MarkObj(player->get_client(), ship->object, 0);
		}
	}
}

// ... the solar objectives.
void EncounterGroup::start_solars()
{
	remove_objective(OBJECTIVE_KILL_BIG_SOLAR);
	remove_objective(OBJECTIVE_KILL_OTHER_SOLARS);

	const EncounterObjectList list = solars->find(-1, OBJECT_ALIVE, OBJECT_TARGET);
	for (EncounterObject* it : list)
	{
		EncounterObject* solar = solars->find(it->object);
		solar->flags = 0;
		for (MPlayer* player : get_players())
		{
			pub::Player::MarkObj(player->get_client(), solar->object, 0);
		}
	}
}

// The objective of a ship's role ends with its last target.
void EncounterGroup::on_ship_group_destroyed(unsigned int ship)
{
	const int role = static_cast<EncounterShip*>(ships->find(ship))->role;
	if (role == SHIP_ROLE_BIG)
	{
		if (ships->find(SHIP_ROLE_BIG, OBJECT_ALIVE, OBJECT_TARGET).empty())
		{
			remove_objective(OBJECTIVE_KILL_BIG_SHIPS);
		}
	}
	else if (role == SHIP_ROLE_DEFENSIVE)
	{
		if (ships->find(SHIP_ROLE_DEFENSIVE, OBJECT_ALIVE, OBJECT_TARGET).empty())
		{
			remove_objective(OBJECTIVE_KILL_SHIPS);
		}
	}
}

// A group of ships has spawned: the objective of its first target starts
// (or, if it runs, gets the targets of that role) and "don't kill" ends; a
// hostile group without targets gets "don't kill" if the rules have it and
// no ship objective runs.
void EncounterGroup::add_ship_objectives(EncounterObjectList& ships, EncounterRuleTable& table)
{
	bool done = false;
	const unsigned int system = description.desc->system->get_id();

	for (EncounterObject* object : ships)
	{
		if ((object->flags & OBJECT_TARGET) == 0)
		{
			continue;
		}

		EncounterShip* ship = static_cast<EncounterShip*>(object);
		const int type = ship->role == SHIP_ROLE_DEFENSIVE ? OBJECTIVE_KILL_SHIPS : OBJECTIVE_KILL_BIG_SHIPS;
		std::vector<EncounterObjective*>::iterator objective = find_objective(type);
		if (objective == objectives.end())
		{
			EncounterRuleTable::iterator rule = table.find(type);
			if (rule != table.end())
			{
				static_cast<EncounterObjectsObjective*>(rule->second)->set_objects(&ships, &get_players(), OBJECT_TARGET,
					system, position);
				add_objective(type, rule->second);
			}
		}
		else
		{
			EncounterObjectList list = this->ships->find(ship->role, OBJECT_ALIVE, OBJECT_TARGET);
			static_cast<EncounterObjectsObjective*>(*objective)->set_objects(&list, &get_players(), OBJECT_TARGET,
				system, position);
			restart_objective((*objective)->get_type());
		}

		remove_objective(OBJECTIVE_DONT_KILL_SHIPS);
		done = true;
		break;
	}

	if (!ships.empty() && ships.front()->attitude < REP_NEUTRAL && table.find(OBJECTIVE_DONT_KILL_SHIPS) != table.end() && !done &&
		find_objective(OBJECTIVE_DONT_KILL_SHIPS) == objectives.end() &&
		find_objective(OBJECTIVE_KILL_SHIPS) == objectives.end() &&
		find_objective(OBJECTIVE_KILL_BIG_SHIPS) == objectives.end())
	{
		add_objective(OBJECTIVE_DONT_KILL_SHIPS, table[OBJECTIVE_DONT_KILL_SHIPS]);
	}
}

// ---- Spawning ---------------------------------------------------------------

// A destroyed ship's loot comes out where it was.
void EncounterGroup::on_ship_destroyed(EncounterObject* ship)
{
	for (EncounterObjectPart& part : ship->parts)
	{
		part.loot.owner = ship->object;
		spawn_loot(&part);
	}
}

// Creates the loot of a part (at its owner, if it is attached to one); the
// critical loot is kept by the loot machine.
bool EncounterGroup::spawn_loot(EncounterObjectPart* part)
{
	SystemInfo* system = description.desc->system;
	if (system == nullptr)
	{
		return false;
	}

	part->loot.system = system->get_id();
	if (part->kind == PART_CRITICAL_LOOT)
	{
		part->loot.isMissionLoot = true;
	}
	if (part->critical_loot != nullptr)
	{
		part->loot.infocard = part->critical_loot->name + 330680;
	}

	if (!part->rel_pos)
	{
		pub::SpaceObj::CreateLoot(part->id, part->loot);
	}
	else if ((part->loot.owner & 0x3FFFFFFF) != 0)
	{
		Vector at;
		Matrix orientation;
		Vector velocity;
		Vector angular;
		pub::SpaceObj::GetLocation(part->loot.owner, at, orientation);
		pub::SpaceObj::GetMotion(part->loot.owner, velocity, angular);
		part->loot.position = at + part->rel_offset;
		part->loot.velocity = velocity;
		part->loot.angularVelocity = angular;
		part->loot.orientation.set_identity();
		pub::SpaceObj::CreateLoot(part->id, part->loot);
	}

	EncounterLoot record;
	record.object = part->id;
	record.owner = part->loot.owner;
	record.count = part->loot.count;
	record.goal = part->goal;
	record.kind = part->kind;
	if (record.kind == PART_CRITICAL_LOOT)
	{
		record.flags = OBJECT_TARGET;
		if (record.goal != LOOT_GOAL_DESTROY)
		{
			pub::SpaceObj::SetInvincible2(record.object, false, true, 1.0f);
		}
		loot->add(record);
	}
	return true;
}

// Spawns a group of ships: an empty place near the group's position (the
// main battle's: a wider one) for its formation, an NPC ship record and an
// EncounterShip per ship, the ships themselves (from the group's launch
// solar, if it has one); then the records, the ships' battle personalities
// and the attitudes.
bool EncounterGroup::spawn_ships(EncounterShipGroup* group, bool main)
{
	group->spawned = true;

	std::list<NpcShipInfo> created;
	std::vector<EncounterShip> records;
	records.reserve(group->ships.size());

	const unsigned int system_id = group->system->get_id();
	Vector place;
	if (!main)
	{
		const pub::SpaceObj::PosSelectionType type = static_cast<pub::SpaceObj::PosSelectionType>(3);
		if (pub::SpaceObj::GetEmptyPos(system_id, Transform(group->transform.translation), 350.0f, 50.0f, type, place) != 0)
		{
			pub::SpaceObj::GetEmptyPos(system_id, Transform(group->transform.translation + Vector(0.0f, 250.0f, 0.0f)),
				350.0f, 50.0f, type, place);
		}
	}
	else
	{
		const pub::SpaceObj::PosSelectionType type = static_cast<pub::SpaceObj::PosSelectionType>(2);
		if (pub::SpaceObj::GetEmptyPos(system_id, Transform(group->transform.translation), 2625.0f, 1000.0f, type,
			place) != 0)
		{
			pub::SpaceObj::GetEmptyPos(system_id, Transform(group->transform.translation + Vector(0.0f, 150.0f, 0.0f)),
				2625.0f, 250.0f, type, place);
		}
	}

	for (std::vector<EncounterShipSpawn>::iterator spawn = group->ships.begin(); spawn != group->ships.end(); ++spawn)
	{
		created.push_back(NpcShipInfo());
		records.push_back(EncounterShip());

		EncounterShip& ship = records.back();
		NpcShipInfo& info = created.back();
		const SpaceNpc& npc = spawn->npc;

		// The ship's name: the given one, a new one or the NPC's.
		NpcRepInfo name;
		if (spawn->name != nullptr)
		{
			name = *spawn->name;
			CreateNpcRep(name, info.rep);
		}
		else if (spawn->random_name)
		{
			PickNpcGender(npc.affiliation, name);
			CreateNpcName(npc.affiliation, NpcNameInfo(), name, true);
			CreateNpcRep(name, info.rep);
		}
		else
		{
			CreateNpcRep(npc, info.rep);
		}

		info.nickname = spawn->nickname;
		SetNpcShipArch(info, npc.npc_ship_arch.id, nullptr, nullptr);
		PickNpcLooks(npc.affiliation, name.gender, info);
		info.creation_type = 1;
		info.orientation = group->transform;
		info.controller = mission->Mission::id;
		info.labels = spawn->labels;
		info.dock_index = group->dock_index;
		info.cargo = spawn->cargo;
		info.priority = static_cast<pub::AI::DirectivePriority>(spawn->ol_priority);
		info.hit_points = spawn->hit_points;

		ship.name = spawn->nickname;
		ship.state = OBJECT_ALIVE;
		ship.parts = spawn->parts;
		ship.group = group->get_id();
		ship.flags = spawn->flags;
		ship.attitude = group->attitude;
		ship.role = spawn->role;
		ship.hostile = npc.affiliation == description.desc->enemy_group;

		// The ships stay at the group's position; the first one flies there.
		COMPTR<NpcDirective> stay;
		CreateDirective(NPC_DIRECTIVE_STAY_IN_RANGE, stay);
		static_cast<NpcStayInRangeDirective*>(stay.ptr)->set_target(group->transform.translation, BATTLE_STAY_RANGE);
		info.directives.add(stay);

		if (spawn == group->ships.begin())
		{
			COMPTR<NpcDirective> go;
			CreateDirective(NPC_DIRECTIVE_GOTO_VEC, go);
			NpcGotoDirective* go_to = static_cast<NpcGotoDirective*>(go.ptr);
			go_to->set_target(group->transform.translation, 500.0f, NO_TIME, 0, false, false);
			go_to->op.fireWeapons = 1;
			info.directives.add(go);
		}
	}

	if (!group->formation.IsEmpty())
	{
		FormUpShips(created, FindFormation(group->formation.id), Transform(place));
	}

	unsigned int queue = group->queue;
	if (group->launch_solar.len != 0)
	{
		queue = solars->solars.find(group->launch_solar)->get_object();
	}

	std::list<NpcShip*> spawned;
	group->system->create_ships(created, queue, &spawned);

	// As shipped: the ships of a launch queue get no records.
	if (queue != 0)
	{
		return false;
	}

	std::list<NpcShip*>::iterator npc = spawned.begin();
	for (std::vector<EncounterShip>::iterator it = records.begin(); it != records.end(); ++it, ++npc)
	{
		it->object = (*npc)->get_id();
		it->npc = *npc;

		// They fight to the end and attack everything in range.
		pub::AI::Personality personality = *(*npc)->get_personality();
		const float range = 2.0f * BATTLE_STAY_RANGE;
		personality.job.flee_scene_threat_style = pub::AI::Personality::HARDEST;
		personality.job.scene_toughness_threshold = pub::AI::Personality::HARDEST;
		personality.job.flee_when_hull_damaged_percent = 0.0f;
		personality.job.flee_when_leader_flees_style = false;
		personality.job.flee_no_weapons_style = false;
		personality.job.range_threshold = 0;
		personality.job.attack_order[0].type = 0;
		personality.job.attack_order[0].distance = range;
		personality.job.attack_order[0].weapons = 1;
		personality.job.attack_order[1].type = 8;
		personality.job.attack_order[1].distance = range;
		personality.job.attack_order[1].weapons = 15;
		personality.job.attack_order[2].type = 10;
		personality.job.attack_order[2].distance = range;
		personality.job.attack_order[2].weapons = 15;
		personality.job.attack_order[3].type = 11;
		personality.job.attack_order[3].distance = range;
		personality.job.attack_order[3].weapons = 15;
		personality.job.attack_order[4].type = 12;

		pub::AI::SetPersonalityParams params;
		params.personalityValid = true;
		params.personality = personality;
		params.stateGraph = pub::AI::get_state_graph_id((*npc)->get_id());
		pub::AI::SubmitState((*npc)->get_id(), &params);

		ships->add(*it);
	}

	// Their attitude to the players and the other groups' ships.
	std::vector<MPlayer*>& players = get_players();
	for (EncounterShip& ship : records)
	{
		if (ship.attitude == ENCOUNTER_NO_ATTITUDE)
		{
			continue;
		}

		for (MPlayer* player : players)
		{
			pub::Reputation::SetAttitude(ship.npc->get_rep(), player->get_rep(), ship.attitude);
		}

		for (EncounterObject* other : ships->ships)
		{
			if (other->state == OBJECT_ALIVE && other->get_object() != ship.get_object() &&
				other->attitude != ship.attitude)
			{
				pub::Reputation::SetAttitude(ship.npc->get_rep(), other->npc->get_rep(), ENCOUNTER_HOSTILE_ATTITUDE);
				pub::Reputation::SetAttitude(other->npc->get_rep(), ship.npc->get_rep(), ENCOUNTER_HOSTILE_ATTITUDE);
			}
		}
	}

	return true;
}

void EncounterGroup::spawn_solars(std::list<EncounterSolarGroup>* groups)
{
	for (EncounterSolarGroup& group : *groups)
	{
		spawn_solar(&group);
	}
}

// Creates a solar - its reputation (named after the killable solar), the
// solar, its state graph, its invincibility and its attitudes - and keeps its
// record in the solar machine.
bool EncounterGroup::spawn_solar(EncounterSolarGroup* group)
{
	if (description.desc->system == nullptr)
	{
		return false;
	}

	pub::SpaceObj::SolarInfo info;
	SystemInfo* system = GetSystemInfo(group->system);
	strcpy(info.nickname, group->name);
	info.unknown00 = mission->Mission::id;
	info.archID = group->archetype;
	info.hitPts = group->hit_points;
	info.system = system != nullptr ? system->get_id() : 0;
	info.position = group->transform.translation;
	info.orientation = group->transform;
	info.loadout = group->loadout;
	info.base = group->base;
	info.voiceID = group->voice;
	if (group->costume_id != 0)
	{
		pub::GF::GetCostumeByID(group->costume_id, info.costume);
	}
	info.unknown80 = false;

	FmtStr name;
	name.begin_mad_lib(group->solar->string_id + 329680);
	name.end_mad_lib();
	pub::Reputation::Alloc(info.vibe, name, FmtStr());

	EncounterSolar solar;
	solar.name = group->name;
	solar.state = OBJECT_ALIVE;
	solar.parts = group->parts;
	solar.kind = group->kind;
	solar.flags = group->flags;
	solar.attitude = group->attitude;
	solar.rep = info.vibe;
	solar.hostile = true;
	pub::Reputation::SetAffiliation(info.vibe, group->faction);

	if (pub::SpaceObj::CreateSolar(solar.object, info) != 0)
	{
		return false;
	}

	pub::AI::SetPersonalityParams params;
	params.stateGraph = pub::StateGraph::get_state_graph("NOTHING", static_cast<pub::StateGraph::Type>(0));
	params.directiveCallback = nullptr;
	params.contentCallback = nullptr;
	if (group->has_pilot)
	{
		params.personalityValid = true;
		params.personality = group->personality;
	}
	pub::AI::SubmitState(solar.object, &params);

	if ((group->flags & OBJECT_INVINCIBLE) != 0)
	{
		pub::SpaceObj::SetInvincible(solar.object, true, group->invincible.from_players, group->invincible.health);
	}

	if (solar.attitude != ENCOUNTER_NO_ATTITUDE)
	{
		for (MPlayer* player : get_players())
		{
			pub::Reputation::SetAttitude(info.vibe, player->get_rep(), solar.attitude);
		}
	}

	solars->add(solar);
	system->add_solar(solar.object);
	return true;
}
