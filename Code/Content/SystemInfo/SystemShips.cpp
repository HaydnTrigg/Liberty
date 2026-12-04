#include <float.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>

#include <Common/ObjectType.h>

#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * SystemShips.cpp
 *
 * The objects of a system: the dock targets and targets the NPCs pick, the
 * comms of its NPC objects, the players in it, the NPC ships it creates,
 * finds and despawns, and the solars it spawned.
 */

namespace
{
	// The despawn time of a ship whose timer does not run.
	const float NO_DESPAWN_TIME = -1.0f;

	// How near a player has to be for a spawned solar to stay.
	const float SOLAR_DESPAWN_RANGE = 10000.0f;

	// Whether an object passes the dock target filters: not denied, dockable
	// for the classes and the reputation and - unless it is a gate - docked at
	// a base of the faction ('rep', or 'affiliation' without one).
	bool IsDockTarget(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
		const unsigned int& object, unsigned int& object_type)
	{
		if (IsDockDenied(object))
		{
			return false;
		}

		pub::SpaceObj::GetType(object, object_type);
		if (!CanDockWith(classes, rep, affiliation, 0, object))
		{
			return false;
		}

		if (!(object_type & OBJ_GATES))
		{
			unsigned int faction = rep != -1 ? rep : affiliation;
			if (!IsDockedAtFactionBase(faction, object))
			{
				return false;
			}
		}
		return true;
	}

	// The despawn rate of a ship whose nearest player is sqrt(nearest) away: 1
	// at 2500, one more per 100 beyond, 15 at most (and when the distance is
	// not known).
	float GetDespawnRate(float nearest)
	{
		if (nearest > 6250000.0f)
		{
			float rate = static_cast<float>((sqrt(nearest) - 2500.0) * 0.01 + 1.0);
			return rate > 15.0f ? 15.0f : rate;
		}
		return 15.0f;
	}

	// A ship's despawn timer back to its despawn time (it is never lowered).
	void ResetDespawnTimer(NpcShip* ship)
	{
		if (ship->despawn_timer < ship->despawn_time)
		{
			ship->set_despawn_timer(ship->despawn_time);
		}
	}

	// Counts a running despawn timer down by 'rate': true when it runs out (it
	// stays at 0 then).
	bool CountDownDespawnTimer(NpcShip* ship, float rate)
	{
		if (ship->despawn_timer < 0.0f)
		{
			return false;
		}

		ship->set_despawn_timer(ship->despawn_timer - rate);
		if (ship->despawn_timer < 0.0f)
		{
			ship->set_despawn_timer(0.0f);
			return true;
		}
		return false;
	}
}

// ---- Dock targets and targets -----------------------------------------------

// As shipped: an object that is no gate is tested for being a gate a second
// time after the faction test, so a docked object counts only if it has a
// docking target.
int SystemInfo::collect_dock_targets(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
	const unsigned int& exclude, const Vector& position, float radius, const unsigned int& type,
	std::vector<unsigned int>& targets)
{
	unsigned int found[32];
	unsigned int count;

	pub::System::ScanObjects(system_id, found, 32, position, radius, type, count);
	for (unsigned int i = 0; i < count; i++)
	{
		if (found[i] == exclude || IsDockDenied(found[i]))
		{
			continue;
		}

		unsigned int object_type;
		pub::SpaceObj::GetType(found[i], object_type);
		if (!CanDockWith(classes, rep, affiliation, 0, found[i]))
		{
			continue;
		}

		if (!(object_type & OBJ_GATES))
		{
			unsigned int faction = rep != -1 ? rep : affiliation;
			if (!IsDockedAtFactionBase(faction, found[i]))
			{
				continue;
			}

			unsigned int dock;
			pub::SpaceObj::GetDockingTarget(found[i], dock);
			if (dock)
			{
				targets.push_back(found[i]);
			}
			continue;
		}

		targets.push_back(found[i]);
	}

	return static_cast<int>(targets.size());
}

unsigned int SystemInfo::pick_dock_target(VectorSet<unsigned int>& classes, const int& rep,
	const unsigned int& affiliation, const unsigned int& exclude, const Vector& position, float radius,
	const unsigned int& type)
{
	std::vector<unsigned int> targets;
	collect_dock_targets(classes, rep, affiliation, exclude, position, radius, type, targets);

	int count = static_cast<int>(targets.size());
	if (count == 0)
	{
		return 0;
	}
	return targets[rand() * count / 0x8000];
}

unsigned int SystemInfo::pick_target(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
	const unsigned int& exclude, NpcTargetTable& table, int min, int max, float min_distance, const unsigned int& type)
{
	VectorSet<PatrolPathObject> entries;
	table.collect(entries, min, max, type);

	std::vector<unsigned int> targets;
	targets.reserve(entries.size());
	for (const PatrolPathObject& entry : entries)
	{
		unsigned int object = entry.object;
		if (object == exclude)
		{
			continue;
		}

		float distance = 0.0f;
		if (exclude)
		{
			Vector from;
			Vector to;
			Matrix orientation;
			pub::SpaceObj::GetLocation(exclude, from, orientation);
			pub::SpaceObj::GetLocation(object, to, orientation);
			distance = (to - from).magnitude_squared();
		}

		// An unordered distance is skipped as well.
		if (!(distance >= min_distance))
		{
			continue;
		}

		unsigned int object_type;
		if (IsDockTarget(classes, rep, affiliation, object, object_type))
		{
			targets.push_back(object);
		}
	}

	if (targets.empty())
	{
		return 0;
	}

	int count = static_cast<int>(targets.size());
	return targets[rand() * count / 0x8000];
}

// ---- Comms --------------------------------------------------------------------

int SystemInfo::send_comm(unsigned int sender, unsigned int receiver, unsigned int line, unsigned int voice,
	unsigned int name, const Costume* costume, float delay)
{
	return SendNpcComm(this, sender, receiver, &line, 1, voice, name, costume, 0, delay, true);
}

// Cancels the comm 'comm' of every NPC object of the system.
void SystemInfo::cancel_comm(unsigned int sender, unsigned int, unsigned int comm)
{
	for (NpcShip* ship : ships)
	{
		ship->cancel_comm(sender, comm, true);
	}

	for (NpcPersonality& object : objects)
	{
		object.cancel_comm(sender, comm, true);
	}

	for (MPlayer* player : players)
	{
		if (player->ship)
		{
			player->ship->cancel_comm(sender, comm, true);
		}
	}
}

// ---- Players --------------------------------------------------------------------

void SystemInfo::add_player(MPlayer* player)
{
	players.insert(player);
}

// Destroys the NPC ships and the spawned solars once no player of the system
// flies a ship.
void SystemInfo::despawn_all()
{
	for (MPlayer* player : players)
	{
		if (player->ship != nullptr)
		{
			return;
		}
	}

	// A copy: a destroyed ship leaves the list.
	std::list<NpcShip*> ship_list(ships);
	for (NpcShip* ship : ship_list)
	{
		ship->destroy();
	}

	destroy_solars();
}

void SystemInfo::remove_player(MPlayer* player)
{
	players.remove(player);
	if (pub::SinglePlayer())
	{
		despawn_all();
	}
}

void SystemInfo::player_changed(MPlayer*)
{
	if (pub::SinglePlayer())
	{
		despawn_all();
	}
}

std::vector<MPlayer*>& SystemInfo::get_players()
{
	return players;
}

bool SystemInfo::is_near_player(const Vector& position, const float& radius, float& nearest)
{
	float radius_squared = radius * radius;
	bool near_player = false;

	nearest = -1.0f;
	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object == nullptr)
		{
			continue;
		}

		float distance = (position - object->get_position()).magnitude_squared();
		near_player = distance <= radius_squared;
		if (near_player)
		{
			nearest = -1.0f;
			break;
		}

		if (nearest == -1.0f || distance < nearest)
		{
			nearest = distance;
		}
	}

	return near_player;
}

void SystemInfo::get_players_near(const Vector& position, const float& radius, std::vector<MPlayer*>& nearby)
{
	nearby.clear();

	float radius_squared = radius * radius;
	for (MPlayer* player : players)
	{
		if (player->has_ship() && (position - player->get_ship()->get_position()).magnitude_squared() <= radius_squared)
		{
			nearby.push_back(player);
		}
	}
}

bool SystemInfo::is_seen_by_player(const Vector& position, const float& range, const float& angle)
{
	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object != nullptr && IsInView(position, object->get_transform(), range, angle))
		{
			return true;
		}
	}
	return false;
}

// A player in a trade lane whose next ring is within 'radius' of 'position'.
bool SystemInfo::is_near_player_lane_end(const Vector& position, const float& radius)
{
	float radius_squared = radius * radius;

	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object == nullptr || !object->in_trade_lane())
		{
			continue;
		}

		unsigned int first;
		unsigned int last;
		Vector ring;
		Matrix orientation;

		object->get_lane_rings(first, last);
		pub::SpaceObj::GetLocation(last, ring, orientation);
		if ((position - ring).magnitude_squared() <= radius_squared)
		{
			return true;
		}
	}
	return false;
}

// A player in a trade lane whose stretch between two rings passes within
// 'radius' of 'position'.
bool SystemInfo::is_near_player_lane(const Vector& position, const float& radius)
{
	float radius_squared = radius * radius;

	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object == nullptr || !object->in_trade_lane())
		{
			continue;
		}

		unsigned int first;
		unsigned int last;
		Vector start;
		Vector end;
		Vector nearest;
		Matrix orientation;

		object->get_lane_rings(first, last);
		pub::SpaceObj::GetLocation(first, start, orientation);
		pub::SpaceObj::GetLocation(last, end, orientation);
		if (GetSegmentDistance(position, start, end, nearest) <= radius_squared)
		{
			return true;
		}
	}
	return false;
}

bool SystemInfo::is_player_target(unsigned int ship)
{
	if (!pub::SinglePlayer())
	{
		return false;
	}

	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object != nullptr)
		{
			unsigned int target;
			pub::SpaceObj::GetTarget(object->get_id(), target);
			if (target == ship)
			{
				return true;
			}
		}
	}
	return false;
}

// ---- NPC ships ----------------------------------------------------------------

// Builds an NPC ship of the system from 'info' - or, with a queue object,
// hands it to that object's queue.
int SystemInfo::create_ship(const NpcShipInfo& info, unsigned int queue, NpcShip** ship)
{
	NpcShipInfo ship_info = info;
	ship_info.system = this;

	if (!IsNullID(queue))
	{
		return QueueNpcShip(ship_info, queue, ship);
	}

	NpcShip* created = new NpcShip(&ship_info);
	if (ship != nullptr)
	{
		*ship = created;
	}
	ships.push_back(created);

	ObjDistance* object = created;
	SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NPC_CREATED, &object);
	return 0;
}

// Stops at the first ship of the random population that could not be made
// and returns its code; 0 otherwise.
int SystemInfo::create_ships(const std::list<NpcShipInfo>& infos, unsigned int queue, std::list<NpcShip*>* created)
{
	for (const NpcShipInfo& info : infos)
	{
		NpcShip* ship;
		int code = create_ship(info, queue, &ship);
		if (code != 0 && info.controller == g_space_pop_controller)
		{
			return code;
		}

		if (created != nullptr && ship != nullptr)
		{
			created->push_back(ship);
		}
	}
	return 0;
}

void SystemInfo::jump_in(NpcShip* ship, unsigned int gate)
{
	add_ship(ship);
	pub::SpaceObj::JumpIn(ship->get_id(), gate);
}

NpcDirectives* SystemInfo::find_ship(unsigned int id)
{
	for (MPlayer* player : players)
	{
		NpcDirectives* object = player->ship;
		if (object != nullptr && object->id == id)
		{
			return object;
		}
	}
	return find_npc_ship(id);
}

NpcShip* SystemInfo::find_npc_ship(unsigned int id)
{
	for (NpcShip* ship : ships)
	{
		if (ship->id == id)
		{
			return ship;
		}
	}
	return nullptr;
}

NpcShip* SystemInfo::find_npc_ship(const TString<48>& nickname)
{
	for (NpcShip* ship : ships)
	{
		const char* name = ship->nickname;
		if (nickname == name)
		{
			return ship;
		}
	}
	return nullptr;
}

// As shipped: of several NPC objects with the id the last one is returned.
ObjDistance* SystemInfo::find_object(unsigned int id)
{
	ObjDistance* object = find_ship(id);
	if (object == nullptr)
	{
		for (NpcPersonality& npc : objects)
		{
			if (npc.id == id)
			{
				object = &npc;
			}
		}
	}
	return object;
}

unsigned int SystemInfo::find_object_id(const TString<48>& nickname, unsigned int mission)
{
	if (!nickname.len)
	{
		return 0;
	}

	if (!strcmp(nickname, PLAYER_NICKNAME))
	{
		MPlayer* player = FindPlayerByMission(mission);
		if (player == nullptr && pub::SinglePlayer() && !g_players.empty())
		{
			player = g_players.begin()->second;
		}
		return player != nullptr && player->ship != nullptr ? player->ship->id : 0;
	}

	NpcShip* ship = find_npc_ship(nickname);
	if (ship != nullptr)
	{
		return ship->get_id();
	}

	unsigned int id = pub::GetNicknameId(nickname);
	return IsSolar(id, this) ? id : 0;
}

void SystemInfo::set_ships_voices(bool clear)
{
	for (NpcShip* ship : ships)
	{
		ship->set_quiet(!clear);
	}
}

// 0 .. 15 by the distance of the nearest player; -1 while a player is near,
// sees the ship (single player) or flies a trade lane near it.
float SystemInfo::get_despawn_rate(NpcShip* ship)
{
	if (ship->in_trade_lane())
	{
		return -1.0f;
	}

	Vector position = ship->get_position();
	float nearest;
	if (is_near_player(position, 2500.0f, nearest))
	{
		return -1.0f;
	}
	if (pub::SinglePlayer() && is_seen_by_player(position, 4000.0f, 70.0f))
	{
		return -1.0f;
	}
	if (is_near_player_lane_end(position, 4000.0f) || is_near_player_lane(position, 2500.0f))
	{
		return -1.0f;
	}
	return GetDespawnRate(nearest);
}

// Counts down the despawn timers of the NPC ships and destroys the ships
// (with their followers) whose time is up and that no player targets. A
// follower's timer stays full: its leader decides for the group.
void SystemInfo::update_ships(float delta)
{
	if (ships.empty())
	{
		return;
	}

	std::list<NpcShip*> despawn;

	for (NpcShip* ship : ships)
	{
		if (IsFollower(ship))
		{
			ResetDespawnTimer(ship);
			continue;
		}
		if (ship->get_despawn_time() == NO_DESPAWN_TIME)
		{
			continue;
		}

		float rate = get_despawn_rate(ship) * delta;
		if (rate < 0.0f)
		{
			ResetDespawnTimer(ship);
			continue;
		}
		if (!CountDownDespawnTimer(ship, rate) || is_player_target(ship->id))
		{
			continue;
		}

		if (ship->leader == -1)
		{
			despawn.push_back(ship);
			continue;
		}

		// The group goes only when no member is a player's ship or targeted
		// by a player.
		std::vector<NpcDirectives*> group;
		CollectFollowers(group, ship->get_leader_id());

		bool seen = false;
		for (NpcDirectives* member : group)
		{
			if (FindPlayerByShip(member->get_id()) != nullptr || is_player_target(member->id))
			{
				seen = true;
				break;
			}
		}

		if (!seen)
		{
			for (NpcDirectives* member : group)
			{
				despawn.push_back(static_cast<NpcShip*>(member));
			}
		}
	}

	for (NpcShip* ship : despawn)
	{
		ship->destroy();
	}
}

void SystemInfo::remove_ship(unsigned int id, bool destroy)
{
	for (std::list<NpcShip*>::iterator it = ships.begin(); it != ships.end(); ++it)
	{
		if ((*it)->id == id)
		{
			if (destroy)
			{
				delete *it;
			}
			ships.erase(it);
			return;
		}
	}
}

void SystemInfo::add_ship(NpcShip* ship)
{
	ships.push_back(ship);
	ship->set_system(this);
}

// ---- Spawned solars -------------------------------------------------------------

void SystemInfo::add_solar(unsigned int solar)
{
	solars.push_back(solar);
}

// Forgets a spawned solar (its reputation is freed).
void SystemInfo::remove_solar(unsigned int solar)
{
	std::vector<unsigned int>::iterator it = std::find(solars.begin(), solars.end(), solar);
	if (it != solars.end())
	{
		solars.erase(it);

		int rep;
		if (pub::SpaceObj::GetRep(solar, rep) == 0)
		{
			pub::Reputation::Free(rep);
		}
	}

	it = std::find(far_solars.begin(), far_solars.end(), solar);
	if (it != far_solars.end())
	{
		far_solars.erase(it);
	}
}

void SystemInfo::set_far_solar(unsigned int solar, bool add)
{
	std::vector<unsigned int>::iterator it = std::find(far_solars.begin(), far_solars.end(), solar);
	if (add)
	{
		if (it == far_solars.end())
		{
			far_solars.push_back(solar);
		}
	}
	else if (it != far_solars.end())
	{
		far_solars.erase(it);
	}
}

std::vector<unsigned int>& SystemInfo::get_solars()
{
	return solars;
}

void SystemInfo::destroy_solars()
{
	// A copy: remove_solar changes the list.
	std::vector<unsigned int> solar_list(solars);
	for (unsigned int solar : solar_list)
	{
		pub::SpaceObj::Destroy(solar, VANISH);
		remove_solar(solar);
	}
}

// Destroys the spawned solars that no player is near.
void SystemInfo::despawn_far_solars(float)
{
	if (far_solars.empty())
	{
		return;
	}

	std::vector<unsigned int> distant;
	for (unsigned int solar : far_solars)
	{
		Vector position;
		Matrix orientation;
		float nearest;

		pub::SpaceObj::GetLocation(solar, position, orientation);
		if (!is_near_player(position, SOLAR_DESPAWN_RANGE, nearest))
		{
			distant.push_back(solar);
		}
	}

	for (unsigned int solar : distant)
	{
		pub::SpaceObj::Destroy(solar, VANISH);
		remove_solar(solar);
	}
}
