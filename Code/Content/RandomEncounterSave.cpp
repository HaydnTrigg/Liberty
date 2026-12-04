#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <Common/INI_Reader.h>

#include "ContentInternal.h"
#include "PlayerClasses.h"

/*
 * RandomEncounterSave.cpp
 *
 * The "SP_Attack" random encounter: an attack on the player's ship in space.
 * SPParams holds its values (and writes them into the save game), SPPzr
 * reads them from a mission's [RandomEncounter] / [MsnRandEnc] section and
 * starts the encounter after a time or when the target ship comes near a
 * place, with a faction of the target's zone that is hostile to it.
 */

const char SPParams::NAME[] = "SPParams";
const char SPPzr::NAME[] = "SPPzr";

SPParams::SPParams()
	: activation(0), location(0.0f, 0.0f, 0.0f), location_radius(2500 * 2500), time_max(300.0f), time_min(180.0f),
	time(0.0f), zone(nullptr)
{
}

// The frame (CONTROLLER_MSG_HEARTBEAT, data: the elapsed time): true when the encounter
// starts - its time is up or the target is near the place. It then picks a
// faction (unless it has one): one of the target's zone that flies the ship
// classes of the groups and is hostile to the target; the groups lose the
// classes it does not fly. CONTROLLER_MSG_PLAYER_SHIP_DESTROYED resets it.
bool SPPzr::handle_event(RandomEncounterParams* params, int event, void* data)
{
	SPParams* sp = static_cast<SPParams*>(params);

	if (event == CONTROLLER_MSG_PLAYER_SHIP_DESTROYED)
	{
		reset(params);
		return false;
	}
	if (event != CONTROLLER_MSG_HEARTBEAT || params->player == nullptr)
	{
		return false;
	}

	PlayerShip* ship = params->player->get_ship();
	SystemInfo* system = params->player->get_system();
	if (ship == nullptr || system == nullptr || ship->in_trade_lane())
	{
		return false;
	}

	params->system = system;
	if ((params->target & 0x3FFFFFFF) == 0)
	{
		// The named ship, else the player's.
		unsigned int target = 0;
		if (params->target_name.len != 0)
		{
			target = params->system->find_object_id(params->target_name, params->client);
		}
		if (target == 0)
		{
			target = ship->get_id();
		}
		params->target = target;
		params->target_ship = target;
	}

	if (sp->activation == 0)
	{
		sp->activation = 2;
	}

	bool start = false;
	if (sp->activation == 2)
	{
		if (sp->time == 0.0f)
		{
			sp->time = static_cast<float>(RandomRange(static_cast<int>(sp->time_min), static_cast<int>(sp->time_max)));
		}

		if (elapsed >= sp->time)
		{
			sp->time = 0.0f;
			elapsed = 0.0f;
			start = true;
		}
		else
		{
			elapsed += *static_cast<const float*>(data);
		}
	}
	else if (sp->activation == 1)
	{
		if (GetDistanceSquared(params->target, sp->location) <= sp->location_radius)
		{
			start = true;
		}
	}

	// No start without the target's zone and its population.
	const weighted_vector<unsigned int>* population = nullptr;
	if (params->faction == -1)
	{
		Vector position;
		Matrix orientation;
		if (pub::SpaceObj::GetLocation(params->target, position, orientation) != 0 ||
			(sp->zone = params->system->find_smallest_zone(position)) == nullptr ||
			(population = sp->zone->get_population()) == nullptr)
		{
			start = false;
		}
	}

	if (!start)
	{
		return false;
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

	if (params->spawns.empty())
	{
		params->spawns.push_back(std::pair<Vector, float>(
			Vector(0.0f, static_cast<float>(RandomRange(0, 200)), -3000.0f), 80.0f));
		params->spawns.push_back(std::pair<Vector, float>(
			Vector(2000.0f, static_cast<float>(RandomRange(0, 200)), -3500.0f), 2.5f));
		params->spawns.push_back(std::pair<Vector, float>(
			Vector(-2000.0f, static_cast<float>(RandomRange(0, 200)), -3500.0f), 2.5f));
	}

	if (params->faction == -1)
	{
		// The factions that fly the classes of the groups ...
		VectorSet<unsigned int> factions;
		for (std::pair<RandomEncounterParams::ShipGroup, float>& group : params->groups)
		{
			for (std::pair<VectorSet<unsigned int>, float>& choice : group.first.choices)
			{
				VectorSet<unsigned int> fliers;
				GetFactionsWithClass(choice.first, fliers);
				for (unsigned int faction : fliers)
				{
					if (!factions.contains(faction))
					{
						factions.push_back(faction);
					}
				}
			}
		}

		// ... of the zone's population ...
		std::list<FactionWeight> candidates;
		FindZoneFactions(*population, factions, candidates);

		// ... hostile to the target.
		std::list<FactionWeight> hostile;
		if (ship->get_id() == params->target)
		{
			FindHostileFactions(candidates, params->player->get_rep(), hostile);
		}
		else
		{
			int rep;
			pub::SpaceObj::GetRep(params->target, rep);
			FindHostileFactions(candidates, rep, hostile);
		}

		if (hostile.empty())
		{
			return false;
		}

		params->faction = RandomElement(hostile)->first;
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

	return true;
}

// The save game's lines of the encounter.
void SPParams::dump(FILE* file)
{
	fprintf(file, "encounter_type = %s\n", "SP_Attack");

	if (activation == 2)
	{
		fprintf(file, "activation_type = time, %f, %f\n", time_min, time_max);
	}
	else if (activation == 1)
	{
		fprintf(file, "activation_type = location, %f, %f, %f, %d\n", location.x, location.y, location.z,
			location_radius);
	}
	else
	{
		fprintf(file, "activation_type = time_cumulative, %f\n", time);
	}

	if (target_name.len != 0)
	{
		fprintf(file, "target_ship_name = %s\n", target_name.data);
	}

	for (std::pair<ShipGroup, float>& group : groups)
	{
		fprintf(file, "formation = %s, %f, %d, %d", group.first.name.get_string(), group.first.weight,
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

	for (std::pair<Spawn, float>& spawn : spawns)
	{
		fprintf(file, "formation_position = %f, %f, %f\n", spawn.first.x, spawn.first.y, spawn.first.z);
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

// The encounter's values of a [RandomEncounter] / [MsnRandEnc] section (the
// reader's position is kept).
void SPPzr::read(RandomEncounterParams* params, INI_Reader& ini)
{
	SPParams* sp = static_cast<SPParams*>(params);
	INI_Reader::State state;
	ini.get_state(state);

	if (ini.is_header("RandomEncounter") || ini.is_header("MsnRandEnc"))
	{
		while (ini.read_value())
		{
			if (ini.is_value("label"))
			{
				params->ids.push_back(CreateID(ini.get_value_string(0)));
			}
			else if (ini.is_value("activation_type"))
			{
				const char* type = ini.get_value_string(0);
				if (_stricmp(type, "location") == 0)
				{
					if (sp->activation == 0)
					{
						sp->location.x = static_cast<float>(ini.value_num(1));
						sp->location.y = static_cast<float>(ini.value_num(2));
						sp->location.z = static_cast<float>(ini.value_num(3));
						const double radius = ini.value_num(4);
						sp->location_radius = LegacyFtol(radius * radius);
						sp->activation = 1;
					}
				}
				else if (_stricmp(type, "time") == 0 && sp->activation == 0)
				{
					sp->time_min = static_cast<float>(ini.value_num(1));
					sp->time_max = static_cast<float>(ini.value_num(2));
					sp->time = static_cast<float>(
						RandomRange(static_cast<int>(sp->time_min), static_cast<int>(sp->time_max)));
					sp->activation = 2;
				}
			}
			else if (ini.is_value("target_ship_name"))
			{
				params->target_name = ini.get_value_string(0);
			}
			else if (ini.is_value("formation"))
			{
				RandomEncounterParams::ShipGroup group;
				group.name = ini.get_value_string(0);
				group.formation = FindFormation(CreateID(ini.get_value_string(0)));
				group.weight = static_cast<float>(ini.value_num(1));
				group.min_ships = ini.get_value_int(2);
				group.max_ships = ini.get_value_int(3);

				// Then pairs of a ship class (its name cut to 63 characters) and
				// its weight.
				for (unsigned int i = 4; !ini.is_value_empty(i); i += 2)
				{
					const TString<64> name(ini.get_value_string(i));
					const VectorSet<unsigned int>* ship_class = FindShipClass(CreateID(name));
					if (ship_class != nullptr && !ship_class->empty())
					{
						const float weight = static_cast<float>(ini.value_num(i + 1));
						group.choices.push_back(std::pair<VectorSet<unsigned int>, float>(*ship_class, weight));
					}
				}

				params->groups.push_back(std::pair<RandomEncounterParams::ShipGroup, float>(group, group.weight));
			}
			else if (ini.is_value("formation_position"))
			{
				Vector position;
				position.x = static_cast<float>(ini.value_num(0));
				position.y = static_cast<float>(ini.value_num(1));
				position.z = static_cast<float>(ini.value_num(2));
				params->spawns.push_back(std::pair<Vector, float>(position, 1.0f));
			}
			else if (ini.is_value("orientation"))
			{
				params->spawn_angle = static_cast<float>(ini.value_num(0)) * MUL_DEG_TO_RAD;
				if (!ini.is_value_empty(1))
				{
					params->spawn_distance = static_cast<float>(ini.value_num(1));
				}
			}
			else if (ini.is_value("radius"))
			{
				params->empty_radius = static_cast<int>(ini.value_num(0));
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
			else if (ini.is_value("num_forms"))
			{
				params->min_forms = ini.get_value_int(0);
				params->max_forms = ini.get_value_int(1);
				params->encounters = static_cast<int>(RandomRange(params->min_forms, params->max_forms));
			}
			else if (ini.is_value("arrival_obj"))
			{
				// An object id, or the object's nickname.
				const char* value = ini.get_value_string(0);
				params->flags = LegacyAtoi(value) == 0 ? pub::GetNicknameId(value) : ini.get_value_int(0);
			}
		}
	}

	ini.set_state(state);
}

// The encounter waits for its activation again.
RandomEncounterParams* SPPzr::reset(RandomEncounterParams* params)
{
	params->target = 0;
	static_cast<SPParams*>(params)->time = 0.0f;
	elapsed = 0.0f;
	return params;
}
