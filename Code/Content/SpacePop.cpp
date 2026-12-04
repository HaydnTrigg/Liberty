#include <math.h>

#include <Common/ObjectType.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * SpacePop.cpp
 *
 * The content object "SpacePop": the random population of space. Every
 * frame it looks at the zones around each player's ship (the zones at the
 * ship, the "population_additive" zones within 2000 m, the ones ahead in the
 * ship's view within 4000 m) and lets their encounters (ZonePopulation.cpp)
 * spawn ships; a player who enters a trade lane, launches or arrives in a
 * system gets the zones at his position filled at once. The mission scripts
 * switch it on and off ("random_pop", "tradelane_attacks", "hostile_clamp")
 * and keep spheres free of new ships (AddEncounterZone).
 */

namespace
{
	// The switches of the mission scripts and of the systems.
	bool s_tradelane_attacks = true;
	bool s_random_pop = true;
	bool s_hostile_clamp_on = true;
	bool s_rpop_solar_detection = true;

	// The attitude a new ship and the ships around it keep at least towards
	// each other (AddEncounterShip).
	const float HOSTILE_CLAMP = static_cast<float>(REP_HOSTILE + 0.01);

	// The share of a field's density that counts against the zones', and the
	// share of the density of a zone ahead of the ship.
	const float FIELD_SHARE = 0.6f;
	const float AHEAD_SHARE = 0.33f;

	// How far ahead of a moving ship a zone ahead spawns.
	const float SPAWN_RANGE = 2500.0f;

	// The angles of the view the zones ahead are looked for in.
	const float VIEW_FOV = 1.2217305f;
	const float VIEW_NEAR = 0.9671219f;

	// A sphere no new ship starts in, in its system (0: every system).
	struct EncounterZone
	{
		unsigned int system;
		SpawnObstacle sphere;
	};

	// The spheres (AddEncounterZone / RemoveEncounterZone /
	// ClearEncounterZones).
	std::vector<EncounterZone> s_encounter_zones;

	// Whether a zone is the sphere (system, position, radius).
	bool IsSameZone(const EncounterZone& zone, unsigned int system, const Vector& position, float radius)
	{
		return zone.system == system && zone.sphere.position.equal(position, 0.01f) &&
			fabs(zone.sphere.radius - radius) < 1.0;
	}

	// The spheres of a system (with those of every system).
	std::vector<SpawnObstacle> GetEncounterZones(unsigned int system)
	{
		std::vector<SpawnObstacle> spheres;
		for (const EncounterZone& zone : s_encounter_zones)
		{
			if (zone.system == 0 || zone.system == system)
			{
				spheres.push_back(zone.sphere);
			}
		}
		return spheres;
	}

	// Whether a position of a system is inside one of its spheres.
	bool InObstacle(unsigned int system, const Vector& position)
	{
		for (const EncounterZone& zone : s_encounter_zones)
		{
			if ((zone.system == 0 || zone.system == system) &&
				(zone.sphere.position - position).fast_magnitude() < zone.sphere.radius)
			{
				return true;
			}
		}
		return false;
	}

	// Whether 'id' is one of the 'count' ids of 'list'.
	bool IsListed(unsigned int id, const unsigned int* list, unsigned int count)
	{
		for (unsigned int i = 0; i < count; i++)
		{
			if (list[i] == id)
			{
				return true;
			}
		}
		return false;
	}

	// The share of the ships each zone / field gets: its repop time against
	// the average, weighted by the largest density; the shares add up to 1.
	void GetZoneShares(const std::vector<SystemZone*>& zones, const std::vector<SystemZone*>& fields,
		std::vector<float>& zone_shares, std::vector<float>& field_shares)
	{
		float total = 0.0f;
		unsigned int density = 0;
		for (const SystemZone* zone : zones)
		{
			total += zone->population.repop_time;
			const unsigned int zone_density = zone->population.get_density();
			if (zone_density > density)
			{
				density = zone_density;
			}
		}
		for (const SystemZone* field : fields)
		{
			total += field->population.repop_time;
			const unsigned int field_density = static_cast<unsigned int>(field->population.get_density() * FIELD_SHARE);
			if (field_density > density)
			{
				density = field_density;
			}
		}

		const size_t count = zones.size() + fields.size();
		const float average = count == 0 ? 0.0f : total / count;

		std::vector<float> shares;
		shares.reserve(count);
		float sum = 0.0f;
		for (const SystemZone* zone : zones)
		{
			const float share = static_cast<float>(density) / zone->population.repop_time * average;
			shares.push_back(share);
			sum += share;
		}
		for (const SystemZone* field : fields)
		{
			const float share = static_cast<float>(density) / field->population.repop_time * average;
			shares.push_back(share);
			sum += share;
		}

		// The zones' shares come first, then the fields'.
		for (size_t i = 0; i < shares.size(); i++)
		{
			std::vector<float>& result = i < zones.size() ? zone_shares : field_shares;
			result.push_back(sum == 0.0f ? 0.0f : shares[i] / sum);
		}
	}
}

unsigned int g_space_pop_controller;

const char SpacePop::NAME[] = "SpacePop";

SpacePop::SpacePop(const unsigned int& id)
{
	g_space_pop_controller = id;
	pub::Controller::SetHeartbeatInterval(g_space_pop_controller, 3.0f);
}

// A new NPC ship of an encounter near a player's ship: with the mission's
// attitude clamp, or the player's flag 4, the attitudes between it and the
// ships around are kept above HOSTILE_CLAMP - between the random population
// and the others (players included).
void AddEncounterShip(PlayerShip* ship, NpcShipInfo* info)
{
	if (!g_att_clamp && (FindPlayerByShip(ship->get_id())->get_flags() & 4) == 0)
	{
		return;
	}

	unsigned int ids[64];
	unsigned int count;
	pub::System::ScanObjects(ship->get_system()->get_id(), ids, 64, Vector(0.0f, 0.0f, 0.0f), -1.0f, OBJ_SHIPS, count);

	const int rep = info->rep->get_rep();
	for (unsigned int i = 0; i < count; i++)
	{
		bool clamp = info->controller == g_space_pop_controller;
		NpcShip* npc = ship->get_system()->find_npc_ship(ids[i]);
		if (npc != nullptr)
		{
			clamp = npc->is_space_pop() != clamp;
		}
		else if (FindPlayerByShip(ids[i]) == nullptr)
		{
			continue;
		}

		if (clamp)
		{
			int other;
			float attitude;
			pub::SpaceObj::GetRep(ids[i], other);
			pub::Reputation::GetAttitude(rep, other, attitude);
			if (attitude < HOSTILE_CLAMP)
			{
				pub::Reputation::SetAttitude(rep, other, HOSTILE_CLAMP);
			}
			pub::Reputation::GetAttitude(other, rep, attitude);
			if (attitude < HOSTILE_CLAMP)
			{
				pub::Reputation::SetAttitude(other, rep, HOSTILE_CLAMP);
			}
		}
	}
}

bool GetHostileClamp()
{
	return s_hostile_clamp_on;
}

void SetHostileClamp(bool on)
{
	s_hostile_clamp_on = on;
}

// A system's "rpop_solar_detection" (single player only).
void SetRpopSolarDetection(bool detect)
{
	if (pub::SinglePlayer())
	{
		s_rpop_solar_detection = detect;
	}
}

bool GetRpopSolarDetection()
{
	return pub::SinglePlayer() ? s_rpop_solar_detection : true;
}

void SetRandomPop(bool on)
{
	s_random_pop = on;
}

bool GetRandomPop()
{
	return s_random_pop;
}

void SetTradelaneAttacks(bool on)
{
	s_tradelane_attacks = on;
}

bool GetTradelaneAttacks()
{
	return s_tradelane_attacks;
}

void AddEncounterZone(unsigned int system, Vector position, float radius)
{
	for (const EncounterZone& zone : s_encounter_zones)
	{
		if (IsSameZone(zone, system, position, radius))
		{
			return;
		}
	}
	s_encounter_zones.push_back(EncounterZone{ system, SpawnObstacle(position, radius) });
}

void RemoveEncounterZone(unsigned int system, Vector position, float radius)
{
	for (std::vector<EncounterZone>::iterator it = s_encounter_zones.begin(); it != s_encounter_zones.end(); ++it)
	{
		if (IsSameZone(*it, system, position, radius))
		{
			s_encounter_zones.erase(it);
			return;
		}
	}
}

void ClearEncounterZones()
{
	s_encounter_zones.clear();
}

// The zones at 'position' (unless it is in one of the obstacles).
void SpacePop::populate_at(SystemInfo* system, PlayerShip* ship, const Vector& position)
{
	if (InObstacle(system->get_id(), position))
	{
		return;
	}

	std::vector<SystemZone*> zones;
	std::vector<SystemZone*> fields;
	std::vector<SystemZone*> others;
	const Transform place(position);
	bool empty;
	GetZonesAt(system, place, zones, fields, others, empty);
	if (!empty)
	{
		populate_zones(system, ship, place, zones, fields);
	}
}

// The zones 1200 m beyond the ring 'index' of a lane, seen from its
// neighbour.
void SpacePop::populate_lane(SystemInfo* system, TradeLane* lane, const int& index, PlayerShip* ship)
{
	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(lane->rings[index].ring, position, orientation);

	Vector previous;
	Matrix previous_orientation;
	pub::SpaceObj::GetLocation(lane->rings[index == 0 ? 1 : index - 1].ring, previous, previous_orientation);

	Vector direction = position - previous;
	direction.normalize();
	populate_at(system, ship, direction * 1200.0f + position);
}

void GetZonesAt(SystemInfo* system, const Transform& place, std::vector<SystemZone*>& zones,
	std::vector<SystemZone*>& fields, std::vector<SystemZone*>& others, bool& empty)
{
	zones.clear();
	fields.clear();
	others.clear();

	// The zones the place is in: those with a patrol path, and of the others
	// the smallest, put in at a random place.
	unsigned int inside[20];
	unsigned int inside_count;
	pub::System::InZones(system->get_id(), place.get_position(), 10.0f, inside, 20, inside_count);

	int nearest = -1;
	float nearest_radius = -1.0f;
	for (unsigned int i = 0; i < inside_count; i++)
	{
		SystemZone* zone = system->find_zone(inside[i]);
		if (zone == nullptr || zone->unpopulated)
		{
			continue;
		}

		if (zone->path != nullptr)
		{
			zones.push_back(zone);
			continue;
		}

		const float radius = zone->trade_lane ? 0.0f : zone->get_radius();
		if (nearest_radius == -1.0f || nearest_radius > radius)
		{
			if (nearest != -1)
			{
				inside[nearest] = 0;
			}
			nearest_radius = radius;
			nearest = static_cast<int>(i);
		}
		else
		{
			inside[i] = 0;
		}
	}

	if (nearest != -1)
	{
		SystemZone* nearest_zone = system->find_zone(inside[nearest]);
		zones.insert(zones.begin() + RandomIndex(static_cast<int>(zones.size()) + 1), nearest_zone);
	}

	empty = false;
	for (const SystemZone* zone : zones)
	{
		if (zone->population.density == 0)
		{
			empty = true;
			return;
		}
	}

	// The "population_additive" zones near the place ...
	unsigned int near_zones[20];
	unsigned int near_count;
	pub::System::InZones(system->get_id(), place.get_position(), 2000.0f, near_zones, 20, near_count);
	for (unsigned int i = 0; i < near_count; i++)
	{
		if (IsListed(near_zones[i], inside, inside_count))
		{
			continue;
		}

		SystemZone* zone = system->find_zone(near_zones[i]);
		if (zone != nullptr && !zone->unpopulated && zone->population.population_additive)
		{
			fields.push_back(zone);
		}
	}

	// ... and those ahead in its view.
	unsigned int view_zones[20];
	unsigned int view_count;
	pub::System::InZones(system->get_id(), place, VIEW_FOV, VIEW_NEAR, 4000.0f, view_zones, 20, view_count);
	for (unsigned int i = 0; i < view_count; i++)
	{
		if (IsListed(view_zones[i], inside, inside_count) || IsListed(view_zones[i], near_zones, near_count))
		{
			continue;
		}

		SystemZone* zone = system->find_zone(view_zones[i]);
		if (zone != nullptr && pub::Zone::GetDistance(view_zones[i], place.get_position()) <= 4000.0f && !zone->unpopulated &&
			zone->population.population_additive)
		{
			others.push_back(zone);
		}
	}
}

// The zones around every player's ship in space.
void SpacePop::populate()
{
	for (const std::pair<const unsigned int, MPlayer*>& entry : g_players)
	{
		PlayerShip* ship = entry.second->ship;
		if (ship == nullptr || ship->in_trade_lane())
		{
			continue;
		}

		SystemInfo* system = entry.second->get_system();
		const Transform place = ship->get_transform();
		Vector velocity;
		Vector angular;
		ship->get_motion(velocity, angular);

		std::vector<SystemZone*> zones;
		std::vector<SystemZone*> fields;
		std::vector<SystemZone*> others;
		bool empty;
		GetZonesAt(system, place, zones, fields, others, empty);
		if (!empty)
		{
			// In single player the zones ahead count too.
			if (!pub::SinglePlayer())
			{
				others.clear();
			}
			populate_moving(system, ship, place, velocity, zones, fields, others);
		}
	}
}

// One encounter of the zones at a moving ship: the first zone that spawns
// anything ends it.
void SpacePop::populate_moving(SystemInfo* system, PlayerShip* ship, const Transform& place, const Vector& velocity,
	const std::vector<SystemZone*>& zones, const std::vector<SystemZone*>& fields,
	const std::vector<SystemZone*>& others)
{
	unsigned int density = 0;
	for (const SystemZone* zone : zones)
	{
		if (zone->population.get_density() > density)
		{
			density = zone->population.get_density();
		}
	}
	for (const SystemZone* field : fields)
	{
		// (As shipped: the field's share was compared, its whole density taken.)
		const unsigned int field_density = static_cast<unsigned int>(field->population.get_density() * FIELD_SHARE);
		if (field_density > density)
		{
			density = field_density;
		}
	}

	const float time = static_cast<float>(GetGameTime());
	const std::vector<SpawnObstacle> obstacles = GetEncounterZones(system->get_id());
	if (!CheckObstacles(place.translation, &obstacles, true, false))
	{
		return;
	}

	int spawned = 0;
	for (std::vector<SystemZone*>::const_iterator it = zones.begin(); it != zones.end() && spawned == 0; ++it)
	{
		SpawnLocation location(false, 0, g_space_pop_controller, ship, place, velocity, obstacles);
		spawned = (*it)->population.spawn(location, time, 1.0f, density);
	}

	for (std::vector<SystemZone*>::const_iterator it = fields.begin(); it != fields.end() && spawned == 0; ++it)
	{
		SpawnLocation location(false, 1, g_space_pop_controller, ship, place, velocity, obstacles);
		spawned = (*it)->population.spawn(location, time, 1.0f, density);
	}

	// A zone ahead spawns behind the place it is seen from.
	for (std::vector<SystemZone*>::const_iterator it = others.begin(); it != others.end() && spawned == 0; ++it)
	{
		ZonePopulation& population = (*it)->population;
		SpawnLocation location(false, 2, g_space_pop_controller, ship,
			Transform(place.rotate_translate(Vector(0.0f, 0.0f, SPAWN_RANGE * -2.0f))), Vector(0.0f, 0.0f, 0.0f),
			obstacles);
		const unsigned int ahead = static_cast<unsigned int>(population.get_density() * AHEAD_SHARE);
		spawned = population.spawn(location, time, 1.0f, ahead);
	}
}

// The zones / fields at a place spawn up to the largest density (in
// multiplayer less the ships there), each its share.
void SpacePop::populate_zones(SystemInfo* system, PlayerShip* ship, const Transform& place,
	const std::vector<SystemZone*>& zones, const std::vector<SystemZone*>& fields)
{
	unsigned int density = 0;
	for (const SystemZone* zone : zones)
	{
		if (zone->population.get_density() > density)
		{
			density = zone->population.get_density();
		}
	}
	for (const SystemZone* field : fields)
	{
		const unsigned int field_density = static_cast<unsigned int>(field->population.get_density() * FIELD_SHARE);
		if (field_density > density)
		{
			density = field_density;
		}
	}

	int most = static_cast<int>(density);
	if (!pub::SinglePlayer())
	{
		most = static_cast<int>(density) - CountShipsInView(system, place, g_density_range_mp, 0.0f, nullptr);
	}

	std::vector<float> zone_shares;
	std::vector<float> field_shares;
	GetZoneShares(zones, fields, zone_shares, field_shares);

	const float time = static_cast<float>(GetGameTime());
	const std::vector<SpawnObstacle> obstacles = GetEncounterZones(system->get_id());
	if (!CheckObstacles(place.translation, &obstacles, true, false))
	{
		return;
	}

	// Each zone spawns until it has its share of 'most' (at least one ship)
	// or spawns nothing more.
	int spawned = 0;
	const auto spawn_share = [&](SystemZone* zone, float zone_share)
	{
		SpawnLocation location(true, 0, g_space_pop_controller, ship, place, Vector(0.0f, 0.0f, 0.0f), obstacles);
		const float share = zone_share == 0.0f ? -1.0f : zone_share;
		float ships = most * share;
		if (ships <= 0.0f)
		{
			return;
		}
		if (ships < 1.0f)
		{
			ships = 1.0f;
		}

		const unsigned int max = static_cast<unsigned int>(static_cast<int>(ships));
		int count = 0;
		int created;
		do
		{
			created = zone->population.spawn_ships(location, time, max);
			count += created;
			if (ship != nullptr)
			{
				ship->update(0.0f);
			}
		}
		while (created != 0 && count < ships);
		spawned += count;
	};

	for (unsigned int i = 0; i < zones.size() && spawned < most; i++)
	{
		spawn_share(zones[i], zone_shares[i]);
	}
	for (unsigned int i = 0; i < fields.size() && spawned < most; i++)
	{
		spawn_share(fields[i], field_shares[i]);
	}
}

void SpacePop::handle_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		if (GetRandomPop())
		{
			populate();
		}
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
		// A player's ship arrives from another system.
		if (GetRandomPop())
		{
			const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);
			MPlayer* player = FindPlayer(enter->client);
			if (player != nullptr && player->ship != nullptr && enter->fromSystem != 0)
			{
				populate_at(player->get_system(), player->ship, enter->position);
			}
		}
		break;

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		if (GetRandomPop())
		{
			MPlayer* player = FindPlayer(static_cast<const PlayerLaunchedMessage*>(data)->client);
			if (player == nullptr || player->ship == nullptr)
			{
				break;
			}
			const Vector position = player->ship->get_position();
			populate_at(player->get_system(), player->ship, position);
		}
		break;

	case CONTROLLER_MSG_TRADELANE_ENTER:
	{
		// A player's ship enters a trade lane: the zones beyond the end of
		// the lane it flies to (and the lane attacks, "tradelane_attacks").
		const TradelaneMessage* enter = static_cast<const TradelaneMessage*>(data);
		SystemInfo* system = GetSystemInfo(enter->system);
		if (system == nullptr || system->find_ship(enter->ship) == nullptr)
		{
			break;
		}

		TradeLane* lane;
		if (!system->find_trade_lane(enter->ring1, lane))
		{
			break;
		}

		unsigned int entry = static_cast<unsigned int>(-1);
		unsigned int target = static_cast<unsigned int>(-1);
		for (unsigned int i = 0; i < lane->rings.size(); i++)
		{
			if (lane->rings[i].ring == enter->ring1)
			{
				entry = i;
				if (target != static_cast<unsigned int>(-1))
				{
					break;
				}
			}
			else if (lane->rings[i].ring == enter->ring2)
			{
				target = i;
				if (entry != static_cast<unsigned int>(-1))
				{
					break;
				}
			}
		}

		if (!GetRandomPop())
		{
			break;
		}

		MPlayer* player = FindPlayerByShip(enter->ship);
		if (player == nullptr)
		{
			break;
		}

		PlayerShip* ship = player->ship;
		if (entry < target)
		{
			if (GetTradelaneAttacks())
			{
				system->attack_trade_lane(ship, 1, static_cast<int>(entry), lane);
			}
			const int last = static_cast<int>(lane->rings.size()) - 1;
			populate_lane(system, lane, last, ship);
		}
		else
		{
			if (GetTradelaneAttacks())
			{
				system->attack_trade_lane(ship, -1, static_cast<int>(entry), lane);
			}
			const int first = 0;
			populate_lane(system, lane, first, ship);
		}
		break;
	}
	}
}
