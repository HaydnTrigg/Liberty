#include <math.h>
#include <stdio.h>
#include <stdlib.h>

#include <vector>

#include <Common/weighted_vector.h>

#include "DestroyMission/DestroyMission.h"
#include "PlayerClasses.h"

/*
 * MissionCreator.cpp
 *
 * The mission board's side of the destroy missions: the description of a
 * mission (DestroyMissionInfo, saved as [RandomMission]) and the creator that
 * makes it for an offer - a mission zone the player reaches in time, an enemy
 * faction there, the vignette - describes it to the mission vendor and tells
 * whether the player may take it.
 */

namespace
{
	// The speed the search assumes a ship travels at, and the seconds it
	// takes to reach a zone, to enter and leave a trade lane, to go through a
	// jump gate.
	const float TRAVEL_SPEED = 300.0f;
	const float ZONE_TIME = 10.0f;
	const float LANE_TIME = 10.0f;
	const float JUMP_TIME = 45.0f;

	// The seconds of travel a mission zone may be away from the offering
	// base: single player, and per other player in the system (multiplayer),
	// at most MAX_RANGE.
	const float BASE_RANGE = 90.0f;
	const float RANGE_PER_PLAYER = 30.0f;
	const float MAX_RANGE = 300.0f;

	// The radius of the search for enemy factions around the mission zone.
	const float ENEMY_RADIUS = 7500.0f;

	// The reputation at or below which a faction is an enemy of the offering
	// one.
	const float REP_ENEMY = -0.2f;

	// A faction id the enemy search skips. (As shipped: no nickname id is that
	// small, so it never matches.)
	const unsigned int SKIPPED_FACTION = 25320;

	// The reputation change of a mission's success / failure.
	const float REP_REWARD = 0.15f;
	const float REP_HIT = -0.15f;

	// No faction (find_enemy_group).
	const unsigned int NO_FACTION = static_cast<unsigned int>(-1);

	// A position no jump gate has.
	const float NO_POSITION = 1e10f;

	// The text ids of the offer (a line with the mission's system, one with
	// the offering faction) and of the reason a player may not take it.
	const unsigned int IDS_OFFER_SYSTEM = 1844;
	const unsigned int IDS_OFFER_FACTION = 1834;
	const unsigned int IDS_UNREACHABLE = 1856;

	// accept's reason: the mission's system is out of the player's reach.
	const int REASON_UNREACHABLE = 2;

	// How many zones InZones reports at most.
	const unsigned int MAX_ZONES = 256;

	// Which zones of a system are mission zones for a faction (FactionProps'
	// legality: 1 lawful, 2 unlawful).
	const int LEGALITY_LAWFUL = 1;
	const int LEGALITY_UNLAWFUL = 2;

	// The zones the destroy missions use now: a zone is offered by one
	// mission at a time.
	VectorSet<unsigned int> s_objective_zones;

	// The enemies of 'group' among a zone's population.
	void AddEnemyGroups(const weighted_vector<unsigned int>* population, unsigned int group, VectorSet<unsigned int>& groups)
	{
		for (weighted_vector<unsigned int>::base::const_iterator it = population->begin(); it != population->end(); ++it)
		{
			if (it->first == SKIPPED_FACTION)
			{
				continue;
			}

			float reputation;
			pub::Reputation::GetReputation(group, it->first, reputation);
			if (reputation <= REP_ENEMY)
			{
				groups.insert(it->first);
			}
		}
	}

	// What EnumerateZones hands the zones of a system to.
	struct ZoneList : public pub::System::ZoneEnumerator
	{
		void zone(const unsigned int& id, INI_Reader& ini) override
		{
			zones.push_back(id);
		}

		std::vector<unsigned int> zones;
	};
}

// ---- DestroyMissionInfo -----------------------------------------------------

DestroyMissionInfo::~DestroyMissionInfo()
{
	if (objective_zone != 0)
	{
		s_objective_zones.remove(objective_zone);
	}
}

void DestroyMissionInfo::save(FILE* file)
{
	RandomMissionInfo::save(file);
	fprintf(file, "enemy_group = %u\n", enemy_group);
	fprintf(file, "dest_sys = %u\n", system);

	char x[32];
	char y[32];
	char z[32];
	fprintf(file, "objective_pos = %s,%s,%s\n", LegacyFormatG(x, sizeof(x), objective_position.x),
		LegacyFormatG(y, sizeof(y), objective_position.y), LegacyFormatG(z, sizeof(z), objective_position.z));
	fprintf(file, "objective_zone = %u\n", objective_zone);
	fprintf(file, "random_seed = %u\n", random_seed);
	fprintf(file, "\n");
}

void DestroyMissionInfo::read_value(INI_Reader& ini)
{
	RandomMissionInfo::read_value(ini);

	if (ini.is_value("enemy_group"))
	{
		enemy_group = ini.get_value_int(0);
	}
	else if (ini.is_value("dest_sys"))
	{
		system = ini.get_value_int(0);
	}
	else if (ini.is_value("objective_pos"))
	{
		objective_position.x = ini.get_value_float(0);
		objective_position.y = ini.get_value_float(1);
		objective_position.z = ini.get_value_float(2);
	}
	else if (ini.is_value("objective_zone"))
	{
		objective_zone = ini.get_value_int(0);
		s_objective_zones.insert(objective_zone);
	}
	else if (ini.is_value("random_seed"))
	{
		random_seed = ini.get_value_int(0);
	}
}

// ---- DestroyMissionCreator ----------------------------------------------------

void DestroyMissionCreator::new_info()
{
	info.release();
	info.object = new DestroyMissionInfo;
}

// The generator is seeded with the description's seed (the C library's one
// random state, as shipped), so a loaded mission gets the same encounters.
int DestroyMissionCreator::finish()
{
	VignetteParams params;
	params.offer_group = info->offer_group;
	params.enemy_group = info->enemy_group;
	params.reward = info->reward;
	params.rep_reward = info->rep_reward;
	params.rep_hit = info->rep_hit;
	params.offer_base = info->offer_base;
	params.difficulty = info->difficulty;
	params.zone = info->objective_zone;
	params.position = info->objective_position;
	params.player = info->player;
	params.system = info->system;

	RefPtr<EncounterDesc> encounter;

	srand(info->random_seed);
	if (g_vignette_generator->create(params, encounter, info->tree_path))
	{
		info->encounters.push_back(encounter);
		info->text = encounter->title;
	}

	return info->encounters.empty() ? 2 : 0;
}

// The description of a mission of a save game ([RandomMission]); the reader
// is left where it was.
bool DestroyMissionCreator::load(INI_Reader& ini, const pub::Controller::CreateParms*& parms, unsigned int player)
{
	bool loaded = false;
	INI_Reader::State position;

	ini.get_state(position);
	ini.reset();

	new_info();
	info->player = player;

	while (ini.read_header())
	{
		if (ini.is_header("RandomMission"))
		{
			while (ini.read_value())
			{
				info->read_value(ini);
			}
			loaded = finish() == 0;
		}
	}

	ini.set_state(position);
	parms = info.object;
	return loaded;
}

// As shipped: the system of the text is the creator's description's, the rest
// the given one's (the same description in practice).
void DestroyMissionCreator::describe(const pub::Controller::CreateParms* parms, MissionVendorOfferDescription& description)
{
	const DestroyMissionInfo* offer = static_cast<const DestroyMissionInfo*>(parms);

	description.base = offer->offer_base;
	description.type = offer->encounters.front()->mission_type + 1;

	description.text0.begin_mad_lib(IDS_OFFER_SYSTEM);
	description.text0.append_system(info->system);
	description.text0.end_mad_lib();

	unsigned int name;
	description.text1.begin_mad_lib(IDS_OFFER_FACTION);
	pub::Reputation::GetGroupName(offer->offer_group, name);
	description.text1.append_string(name);
	description.text1.end_mad_lib();

	description.text2 = offer->text;
	description.reward = offer->reward;
	description.client = offer->player;
}

bool DestroyMissionCreator::is_blocked(unsigned int from, unsigned int to, unsigned int player)
{
	if (from == to)
	{
		return false;
	}
	if (from == 0 || to == 0 || player == 0)
	{
		return true;
	}

	VectorSet<unsigned int> locked;
	GetLockedGates(player, locked);

	unsigned int system = from;
	while (system != to)
	{
		const unsigned int gate = GetNextJump(system, to, info->jump_pref);
		if (gate == 0 || locked.contains(gate))
		{
			return true;
		}
		GetJumpDestination(system, gate, system);
	}

	return false;
}

// As shipped: the creator's description is tested, not the given one.
bool DestroyMissionCreator::accept(const pub::Controller::CreateParms* parms, FmtStr& text, int& reason)
{
	unsigned int system;
	pub::GetSystem(system, info->offer_base);

	if (system != info->system && is_blocked(system, info->system, info->player))
	{
		text.begin_mad_lib(IDS_UNREACHABLE);
		text.end_mad_lib();
		reason = REASON_UNREACHABLE;
		return false;
	}

	return true;
}

void DestroyMissionCreator::find_zones(SystemInfo* system, const Vector& position, float range,
	VectorSet<unsigned int>& zones)
{
	if (range <= 0.0f)
	{
		return;
	}

	unsigned int found[MAX_ZONES];
	unsigned int count;
	pub::System::InZones(system->get_id(), position, TRAVEL_SPEED * range, found, MAX_ZONES, count);

	for (unsigned int i = 0; i < count; i++)
	{
		const SystemZone* zone = system->find_zone(found[i]);
		if (zone != nullptr && (zone->lawful_missions || zone->unlawful_missions))
		{
			zones.insert(found[i]);
		}
	}
}

// From the nearer end of each trade lane near 'position' the search goes on at
// its other end.
void DestroyMissionCreator::find_lane_zones(unsigned int player, SystemInfo* system, const Vector& position, float range,
	VectorSet<unsigned int>& zones)
{
	if (range <= LANE_TIME)
	{
		return;
	}

	VectorSet<const SystemLane*> lanes;
	system->find_lanes(position, TRAVEL_SPEED * range, lanes);

	for (const SystemLane* lane : lanes)
	{
		const float start_distance = (lane->start - position).magnitude_squared();
		const float end_distance = (lane->end - position).magnitude_squared();

		float distance;
		Vector exit;
		if (start_distance < end_distance)
		{
			distance = sqrtf(start_distance);
			exit = lane->end;
		}
		else
		{
			distance = sqrtf(end_distance);
			exit = lane->start;
		}

		if (distance > 0.0f)
		{
			const float left = range - distance / TRAVEL_SPEED - LANE_TIME;
			if (left > 0.0f)
			{
				find_reachable_zones(player, system, exit, left, zones);
			}
		}
	}
}

// Through each jump gate / hole of the faction's preferred kind that is not
// locked for the player the search goes on in the system behind it, at the
// gate it comes out of.
void DestroyMissionCreator::find_gate_zones(unsigned int player, SystemInfo* system, const Vector& position, float range,
	VectorSet<unsigned int>& zones)
{
	if (range <= JUMP_TIME)
	{
		return;
	}

	const unsigned int preference = FindFactionProps(info->offer_group)->jump_preference;

	for (const SystemConnection& connection : system->connections)
	{
		const float distance = (position - connection.position).magnitude();
		if (distance <= 0.0f || (preference != 0 && preference != connection.type))
		{
			continue;
		}

		const float left = range - distance / TRAVEL_SPEED - JUMP_TIME;
		if (left <= 0.0f || IsGateLocked(player, connection.destination))
		{
			continue;
		}

		SystemInfo* destination = GetSystemInfo(connection.system);
		LoadPendingSystem(destination->get_id());

		for (const SystemConnection& gate : destination->connections)
		{
			if (gate.object == connection.destination)
			{
				const Vector& exit = gate.position;
				if (exit.x != NO_POSITION && exit.y != NO_POSITION && exit.z != NO_POSITION)
				{
					find_reachable_zones(player, destination, exit, left, zones);
				}
				break;
			}
		}
	}
}

void DestroyMissionCreator::find_reachable_zones(unsigned int player, SystemInfo* system, const Vector& position,
	float range, VectorSet<unsigned int>& zones)
{
	range -= ZONE_TIME;
	find_zones(system, position, range, zones);
	find_lane_zones(player, system, position, range, zones);
	find_gate_zones(player, system, position, range, zones);
}

// The reachable zones that no other mission offers now and that are mission
// zones of the offering faction's kind; one of them at random, unless the
// player cannot travel to its system.
unsigned int DestroyMissionCreator::find_objective_zone(unsigned int player, SystemInfo* system, const Vector& position,
	float range)
{
	LoadPendingSystem(system->get_id());

	VectorSet<unsigned int> zones;
	find_reachable_zones(player, system, position, range, zones);

	for (VectorSet<unsigned int>::iterator it = zones.begin(); it != zones.end();)
	{
		const SystemZone* zone = GetSystemInfo(pub::Zone::GetSystem(*it))->find_zone(*it);
		const int legality = FindFactionProps(info->offer_group)->legality;

		if (!s_objective_zones.contains(*it) &&
			((legality == LEGALITY_LAWFUL && zone->lawful_missions) || (legality == LEGALITY_UNLAWFUL && zone->unlawful_missions)))
		{
			++it;
		}
		else
		{
			it = zones.erase(it);
		}
	}

	if (zones.empty())
	{
		return 0;
	}

	const unsigned int zone = *RandomElement(zones);
	if (is_blocked(system->get_id(), pub::Zone::GetSystem(zone), player))
	{
		return 0;
	}
	return zone;
}

unsigned int DestroyMissionCreator::find_enemy_group(SystemInfo* system, const Vector& position, unsigned int group)
{
	LoadPendingSystem(system->get_id());

	VectorSet<unsigned int> groups;
	const weighted_vector<unsigned int>* population;

	unsigned int found[MAX_ZONES];
	unsigned int count;
	pub::System::InZones(system->get_id(), position, ENEMY_RADIUS, found, MAX_ZONES, count);
	for (unsigned int i = 0; i < count; i++)
	{
		pub::Zone::GetPopulation(found[i], population);
		AddEnemyGroups(population, group, groups);
	}

	if (groups.empty())
	{
		ZoneList list;
		pub::System::EnumerateZones(system->get_id(), list);
		for (unsigned int zone : list.zones)
		{
			pub::Zone::GetPopulation(zone, population);
			AddEnemyGroups(population, group, groups);
		}
	}

	return groups.empty() ? NO_FACTION : *RandomElement(groups);
}

// The C library's random state is seeded with a new seed of its own, which
// the description keeps: the vignette is built again from it when the game
// is loaded.
int DestroyMissionCreator::create(const MissionParams& params, const pub::Controller::CreateParms*& parms)
{
	int result = 3;

	new_info();
	info->random_seed = rand();
	srand(info->random_seed);

	info->player = params.client;
	info->offer_base = params.base;
	info->offer_group = params.faction;
	info->difficulty = params.difficulty;
	info->reward = GetMissionReward(info->difficulty);
	info->rep_reward = REP_REWARD;
	info->rep_hit = REP_HIT;

	Vector position;
	FindBaseInfo(info->offer_base)->find_dock_object(position);

	SystemInfo* system = FindPlayer(info->player)->get_system();
	LoadPendingSystem(system->get_id());

	float range = BASE_RANGE;
	if (!pub::SinglePlayer())
	{
		const int others = static_cast<int>(FindPlayer(info->player)->get_system()->get_players().size()) - 1;
		range = others * RANGE_PER_PLAYER + BASE_RANGE;
		if (range > MAX_RANGE)
		{
			range = MAX_RANGE;
		}
	}

	const unsigned int zone = find_objective_zone(info->player, system, position, range);
	if (zone != 0)
	{
		s_objective_zones.insert(zone);

		info->system = pub::Zone::GetSystem(zone);
		SystemInfo* destination = GetSystemInfo(info->system);
		info->objective_zone = zone;
		info->objective_position = pub::Zone::GetPos(zone);

		info->enemy_group = find_enemy_group(destination, info->objective_position, info->offer_group);
		if (info->enemy_group == NO_FACTION)
		{
			unsigned int base_system = 0;
			pub::GetSystem(base_system, info->offer_base);
			SystemInfo* home = GetSystemInfo(base_system);
			if (home != nullptr)
			{
				info->enemy_group = find_enemy_group(home, Vector(0.0f, 0.0f, 0.0f), info->offer_group);
			}
		}

		result = info->enemy_group != NO_FACTION ? finish() : 1;
	}

	parms = info.object;
	return result;
}
