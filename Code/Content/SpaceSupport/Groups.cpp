#include <math.h>

#include <algorithm>

#include <Common/StateGraph.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * Groups.cpp
 *
 * The groups of the directive NPCs (NPC ships and the players' ships): a
 * group is a serial number (NextSerialNumber) every member keeps as its
 * leader id, each member has a position in the group's formation (0: the
 * leader). The AI flies a member in formation behind the member in position
 * 0. A new leader takes over the wing of a leader that was destroyed; ships
 * join a group on request (in multiplayer the players' ships with their own
 * group); the ships in view of a position.
 */

namespace
{
	// The order of a group: by the position in the formation.
	bool FormationIndexLess(const NpcDirectives* a, const NpcDirectives* b)
	{
		return static_cast<int>(a->formation_position) < static_cast<int>(b->formation_position);
	}

	// Whether a position of a formation is a player's. (The shipped code
	// reads past the positions when a group has more ships than its
	// formation has places; the port takes those as NPC positions.)
	bool IsPlayerPosition(const Formation* formation, int index)
	{
		return index < static_cast<int>(formation->positions.size()) && formation->is_player_position(index);
	}

	// Whether a member of the group has the position.
	bool IsPositionTaken(const std::vector<NpcDirectives*>& members, int index)
	{
		for (NpcDirectives* member : members)
		{
			if (member->get_formation_position() == index)
			{
				return true;
			}
		}
		return false;
	}

	// The ship of a group member leaves its leader.
	void LeaveGroup(NpcDirectives* npc)
	{
		LeaveLeader(npc->get_system()->find_ship(npc->get_id()));
	}

	// Whether 'position' is within 'range' of the view's position and inside
	// its view cone ('angle' degrees wide around its -z axis).
	bool IsInViewCone(const Vector& position, const Transform& view, const float& range, const float& angle)
	{
		const Vector offset = position - view.translation;

		if (offset.fast_magnitude() > range)
		{
			return false;
		}

		const Vector forward = -view.get_k();
		const float cosine = dot_product(forward, offset) / (forward.fast_magnitude() * offset.fast_magnitude());

		return cosine >= cos(static_cast<double>(angle * 0.5f * MUL_DEG_TO_RAD));
	}
}

// The ship of the class LARGE_SHIPS first, then the highest rank.
NpcShip* SpaceSupport::pick_leader(std::list<NpcDirectives*>& wing)
{
	const unsigned int large_ships = CreateID("LARGE_SHIPS");
	std::list<NpcDirectives*>::iterator best_it = wing.end();
	NpcShip* best = nullptr;

	for (std::list<NpcDirectives*>::iterator it = wing.begin(); it != wing.end(); ++it)
	{
		if (!(*it)->is_npc_ship())
		{
			continue;
		}

		NpcShip* ship = static_cast<NpcShip*>(*it);

		if (best != nullptr)
		{
			const bool large = ship->is_class_member(large_ships);
			const bool best_large = best->is_class_member(large_ships);

			if (large != best_large ? !large : best->get_rank() >= ship->get_rank())
			{
				continue;
			}
		}
		best = ship;
		best_it = it;
	}

	wing.erase(best_it);
	wing.push_front(best);
	return best;
}

// The NPC ships of the wing follow the new leader in a new group in the
// leader's formation, the players' ships too; it takes over the leader's
// directives and behaviour (CONTENT_MSG_NEW_LEADER tells the content). False:
// the wing has only players' ships; they leave it.
bool SpaceSupport::replace_leader(SystemInfo* system, NpcShip* leader)
{
	if (leader == nullptr || IsFollower(leader))
	{
		return false;
	}

	VectorSet<NpcDirectives*> followers;
	NpcList npcs;
	NpcList players;

	CollectFollowers(followers, leader->get_leader_id());
	for (NpcDirectives* follower : followers)
	{
		if (IsFollower(follower))
		{
			if (FindPlayerByShip(follower->get_id()) == nullptr)
			{
				npcs.push_back(follower);
			}
			else
			{
				players.push_back(follower);
			}
		}
	}

	if (npcs.empty())
	{
		for (NpcDirectives* player : players)
		{
			LeaveGroup(player);
		}
		return false;
	}

	npcs.insert(npcs.end(), players.begin(), players.end());

	NpcShip* new_leader = pick_leader(npcs);

	FormShips(npcs, reinterpret_cast<const Formation*>(leader->formation), false);
	new_leader->copy_directives(*leader);
	new_leader->set_behavior(leader->behavior, true, false);

	NpcShip* ships[2] = { new_leader, leader };

	SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NEW_LEADER, ships);
	return true;
}

void CollectFollowers(std::vector<NpcDirectives*>& followers, int leader)
{
	if (leader == -1)
	{
		return;
	}

	std::map<unsigned int, SystemInfo>& systems = GetSystemInfos();

	for (std::map<unsigned int, SystemInfo>::iterator system = systems.begin(); system != systems.end(); ++system)
	{
		for (NpcShip* ship : system->second.ships)
		{
			if (ship->leader == leader)
			{
				followers.push_back(ship);
			}
		}
	}
	for (std::map<unsigned int, MPlayer*>::iterator player = g_players.begin(); player != g_players.end(); ++player)
	{
		NpcDirectives* ship = player->second->ship;

		if (ship != nullptr && ship->leader == leader)
		{
			followers.push_back(ship);
		}
	}

	std::sort(followers.begin(), followers.end(), FormationIndexLess);
}

void CollectWing(std::vector<NpcDirectives*>& wing, int leader)
{
	if (leader == -1)
	{
		return;
	}

	std::map<unsigned int, SystemInfo>& systems = GetSystemInfos();

	for (std::map<unsigned int, SystemInfo>::iterator system = systems.begin(); system != systems.end(); ++system)
	{
		for (NpcShip* ship : system->second.ships)
		{
			if (ship->leader == leader)
			{
				wing.push_back(ship);
			}
		}
	}

	std::sort(wing.begin(), wing.end(), FormationIndexLess);
}

// 'ship' joins the group of 'leader' (a new group if the leader has none) in
// the first free position of the group's formation that suits it (a player
// position for a player's ship). In multiplayer, when a player is involved,
// the formation is "multiplayer_freighter" and the ship brings its own group.
// Returns 0, or -1 (already in the group), -3 / -4 (no such ship), -5 (no
// free position), -8 (no formation, the group's first member is not its
// leader, the players are not in one group), -9 (the leader docks with a
// gate locked for the player, or with a station or docking ring).
int JoinFormation(const unsigned int& ship_id, const unsigned int& leader_id, SystemInfo* system)
{
	NpcDirectives* leader = system->find_ship(leader_id);

	if (leader == nullptr)
	{
		return -4;
	}

	NpcDirectives* ship = system->find_ship(ship_id);

	if (ship == nullptr)
	{
		return -3;
	}

	const int ship_group = ship->leader;
	int group = leader->leader;
	NpcDirectives* ship_lead = ship->get_leader();
	NpcDirectives* leader_lead = leader->get_leader();
	MPlayer* player = FindPlayerByShip(ship_id);
	MPlayer* leader_player = FindPlayerByShip(leader_id);
	const bool multiplayer = !pub::SinglePlayer() && (player != nullptr || leader_player != nullptr);
	Formation* mp_formation = FindFormation(CreateID("multiplayer_freighter"));
	Formation* formation = FindFormation(CreateID("freighter_basic"));

	if (mp_formation == nullptr || formation == nullptr)
	{
		return -8;
	}

	if (!multiplayer)
	{
		if (group == -1)
		{
			group = NextSerialNumber();
			leader->set_leader(group, 0, reinterpret_cast<uintptr_t>(formation));
			UpdateFormation(leader);
		}
		if (ship_group == group)
		{
			return -1;
		}

		std::vector<NpcDirectives*> members;

		CollectFollowers(members, group);

		NpcDirectives* first = members[0];

		if (IsFollower(first))
		{
			return -8;
		}

		unsigned int target = 0;
		unsigned int dock_index;

		FindDockReservation(first->get_id(), target, dock_index, nullptr);
		if (!IsNullID(target))
		{
			unsigned int type;

			pub::SpaceObj::GetType(target, type);
			if (player != nullptr &&
				(IsGateLocked(player->get_client(), target) || (type & (OBJ_STATION | OBJ_DOCKING_RING)) != 0))
			{
				return -9;
			}
		}

		const Formation* group_formation = reinterpret_cast<const Formation*>(first->formation);
		const int count = static_cast<int>(group_formation->positions.size());

		for (int i = 0; i < count; i++)
		{
			if (!IsPositionTaken(members, i) && group_formation->is_player_position(i) == (player != nullptr))
			{
				ship->set_leader(first->get_leader_id(), i, reinterpret_cast<uintptr_t>(group_formation));
				return 0;
			}
		}
		return -5;
	}

	if (player != nullptr && leader_player != nullptr && !player->is_group_member(leader_player->get_client()))
	{
		return -8;
	}
	if (ship_lead != nullptr && ship_lead == leader_lead)
	{
		return -1;
	}

	if (group == -1)
	{
		group = NextSerialNumber();
		leader->set_leader(group, 0, reinterpret_cast<uintptr_t>(mp_formation));
		UpdateFormation(leader);
	}

	// A group's leader brings his group: its members leave it first.
	std::vector<NpcDirectives*> joining;

	if (ship_lead == ship && ship_group != -1)
	{
		CollectFollowers(joining, ship_group);
		for (NpcDirectives* member : joining)
		{
			LeaveGroup(member);
		}
	}
	else
	{
		joining.push_back(ship);
	}

	// Each ship that joins takes the first position free.
	std::vector<NpcDirectives*> members;

	CollectFollowers(members, group);

	const int count = static_cast<int>(mp_formation->positions.size());

	for (NpcDirectives* member : joining)
	{
		int i = 0;

		while (i < count && IsPositionTaken(members, i))
		{
			i++;
		}
		if (i == count)
		{
			return -5;
		}

		member->set_leader(group, i, reinterpret_cast<uintptr_t>(mp_formation));
		UpdateFormation(member);
		members.push_back(member);
	}
	return 0;
}

// The ships take the NPC positions of the formation in order, as one new
// group, and their places relative to 'spawn'. As shipped, a ship whose turn
// comes at a player position is left out of the group and gets no place of
// the formation. (The shipped code then uses an unset place; the port gives
// it the place of the ship before it, the spawn for the first.)
void FormUpShips(std::list<NpcShipInfo>& ships, const Formation* formation, const Transform& spawn)
{
	const int leader = static_cast<int>(NextSerialNumber());
	int index = 0;

	for (NpcShipInfo& ship : ships)
	{
		if (!IsPlayerPosition(formation, index))
		{
			ship.formation_position = index;
			ship.formation = reinterpret_cast<uintptr_t>(formation);
			ship.leader = leader;
		}
		index++;
	}

	Vector position(0.0f, 0.0f, 0.0f);
	Matrix orientation;

	orientation.set_identity();
	for (NpcShipInfo& ship : ships)
	{
		formation->get_placement(ship.formation_position, position, orientation);
		ship.position = spawn * position;
		ship.orientation = spawn.get_orientation() * orientation;
	}
}

void AddGroupPlayers(NpcDirectives* npc, std::list<NpcDirectives*>& ships)
{
	std::vector<NpcDirectives*> group;

	CollectFollowers(group, npc->leader);
	for (NpcDirectives* member : group)
	{
		if (member->get_id() == npc->get_id())
		{
			continue;
		}

		MPlayer* player = FindPlayerByShip(member->get_id());

		if (player != nullptr && player->ship != nullptr)
		{
			ships.push_back(player->ship);
		}
		BreakFormation(member);
	}
}

void FormShips(std::list<NpcDirectives*>& ships, const Formation* formation, bool join)
{
	if (ships.empty())
	{
		return;
	}

	NpcDirectives* first = ships.front();

	if (first->leader != -1 && first->is_npc_ship())
	{
		AddGroupPlayers(first, ships);
	}

	const int leader = static_cast<int>(NextSerialNumber());
	const int count = static_cast<int>(formation->positions.size());
	int index = 0;

	// The NPCs first, in the NPC positions; with 'join' an NPC that leads a
	// group brings its group's players.
	for (NpcDirectives* ship : ships)
	{
		if (FindPlayerByShip(ship->get_id()) == nullptr && !IsPlayerPosition(formation, index))
		{
			if (join && ship->formation_position == 0)
			{
				AddGroupPlayers(ship, ships);
			}
			ship->set_leader(leader, index, reinterpret_cast<uintptr_t>(formation));
			index++;
			UpdateFormation(ship);
		}
	}

	// Then the players, each in the next player position.
	for (NpcDirectives* ship : ships)
	{
		if (FindPlayerByShip(ship->get_id()) == nullptr)
		{
			continue;
		}
		while (index < count && !formation->is_player_position(index))
		{
			index++;
		}
		if (index < count)
		{
			ship->set_leader(leader, index, reinterpret_cast<uintptr_t>(formation));
			UpdateFormation(ship);
		}
	}
}

// The leader breaks the group up: every member's dock behind it is given up
// and it leaves the formation.
void BreakFormation(NpcDirectives* npc)
{
	const int leader = npc->leader;

	if (FindGroupLeader(leader) == npc)
	{
		std::vector<NpcDirectives*> group;

		CollectFollowers(group, leader);
		for (NpcDirectives* member : group)
		{
			LeaveGroup(member);
			UpdateFormation(member);
		}
	}
	else if (leader != -1)
	{
		npc->set_leader(-1, -1, 0);
		UpdateFormation(npc);
	}
}

// Tells the AI where the NPC flies: in formation behind its group's leader
// (at the formation's offset of its position, with the escort state graph),
// or on its own.
void UpdateFormation(NpcDirectives* npc)
{
	const Formation* formation = reinterpret_cast<const Formation*>(npc->formation);
	const int leader = npc->leader;
	Vector offset(0.0f, 0.0f, 0.0f);

	if (formation != nullptr)
	{
		offset = formation->get_position(npc->get_formation_position());
	}

	pub::AI::SetPersonalityParams params;

	if (IsFollower(npc))
	{
		NpcDirectives* lead = FindGroupLeader(leader);

		if (lead != nullptr)
		{
			params.stateGraph = pub::StateGraph::get_state_graph(pub::AI::get_state_graph_id(npc->get_id()),
				static_cast<pub::StateGraph::Type>(1));
			pub::AI::SubmitState(npc->get_id(), &params);
			pub::AI::update_formation_state(npc->get_id(), lead->get_id(), offset);
		}
	}
	else
	{
		params.stateGraph = pub::StateGraph::get_state_graph(pub::AI::get_state_graph_id(npc->get_id()),
			static_cast<pub::StateGraph::Type>(0));
		pub::AI::SubmitState(npc->get_id(), &params);
		pub::AI::update_formation_state(npc->get_id(), leader == -1 ? 0 : npc->get_id(), offset);
	}
}

// The member in position 0, or a member that has left its position: the NPC
// ships of every system, then the players' ships.
NpcDirectives* FindGroupLeader(int leader)
{
	std::map<unsigned int, SystemInfo>& systems = GetSystemInfos();

	for (std::map<unsigned int, SystemInfo>::iterator system = systems.begin(); system != systems.end(); ++system)
	{
		for (NpcShip* ship : system->second.ships)
		{
			if (ship->get_leader_id() == leader && !IsFollower(ship))
			{
				return ship;
			}
		}
	}

	for (std::map<unsigned int, MPlayer*>::iterator player = g_players.begin(); player != g_players.end(); ++player)
	{
		if (player->second->has_ship())
		{
			NpcDirectives* ship = player->second->get_ship();

			if (ship->get_leader_id() == leader && !IsFollower(ship))
			{
				return ship;
			}
		}
	}
	return nullptr;
}

void RelocateShip(const unsigned int& ship, const unsigned int& system, const Vector& position, const Matrix& orientation)
{
	pub::SpaceObj::Relocate(ship, system, position, orientation);
	if (system == 0)
	{
		CancelDock(ship, 0, false);
	}
	UpdateDockReservations();
}

bool IsInView(const Vector& position, const Transform& view, const float& range, const float& angle)
{
	return IsInViewCone(position, view, range, angle);
}

// The NPC ships of the system near the view (within 'near_range') or in its
// view (within 'range' and 35 degrees of its -z axis); with 'member' only
// those of the ship class.
int CountShipsInView(SystemInfo* system, const Transform& view, const float& near_range, const float& range,
	const unsigned int* member)
{
	const float near_squared = near_range * near_range;
	int count = 0;

	for (NpcShip* ship : system->ships)
	{
		if (ship->unknown5A8)
		{
			continue;
		}

		const Vector position = ship->get_position();

		if (((view.translation - position).magnitude_squared() <= near_squared ||
				(range > 0.0f && IsInViewCone(position, view, range, 70.0f))) &&
			(member == nullptr || ship->is_member(*member)))
		{
			count++;
		}
	}
	return count;
}
