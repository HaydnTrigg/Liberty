#include <stdio.h>
#include <stdlib.h>

#include <Common/INI_Reader.h>

#include "Directives.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * TradelaneAttack.cpp
 *
 * The "TL_Attack" random encounter: TLParams holds its values (and writes
 * them into the save game), TLPzr reads them from a mission's
 * [RandomEncounter] / [MsnRandEnc] section and starts the encounter when the
 * player flies through a trade lane: the ships wait at a ring of the lane, on
 * the side he comes from, and attack when he comes near.
 */

const char TLParams::NAME[] = "TLParams";
const char TLPzr::NAME[] = "TLPzr";

TLParams::TLParams() : attack_chance(20), attack_chance_read_in(20), direction(1), ring(0), next_ring(0), target_lane(0),
	zone(nullptr)
{
}

// The save game's lines of the encounter.
void TLParams::dump(FILE* file)
{
	fprintf(file, "encounter_type = %s\n", "TL_Attack");
	fprintf(file, "tl_attack_chance = %d\n", attack_chance);
	fprintf(file, "tl_attack_chance_read_in = %d\n", attack_chance_read_in);

	for (std::pair<ShipGroup, float>& group : groups)
	{
		fprintf(file, "saved_formation = %u, %f, %d, %d", group.first.name.id, group.first.weight,
			group.first.min_ships, group.first.max_ships);
		for (std::pair<VectorSet<unsigned int>, float>& choice : group.first.choices)
		{
			ID_String ship_class;
			PickShipClass(ship_class, choice.first);
			fprintf(file, ", %u, %f", ship_class.id, choice.second);
		}
		fprintf(file, "\n");
	}

	if (min_forms != 0)
	{
		if (max_forms == 0)
		{
			max_forms = static_cast<int>(groups.size());
		}
		fprintf(file, "num_forms = %d, %d\n", min_forms, max_forms);
	}

	if (target_lane != 0)
	{
		fprintf(file, "target_tradelane = %u\n", target_lane);
	}

	if (target_name.len != 0)
	{
		fprintf(file, "target_ship_name = %s\n", target_name.data);
	}

	if (faction != -1)
	{
		fprintf(file, "attacker_rep = %d\n", faction);
	}

	if (pilot.id != 0)
	{
		fprintf(file, "pilot_id = %u\n", pilot.id);
	}
}

namespace
{
	// The direction the player flies the lane in (from the ring he entered at
	// to the ring he flies to), and the rings on the side he comes from: when
	// he flies backwards the rings before the ring he flies to, without the
	// first; else the rings from it on, without the last.
	void FindApproach(TLParams* tl, TradeLaneRings& rings)
	{
		for (std::vector<TradeLaneRing>::iterator it = rings.begin(); it != rings.end(); ++it)
		{
			if (it->ring != tl->next_ring)
			{
				continue;
			}

			unsigned int next;
			unsigned int prev;
			pub::SpaceObj::GetTradelaneNextAndPrev(it->ring, next, prev);
			if (next == tl->ring)
			{
				tl->direction = -1;
				rings.erase(it, rings.end());
				if (!rings.empty())
				{
					rings.erase(rings.begin());
				}
			}
			else
			{
				tl->direction = 1;
				rings.erase(rings.begin(), it);
				if (!rings.empty())
				{
					rings.pop_back();
				}
			}
			return;
		}
	}
}

// The player's ship dies: a reset. It enters a trade lane: unless the attack
// waits already, it starts by chance (attack_chance %, which grows by 15 each
// time it does not) at a random ring of the lane on the side he comes from;
// the ships and their faction (a hostile one of the ring's zone that flies
// the ship classes of the groups) are set up. The frame: true while the
// attack waits and the player's ship is near its ring. The player enters a
// system: a chance spent down to 50 % or less is restored.
bool TLPzr::handle_event(RandomEncounterParams* params, int event, void* data)
{
	TLParams* tl = static_cast<TLParams*>(params);
	bool start = false;

	if (event == CONTROLLER_MSG_PLAYER_SHIP_DESTROYED)
	{
		reset(params);
	}
	else if (event == CONTROLLER_MSG_TRADELANE_ENTER)
	{
		const TradelaneMessage* message = static_cast<const TradelaneMessage*>(data);
		PlayerShip* ship = params->player->ship;
		if (spawned || ship == nullptr || message->ship != ship->get_id())
		{
			return false;
		}

		TradeLaneRings rings;
		unsigned int& lane = tl->target_lane;
		if (lane == 0)
		{
			const int roll = rand() * 101 / 0x8000;
			if (roll > tl->attack_chance)
			{
				tl->attack_chance += 15;
				return false;
			}

			tl->ring = message->ring1;
			tl->next_ring = message->ring2;
			params->system = GetSystemInfo(message->system);
			params->system->get_trade_lane(tl->ring, rings);
			FindApproach(tl, rings);
			if (rings.empty())
			{
				return false;
			}

			lane = RandomElement(rings)->ring;
			params->target_ship = lane;
		}
		else
		{
			params->target_ship = lane;
			tl->ring = message->ring1;
			tl->next_ring = message->ring2;
			params->system = GetSystemInfo(message->system);
			params->system->get_trade_lane(lane, rings);
			FindApproach(tl, rings);
		}

		if (params->spawns.empty())
		{
			// Ahead of the ring, on the side the player comes from.
			const int direction = tl->direction;
			params->spawns.push_back(std::pair<Vector, float>(Vector(0.0f, 0.0f, static_cast<float>(3000 * direction)), 80.0f));
			params->spawns.push_back(std::pair<Vector, float>(Vector(1250.0f, 0.0f, static_cast<float>(4000 * direction)), 2.5f));
			params->spawns.push_back(std::pair<Vector, float>(Vector(-1250.0f, 0.0f, static_cast<float>(4000 * direction)), 2.5f));
			params->spawns.push_back(std::pair<Vector, float>(Vector(2000.0f, 0.0f, static_cast<float>(5000 * direction)), 5.0f));
			params->spawns.push_back(std::pair<Vector, float>(Vector(-2000.0f, 0.0f, static_cast<float>(5000 * direction)), 5.0f));
			params->spawns.push_back(std::pair<Vector, float>(Vector(0.0f, 0.0f, static_cast<float>(6750 * direction)), 5.0f));
		}

		if (params->pilot.IsEmpty())
		{
			params->pilot = "pilot_0";
		}

		if (params->encounters == 0)
		{
			if (params->min_forms == 0)
			{
				params->min_forms = 1;
			}
			if (params->max_forms == 0)
			{
				params->max_forms = 3;
			}
			params->encounters = static_cast<int>(RandomRange(params->min_forms, params->max_forms));
		}

		// The target ring's zone (its path is the leader's patrol), also when
		// the faction is given.
		Vector position;
		Matrix orientation;
		pub::SpaceObj::GetLocation(lane, position, orientation);
		tl->zone = params->system->find_smallest_zone(position);
		if (tl->zone == nullptr)
		{
			return false;
		}

		if (params->faction == -1)
		{
			const weighted_vector<unsigned int>* population = tl->zone->get_population();
			if (population == nullptr)
			{
				return false;
			}

			// The factions that fly the classes of the groups the encounters
			// may pick ...
			VectorSet<unsigned int> factions;
			for (int i = 0; i < params->encounters; i++)
			{
				weighted_list<RandomEncounterParams::ShipGroup>::iterator group = params->groups.Pick();
				if (group == params->groups.end())
				{
					continue;
				}
				for (std::pair<VectorSet<unsigned int>, float>& choice : group->first.choices)
				{
					VectorSet<unsigned int> fliers;
					GetFactionsWithClass(choice.first, fliers);
					factions.insert(fliers.cbegin(), fliers.cend());
				}
			}

			// ... of the zone's population, hostile to the player.
			std::list<FactionWeight> candidates;
			std::list<FactionWeight> hostile;
			FindZoneFactions(*population, factions, candidates);
			FindHostileFactions(candidates, params->player->get_rep(), hostile);
			if (hostile.empty())
			{
				lane = 0;
				return false;
			}

			// The groups lose the classes the faction does not fly.
			params->faction = static_cast<int>(RandomElement(hostile)->first);
			for (std::pair<RandomEncounterParams::ShipGroup, float>& group : params->groups)
			{
				weighted_list<VectorSet<unsigned int>>& choices = group.first.choices;
				weighted_list<VectorSet<unsigned int>>::iterator choice = choices.begin();
				while (choice != choices.end())
				{
					if (!HasShipClass(params->faction, choice->first))
					{
						choice = choices.erase(choice);
					}
					else
					{
						++choice;
					}
				}
			}
		}

		spawned = true;
	}
	else if (event == CONTROLLER_MSG_HEARTBEAT)
	{
		// Within 10 km of the ring (-1: a location is not known).
		if (spawned)
		{
			const unsigned int ship = params->player->get_ship()->get_id();
			const float distance = GetDistanceSquared(tl->target_lane, ship);
			if (distance >= 0.0f && distance <= 10000.0f * 10000.0f)
			{
				start = true;
			}
		}

		if (IsNullID(params->target))
		{
			// The named ship, else the player's.
			unsigned int target = 0;
			if (params->target_name.len != 0)
			{
				target = params->system->find_object_id(params->target_name, params->client);
			}
			if (target == 0)
			{
				target = params->player->get_ship()->get_id();
			}
			params->target = target;
		}
	}
	else if (event == CONTROLLER_MSG_SYSTEM_ENTER)
	{
		if (tl->attack_chance <= 50)
		{
			tl->attack_chance = tl->attack_chance_read_in;
		}
	}

	return start;
}

// The encounter's values of a [RandomEncounter] / [MsnRandEnc] section (the
// reader's position is kept).
void TLPzr::read(RandomEncounterParams* params, INI_Reader& ini)
{
	TLParams* tl = static_cast<TLParams*>(params);
	INI_Reader::State state;
	ini.get_state(state);

	if (ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc"))
	{
		while (ini.read_value())
		{
			if (ini.is_value("target_tradelane_name"))
			{
				tl->target_lane = pub::GetNicknameId(ini.get_value_string(0));
			}
			else if (ini.is_value("target_tradelane"))
			{
				tl->target_lane = ini.get_value_int(0);
			}
			else if (ini.is_value("target_ship_name"))
			{
				params->target_name = ini.get_value_string(0);
			}
			else if (ini.is_value("attacker_rep_name"))
			{
				unsigned int group = static_cast<unsigned int>(params->faction);
				pub::Reputation::GetReputationGroup(group, ini.get_value_string(0));
				params->faction = static_cast<int>(group);
			}
			else if (ini.is_value("attacker_rep"))
			{
				params->faction = ini.get_value_int(0);
			}
			else if (ini.is_value("pilot"))
			{
				params->pilot = ini.get_value_string(0);
			}
			else if (ini.is_value("pilot_id"))
			{
				params->pilot.id = ini.get_value_int(0);
			}
			else if (ini.is_value("tl_attack_chance"))
			{
				tl->attack_chance_read_in = ini.get_value_int(0);
				tl->attack_chance = ini.get_value_int(0);
			}
			else if (ini.is_value("tl_attack_chance_read_in"))
			{
				tl->attack_chance_read_in = ini.get_value_int(0);
			}
			else if (ini.is_value("formation") || ini.is_value("saved_formation"))
			{
				// "formation" names the formation, "saved_formation" (the save
				// game) gives its id.
				RandomEncounterParams::ShipGroup group;
				if (ini.is_value("formation"))
				{
					group.name = ini.get_value_string(0);
					group.formation = FindFormation(CreateID(ini.get_value_string(0)));
				}
				else
				{
					group.name.id = ini.get_value_int(0);
					group.formation = FindFormation(ini.get_value_int(0));
				}
				group.weight = ini.get_value_float(1);
				group.min_ships = ini.get_value_int(2);
				group.max_ships = ini.get_value_int(3);

				// Then pairs of a ship class and its weight.
				for (unsigned int i = 4; !ini.is_value_empty(i); i += 2)
				{
					const VectorSet<unsigned int>* ship_class = FindShipClass(CreateID(ini.get_value_string(i)));
					if (ship_class != nullptr && !ship_class->empty() && !ini.is_value_empty(i + 1))
					{
						const float weight = ini.get_value_float(i + 1);
						group.choices.push_back(std::pair<VectorSet<unsigned int>, float>(*ship_class, weight));
					}
				}

				params->groups.push_back(std::pair<RandomEncounterParams::ShipGroup, float>(group, group.weight));
			}
			else if (ini.is_value("orientation"))
			{
				params->spawn_angle = ini.get_value_float(0) * MUL_DEG_TO_RAD;
				if (!ini.is_value_empty(1))
				{
					params->spawn_distance = ini.get_value_float(1);
				}
			}
			else if (ini.is_value("radius"))
			{
				params->empty_radius = static_cast<int>(ini.get_value_float(0));
			}
			else if (ini.is_value("label"))
			{
				params->ids.push_back(CreateID(ini.get_value_string(0)));
			}
			else if (ini.is_value("num_forms"))
			{
				params->min_forms = ini.get_value_int(0);
				params->max_forms = ini.get_value_int(1);
				params->encounters = static_cast<int>(RandomRange(params->min_forms, params->max_forms));
			}
		}
	}

	ini.set_state(state);
}

// The attack waits for a lane again, with the chance read in.
RandomEncounterParams* TLPzr::reset(RandomEncounterParams* params)
{
	TLParams* tl = static_cast<TLParams*>(params);
	spawned = false;
	params->target = 0;
	tl->attack_chance = tl->attack_chance_read_in;
	tl->target_lane = 0;
	return params;
}

// The ships of a group (picked by weight) at 'spawn': 'count' ships (-1: a
// random number between the group's minimum and maximum), named from 'names'
// (their first entries are used up) or "rand_enc_ship_%d", of the classes
// 'classes' gives for each ship (null: a choice of the group, picked by
// weight); the first one gets the directives. A ship whose classes have no
// archetype of the faction is left out. The first ship patrols a random
// segment of the path of the target ring's zone in a random direction; the
// others fly in the group's formation.
bool TLParams::create_ships(const Transform& spawn, int count, const DirectiveList& directives,
	const std::list<VectorSet<unsigned int>>* classes, std::list<TString<48>>* names)
{
	weighted_list<ShipGroup>::iterator group = groups.Pick();
	if (group == groups.end())
	{
		return false;
	}
	if (count == -1)
	{
		count = static_cast<int>(RandomRange(group->first.min_ships, group->first.max_ships));
	}
	group->first.num_ships = count;

	std::list<NpcShipInfo> ships;
	for (int i = 0; i < group->first.num_ships; i++)
	{
		NpcShipInfo info;
		get_ship_name(info.nickname, names);
		info.controller = client;
		info.position = spawn.translation;
		info.orientation = spawn;
		info.despawn_time = NPC_IN_WING;
		for (unsigned int id : ids)
		{
			info.labels.push_back(id);
		}

		const VectorSet<unsigned int>* choice;
		if (classes == nullptr)
		{
			weighted_list<VectorSet<unsigned int>>::iterator pick = group->first.choices.Pick();
			if (pick == group->first.choices.end())
			{
				continue;
			}
			choice = &pick->first;
		}
		else
		{
			std::list<VectorSet<unsigned int>>::const_iterator it = classes->begin();
			std::advance(it, i);
			choice = &*it;
		}

		const NpcShipArch* ship_arch = PickNpcShipArch(faction, const_cast<VectorSet<unsigned int>&>(*choice), -1);
		if (ship_arch == nullptr)
		{
			continue;
		}

		NpcRepInfo rep;
		PickNpcGender(faction, rep);
		if (CreateNpcName(faction, NpcNameInfo(), rep, true))
		{
			PickNpcLooks(faction, rep.gender, info);
			ApplyNpcShipArch(info, ship_arch, &pilot, nullptr);
			// They always scan the player's cargo.
			info.personality.job.scan_chance = 1.0f;
			CreateNpcRep(rep, info.rep);
		}
		info.level = ship_arch->level;

		if (i == 0)
		{
			info.directives = directives;
		}
		ships.push_back(info);
	}

	// The patrol of the first ship: a random segment of the zone's path, in a
	// random direction.
	PatrolPath* path = zone->get_path();
	if (ships.empty() || path == nullptr)
	{
		return false;
	}
	std::vector<std::pair<unsigned int, unsigned int>> segments;
	path->get_zone_segments(zone->zone, segments);
	if (segments.empty())
	{
		return false;
	}
	const std::pair<unsigned int, unsigned int>& segment = segments[RandomIndex(static_cast<int>(segments.size()))];

	MetaBehaviorRoute route;
	route.patrol.path = path;
	route.patrol.path_direction = RandomIndex(2) != 0 ? 1 : -1;
	route.patrol.path_start = route.patrol.path_direction == 1 ? segment.second : segment.first;

	NpcShipInfo& leader = ships.front();
	MetaBehaviorParams* behavior = new MetaBehaviorParams(MB_PATROL_PATH, nullptr);
	leader.behavior = behavior;
	behavior->Release();
	behavior->route = route;
	behavior->zone = &zone->zone;
	SetNpcRoute(system, &behavior->route, &leader);

	FormUpShips(ships, group->first.formation, spawn);
	system->create_ships(ships, 0, nullptr);
	return true;
}

// Drains the target ring's shields and creates 'encounters' encounters around
// it ('now': as the base class does), each at a place picked by weight -
// turned with the ring -, heading away from it, with a delay directive.
void TLParams::spawn(bool now)
{
	pub::SpaceObj::DrainShields(target_lane);

	if (now)
	{
		RandomEncounterParams::spawn(true);
		return;
	}

	Vector position;
	Matrix orientation;
	ship_counter = 0;
	pub::SpaceObj::GetLocation(target_ship, position, orientation);

	weighted_list<Spawn> choices(spawns);
	Matrix turn;
	turn.set_y_rotation(PI);

	DirectiveList directives;
	COMPTR<NpcDelayDirective> directive;
	CreateDirective(NPC_DIRECTIVE_DELAY, directive);
	directive->set_delay(25.0f);
	directive->op.fireWeapons = 1;
	directives.add(directive);

	Transform spawn_at;
	for (int i = 0; i < encounters; i++)
	{
		weighted_list<Spawn>::iterator it = choices.Pick();
		spawn_at.translation = position + orientation * it->first;
		choices.erase(it);
		spawn_at.set_orientation(turn * orientation);
		create_ships(spawn_at, -1, directives, nullptr, nullptr);
	}

	encounters = 0;
}
