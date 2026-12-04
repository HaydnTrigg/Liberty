#include <math.h>
#include <stdlib.h>

#include <Common/ObjectType.h>

#include "PlayerClasses.h"
#include "SystemInfo/SystemInfo.h"

/*
 * TradeLanes.cpp
 *
 * The trade lanes of a system: built from the system file's rings or from
 * the rings in space, the ships flying them, and the trade lane attack on a
 * player's ship that enters a lane.
 */

namespace
{
	// How near a player's ship may be to the ring a trade lane attack starts
	// at.
	const float LANE_ATTACK_PLAYER_RANGE = 5000.0f;

	// The factions of 'factions' hostile to 'affiliation' ('factions' may be
	// 'hostile' itself).
	void GetHostileFactions(const weighted_vector<unsigned int>& factions, unsigned int affiliation,
		weighted_vector<unsigned int>& hostile)
	{
		weighted_vector<unsigned int> all(factions);

		hostile.clear();
		for (const std::pair<unsigned int, float>& faction : all)
		{
			if (GetAttitude(faction.first, affiliation) & ATTITUDE_FLAG_HOSTILE)
			{
				hostile.push_back(faction);
			}
		}
	}

	// The record of a ring of a lane.
	TradeLaneRing MakeLaneRing(const TradeLaneRingInfo& info)
	{
		return TradeLaneRing(info.ring, info.position, info.transform, info.reputation);
	}
}

// The same lane: both have rings and their first rings are the same object.
bool TradeLaneRings::operator==(const TradeLaneRings& other) const
{
	return !empty() && !other.empty() && front().ring == other.front().ring;
}

std::vector<TradeLane>& SystemInfo::get_trade_lanes()
{
	return lanes;
}

// The trade lanes of the system file's rings: each lane is followed from a
// ring along prev_ring / next_ring (the rings are used up); the number of
// lanes. A ring without a previous / next ring is the start / end of its
// lane.
int SystemInfo::build_trade_lanes(std::map<unsigned int, TradeLaneRingInfo>& rings)
{
	lanes.clear();

	while (!rings.empty())
	{
		std::map<unsigned int, TradeLaneRingInfo>::iterator it = rings.begin();
		TradeLane lane;

		lane.rings.push_back(MakeLaneRing(it->second));
		lane.orientation.set_orientation(it->second.transform.get_orientation());
		if (IsNullID(it->second.prev_ring))
		{
			lane.start = it->second.position;
		}
		if (IsNullID(it->second.next_ring))
		{
			lane.end = it->second.position;
		}

		const unsigned int first = it->second.ring;
		unsigned int prev = it->second.prev_ring;
		unsigned int next = it->second.next_ring;
		rings.erase(it);

		// The rings before the first one, each in front of the ring found
		// last.
		unsigned int id = first;
		for (std::map<unsigned int, TradeLaneRingInfo>::iterator previous = rings.find(prev); previous != rings.end();
			previous = rings.find(prev))
		{
			lane.rings.insert(lane.find_ring(id), MakeLaneRing(previous->second));
			if (IsNullID(previous->second.prev_ring))
			{
				lane.start = previous->second.position;
			}
			id = prev;
			prev = previous->second.prev_ring;
			rings.erase(previous);
		}

		// The rings after it, each behind the ring found last.
		id = first;
		for (std::map<unsigned int, TradeLaneRingInfo>::iterator following = rings.find(next); following != rings.end();
			following = rings.find(next))
		{
			lane.rings.insert(lane.find_ring(id) + 1, MakeLaneRing(following->second));
			if (IsNullID(following->second.next_ring))
			{
				lane.end = following->second.position;
			}
			id = next;
			next = following->second.next_ring;
			rings.erase(following);
		}

		lanes.push_back(lane);
	}

	return static_cast<int>(lanes.size());
}

// The trade lanes of the rings in space (each ring is taken once: the rings
// of a lane found from one ring are cleared in the scanned list), the lane of
// each ring and the rings an attack can start at; the number of lanes.
int SystemInfo::load_trade_lanes()
{
	lanes.clear();

	unsigned int found[128];
	unsigned int count;

	pub::System::ScanObjects(system_id, found, 128, Vector(0.0f, 0.0f, 0.0f), -1.0f, OBJ_TRADELANE_RING, count);
	for (unsigned int i = 0; i < count; i++)
	{
		if (found[i] == 0)
		{
			continue;
		}

		TradeLaneRings rings;
		Vector position;
		Matrix orientation;

		pub::SpaceObj::GetLocation(found[i], position, orientation);
		rings.push_back(TradeLaneRing(found[i], position, Transform(orientation)));

		unsigned int next;
		unsigned int prev;

		// Forwards to the last ring.
		pub::SpaceObj::GetTradelaneNextAndPrev(found[i], next, prev);
		while (next != 0)
		{
			Vector next_position;
			Matrix next_orientation;

			pub::SpaceObj::GetLocation(next, next_position, next_orientation);
			rings.push_back(TradeLaneRing(next, next_position, Transform(next_orientation)));

			unsigned int j;
			for (j = i; j < count; j++)
			{
				if (found[j] == next)
				{
					found[j] = 0;
					break;
				}
			}
			if (j == count)
			{
				for (int k = static_cast<int>(i) - 1; k >= 0; k--)
				{
					if (found[k] == next)
					{
						found[k] = 0;
					}
				}
			}

			unsigned int ring = next;
			pub::SpaceObj::GetTradelaneNextAndPrev(ring, next, prev);
		}

		// Backwards to the first ring.
		pub::SpaceObj::GetTradelaneNextAndPrev(found[i], next, prev);
		while (prev != 0)
		{
			Vector prev_position;
			Matrix prev_orientation;

			pub::SpaceObj::GetLocation(prev, prev_position, prev_orientation);
			rings.insert(rings.begin(), TradeLaneRing(prev, prev_position, Transform(prev_orientation)));

			for (int k = static_cast<int>(i) - 1; k >= 0; k--)
			{
				if (found[k] == prev)
				{
					found[k] = 0;
				}
			}
			for (unsigned int j = i; j < count; j++)
			{
				if (found[j] == prev)
				{
					found[j] = 0;
					break;
				}
			}

			unsigned int ring = prev;
			pub::SpaceObj::GetTradelaneNextAndPrev(ring, next, prev);
		}

		TradeLane lane;
		lane.rings = rings;
		lane.start = rings.front().position;
		lane.orientation = rings.front().transform;
		lane.end = rings.back().position;
		lanes.push_back(lane);
	}

	for (TradeLane& lane : lanes)
	{
		// As shipped: reset per lane, not per ring (GetAffiliation may leave
		// the ring before's in it).
		unsigned int affiliation = static_cast<unsigned int>(-1);
		float chance = 0.0f;

		for (unsigned int i = 0; i < lane.rings.size(); i++)
		{
			TradeLaneRing ring = lane.rings[i];
			lane_index[ring.ring] = &lane;

			int rep = -1;
			pub::SpaceObj::GetSolarRep(ring.ring, rep);
			pub::Reputation::GetAffiliation(rep, affiliation);

			TradeLaneTarget target;
			target.ring = static_cast<int>(i);
			find_attack_zones(ring.ring, ring.position, affiliation, target);

			float weight = 0.0f;
			for (const std::pair<SystemZone*, float>& zone : target.zones)
			{
				if (zone.second > weight)
				{
					weight = zone.second;
				}
			}
			if (weight > chance)
			{
				chance = weight;
			}

			if (!target.zones.empty())
			{
				lane.targets.push_back(std::pair<TradeLaneTarget, float>(target, weight));
			}
		}

		lane.attack_chance = chance;
	}

	return static_cast<int>(lanes.size());
}

// The zones around a ring an attack can come from: the zones and fields at
// the ring that have a path and a population partly hostile to the ring's
// affiliation, weighted by their attack weight (the ring id is not used).
void SystemInfo::find_attack_zones(const unsigned int& ring, const Vector& position, const unsigned int& affiliation,
	TradeLaneTarget& target)
{
	std::vector<SystemZone*> zones_at;
	std::vector<SystemZone*> fields;
	std::vector<SystemZone*> others;
	bool empty;

	GetZonesAt(this, Transform(position), zones_at, fields, others, empty);

	for (const std::vector<SystemZone*>* list : { &zones_at, &fields })
	{
		for (SystemZone* zone : *list)
		{
			if (zone->path == nullptr)
			{
				continue;
			}

			float hostile;
			float hostile_to;
			GetHostileShares(*zone->get_population(), affiliation, hostile, hostile_to);
			if (hostile_to > 0.0f)
			{
				float weight = zone->get_attack_weight();
				if (weight > 0.0f)
				{
					target.zones.push_back(std::pair<SystemZone*, float>(zone, weight));
				}
			}
		}
	}
}

int SystemInfo::get_lane_direction(const unsigned int& from, const unsigned int& to)
{
	TradeLane* lane = from && to ? find_lane(from) : nullptr;
	if (lane == nullptr)
	{
		return 0;
	}

	std::vector<TradeLaneRing>::iterator first = lane->find_ring(from);
	std::vector<TradeLaneRing>::iterator second = lane->find_ring(to);
	return first != lane->rings.end() && second == first + 1 ? 1 : -1;
}

bool SystemInfo::get_trade_lane(const unsigned int& ring, std::vector<TradeLaneRing>& rings)
{
	std::map<unsigned int, TradeLane*>::iterator it = lane_index.find(ring);
	if (it == lane_index.end())
	{
		return false;
	}

	rings = it->second->rings;
	return true;
}

bool SystemInfo::find_trade_lane(const unsigned int& ring, TradeLane*& lane)
{
	std::map<unsigned int, TradeLane*>::iterator it = lane_index.find(ring);
	if (it == lane_index.end())
	{
		lane = nullptr;
		return false;
	}

	lane = it->second;
	return true;
}

// The trade lanes whose line passes within 'radius' of 'pos' (-1: all of
// them).
void SystemInfo::find_lanes(const Vector& pos, float radius, VectorSet<const SystemLane*>& found)
{
	found.clear();

	float radius_squared = radius * radius;
	for (const TradeLane& lane : lanes)
	{
		Vector nearest;
		if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, nearest) < radius_squared)
		{
			found.insert(&lane);
		}
	}
}

void SystemInfo::find_lane_rings(const Vector& pos, float radius, TradeLaneRingsList& found)
{
	found.clear();

	float radius_squared = radius * radius;
	for (const TradeLane& lane : lanes)
	{
		Vector nearest;
		if (radius == -1.0f || GetSegmentDistance(pos, lane.start, lane.end, nearest) < radius_squared)
		{
			found.insert(lane.rings);
		}
	}
}

// The distance from 'position' to the nearest ship flying the lane of 'ring'
// in 'direction', negative if the ship is behind the position (seen along the
// lane); false if no ship flies it (or the ring is not known).
bool SystemInfo::get_nearest_lane_ship(const int& direction, const unsigned int& ring, const Vector& position,
	float& distance)
{
	TradeLane* lane = find_lane(ring);
	if (lane == nullptr)
	{
		return false;
	}

	std::vector<unsigned int>& lane_ships = direction == 1 ? lane->forward : lane->backward;
	if (lane_ships.empty())
	{
		return false;
	}

	float nearest = -1.0f;
	Vector nearest_position;
	for (unsigned int ship : lane_ships)
	{
		Vector ship_position;
		Matrix orientation;
		pub::SpaceObj::GetLocation(ship, ship_position, orientation);

		float squared = (position - ship_position).magnitude_squared();
		if (nearest == -1.0f || squared < nearest)
		{
			nearest = squared;
			nearest_position = ship_position;
		}
	}

	nearest = sqrtf(nearest);
	distance = nearest;

	// The lane runs along the first ring's k axis.
	float along = dot_product(position - nearest_position, lane->orientation.get_k());
	if (direction == 1 ? along < 0.0f : along > 0.0f)
	{
		distance = -nearest;
	}
	return true;
}

float SystemInfo::get_lane_idle_time(const int& direction, const unsigned int& ring)
{
	TradeLane* lane = find_lane(ring);
	if (lane == nullptr)
	{
		return -1.0f;
	}

	float time = direction == 1 ? lane->forward_time : lane->backward_time;
	if (time != -1.0f)
	{
		return static_cast<float>(GetGameTime() - time);
	}
	return -1.0f;
}

void SystemInfo::enter_trade_lane(const unsigned int& ring, const int& direction, const unsigned int& ship)
{
	TradeLane* lane = find_lane(ring);
	if (lane == nullptr)
	{
		return;
	}

	if (direction == 1)
	{
		lane->forward.push_back(ship);
	}
	else
	{
		lane->backward.push_back(ship);
	}
}

// The ship is taken out of the lane of 'ring' (every lane if 'ring' is 0) and
// that direction's time is set. As shipped: once the ship was found in a
// lane, the later lanes are only searched in their forward direction.
void SystemInfo::leave_trade_lane(const unsigned int& ship, const unsigned int& ring)
{
	std::vector<TradeLane>::iterator lane;
	std::vector<TradeLane>::iterator last;
	if (ring)
	{
		TradeLane* ring_lane = find_lane(ring);
		if (ring_lane == nullptr)
		{
			return;
		}

		lane = lanes.begin() + (ring_lane - lanes.data());
		last = lane + 1;
	}
	else
	{
		lane = lanes.begin();
		last = lanes.end();
	}

	bool removed = false;
	for (; lane != last; ++lane)
	{
		std::vector<unsigned int>::iterator it = std::find(lane->forward.begin(), lane->forward.end(), ship);
		if (it != lane->forward.end())
		{
			lane->forward.erase(it);
			lane->forward_time = static_cast<float>(GetGameTime());
			removed = true;
			continue;
		}

		if (!removed)
		{
			it = std::find(lane->backward.begin(), lane->backward.end(), ship);
			if (it != lane->backward.end())
			{
				lane->backward.erase(it);
				lane->backward_time = static_cast<float>(GetGameTime());
				removed = true;
			}
		}
	}
}

// The trade lane attack on a player's ship that enters 'lane' at the ring
// 'index' in 'direction'. At most once in 180 seconds per lane, by the lane's
// attack chance, while all its rings are intact: a target ring ahead of the
// ship (not the next one) with no player near is picked by weight, a zone
// around it, an encounter of the zone with factions hostile to the ring's
// affiliation and one of those factions; a trade lane encounter (TLParams) of
// that faction is spawned at the ring.
void SystemInfo::attack_trade_lane(PlayerShip* ship, const int& direction, int index, TradeLane*& lane)
{
	if (FindPlayerByShip(ship->get_id())->get_flags() & 8)
	{
		return;
	}

	if (!(GetGameTime() - lane->attack_time > 180.0 || lane->attack_time == 0.0f))
	{
		return;
	}

	lane->attack_time = static_cast<float>(GetGameTime());
	if (!RandomChance(lane->attack_chance))
	{
		return;
	}

	for (const TradeLaneRing& ring : lane->rings)
	{
		float health;
		pub::SpaceObj::GetRelativeHealth(ring.ring, health);
		if (health == 0.0f)
		{
			return;
		}
	}

	// A ring ahead of the ship, not the next one, with no player near.
	weighted_vector<TradeLaneTarget> targets(lane->targets);
	const std::pair<TradeLaneTarget, float>* target = nullptr;
	while (!targets.empty() && target == nullptr)
	{
		const weighted_vector<TradeLaneTarget>::iterator pick = targets.Pick();
		if ((direction == 1 && pick->first.ring > index + 1) || (direction == -1 && pick->first.ring < index - 1))
		{
			float nearest;
			if (!is_near_player(lane->rings[pick->first.ring].position, LANE_ATTACK_PLAYER_RANGE, nearest))
			{
				target = &*pick;
				continue;
			}
		}
		targets.erase(pick);
	}

	if (target == nullptr)
	{
		return;
	}

	SystemZone* zone = target->first.zones.Pick()->first;
	weighted_vector<Encounter>& zone_encounters = zone->population.encounters;

	unsigned int start_ring = lane->rings[target->first.ring].ring;
	int rep;
	unsigned int affiliation;
	pub::SpaceObj::GetSolarRep(start_ring, rep);
	pub::Reputation::GetAffiliation(rep, affiliation);

	// The encounters of the zone that have a hostile faction.
	std::vector<unsigned int> encounters;
	encounters.reserve(zone_encounters.size());
	for (unsigned int i = 0; i < zone_encounters.size(); i++)
	{
		weighted_vector<unsigned int> factions;
		GetHostileFactions(zone_encounters[i].first.factions, affiliation, factions);
		if (!factions.empty())
		{
			encounters.push_back(i);
		}
	}

	if (encounters.empty())
	{
		return;
	}

	int count = static_cast<int>(encounters.size());
	Encounter& encounter = zone_encounters[encounters[rand() * count / 0x8000]].first;
	EncounterFormation& formation = encounter.formations.front();
	weighted_vector<unsigned int> hostile;
	GetHostileFactions(formation.factions, affiliation, hostile);

	COMPTR<RandomEncounterParams> params;
	CreateEncounterParams(3, params);

	TLParams* lane_params = static_cast<TLParams*>(params.ptr);
	lane_params->target_lane = start_ring;
	params->target_ship = start_ring;
	params->target = start_ring;
	lane_params->direction = direction;
	lane_params->zone = zone;
	params->faction = hostile.Pick()->first;
	params->system = this;

	// 1400 along the lane, on the side the ships come from.
	RandomEncounterParams::Spawn offset(0.0f, 0.0f, static_cast<float>(1400 * direction));
	params->spawns.push_back(std::pair<RandomEncounterParams::Spawn, float>(offset, 80.0f));
	params->encounters = 1;
	params->client = g_space_pop_controller;

	for (int n = 0; n < params->encounters; n++)
	{
		RandomEncounterParams::ShipGroup group;

		if (!formation.formation_by_class.IsEmpty())
		{
			FindFactionProps(formation.faction)->get_formation(formation.formation_by_class.id, group.name.id);
		}
		else
		{
			group.name.id = formation.formation.id;
		}

		group.formation = FindFormation(group.name.id);
		group.min_ships = 0;
		group.max_ships = 0;
		for (const FormationShip& ships : formation.ships)
		{
			group.min_ships += ships.lowest;
			group.max_ships += ships.highest;
			group.choices.push_back(std::pair<VectorSet<unsigned int>, float>(ships.classes, 1.0f));
		}

		params->groups.push_back(std::pair<RandomEncounterParams::ShipGroup, float>(group, 1.0f));
	}

	params->spawn(false);
}
