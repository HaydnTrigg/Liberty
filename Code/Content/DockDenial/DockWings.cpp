#include "ContentClasses.h"
#include "DockDenial/DockDenial.h"
#include "PlayerClasses.h"

/*
 * DockWings.cpp
 *
 * What a wing does when its leader docks: the NPC ships take the leader's
 * directives and behaviour, the players' ships stop following (or are told
 * to dock behind it); at a gate the wing docks with it at once. And the
 * ships' lights, which go off when a ship leaves the dock queue.
 */

void DockFollowers(const unsigned int& system, const unsigned int& ship, bool wait, bool players)
{
	SystemInfo* info = GetSystemInfo(system);
	NpcDirectives* leader = info->find_ship(ship);
	if (leader == nullptr || IsFollower(leader))
	{
		return;
	}

	std::vector<NpcDirectives*> wing;
	CollectFollowers(wing, leader->leader);
	if (wing.size() <= 1)
	{
		return;
	}

	// The wing without its leader: the NPC ships and the players' ships.
	std::vector<NpcShip*> npcs;
	std::vector<NpcDirectives*> ships;
	for (std::vector<NpcDirectives*>::iterator it = wing.begin() + 1; it != wing.end(); ++it)
	{
		NpcShip* npc = info->find_npc_ship((*it)->get_id());
		if (npc != nullptr)
		{
			npcs.push_back(npc);
		}
		else
		{
			MPlayer* player = FindPlayerByShip((*it)->get_id());
			if (player != nullptr && player->get_ship() != nullptr)
			{
				ships.push_back(player->get_ship());
			}
		}
	}

	for (NpcShip* npc : npcs)
	{
		BreakFormation(npc);
		npc->copy_directives(*leader);

		MetaBehavior* behavior = leader->is_npc_ship() ? static_cast<NpcShip*>(leader)->get_behavior() : nullptr;
		if (behavior != nullptr)
		{
			npc->set_behavior(behavior->clone(), true, false);
			npc->get_behavior()->Release();
		}
	}

	if (!players && !wait)
	{
		return;
	}

	for (NpcDirectives* player_ship : ships)
	{
		BreakFormation(player_ship);
	}

	if (!wait)
	{
		return;
	}

	// The players' ships dock where their reservations are: with the
	// leader's dock directive, or a new one.
	for (NpcDirectives* player_ship : ships)
	{
		DirectiveList directives = leader->get_directives();
		unsigned int target;
		unsigned int index;
		if (!directives.empty())
		{
			NpcDirective* first = directives.front();
			if (first->get_type() == NPC_DIRECTIVE_DOCK)
			{
				pub::AI::DirectiveDockOp dock = static_cast<NpcDockDirective*>(first)->op;
				if (FindDockReservation(player_ship->get_id(), dock.target, index, nullptr))
				{
					dock.useIndex = true;
					dock.index = static_cast<int>(index);
				}
				pub::AI::SubmitDirective(player_ship->get_id(), &dock);
			}
		}
		else if (FindDockReservation(player_ship->get_id(), target, index, nullptr))
		{
			pub::AI::DirectiveDockOp dock;
			dock.target = target;
			dock.fireWeapons = 1;
			dock.useIndex = true;
			dock.index = static_cast<int>(index);
			pub::AI::SubmitDirective(player_ship->get_id(), &dock);
		}
	}
}

void DockFollowersAtOnce(const unsigned int& system, const unsigned int& ship, const unsigned int& target,
	const int& index)
{
	NpcDirectives* npc = GetSystemInfo(system)->find_ship(ship);
	if (npc == nullptr)
	{
		return;
	}

	std::vector<NpcDirectives*> wing;
	CollectFollowers(wing, npc->leader);
	if (wing.empty())
	{
		return;
	}

	for (std::vector<NpcDirectives*>::iterator it = wing.begin() + 1; it != wing.end(); ++it)
	{
		DockReservation reservation;
		reservation.system = system;
		reservation.unknown20 = false;
		reservation.ship = (*it)->get_id();
		reservation.index = index;
		reservation.target = target;
		reservation.at_point = false;
		SpaceSupport::dock_requests.push_back(reservation);

		pub::SpaceObj::Dock((*it)->get_id(), target, index, PROCEED_DOCK);
	}
}

bool HasPlayerInGroup(SystemInfo* system, unsigned int ship)
{
	if (FindPlayerByShip(ship) != nullptr)
	{
		return true;
	}

	NpcDirectives* npc = system->find_ship(ship);
	if (npc == nullptr)
	{
		return false;
	}

	std::vector<NpcDirectives*> wing;
	CollectFollowers(wing, npc->leader);
	for (NpcDirectives* member : wing)
	{
		if (FindPlayerByShip(member->get_id()) != nullptr)
		{
			return true;
		}
	}
	return false;
}

// 'group': the lights of the ship's wing (the ship itself if it has none).
void SetShipLights(unsigned int ship, bool on, bool group, SystemInfo* system)
{
	pub::SpaceObj::EQInfo info;
	info.type = 3;
	info.activate = on;

	if (!group)
	{
		pub::SpaceObj::ActivateEquipment(ship, &info);
		return;
	}

	NpcDirectives* npc = system->find_ship(ship);
	if (npc == nullptr)
	{
		return;
	}

	std::vector<NpcDirectives*> wing;
	CollectFollowers(wing, npc->leader);
	if (wing.empty())
	{
		wing.push_back(npc);
	}
	for (NpcDirectives* member : wing)
	{
		pub::SpaceObj::ActivateEquipment(member->get_id(), &info);
	}
}

// A wing member follows its leader through the gate the leader docks with.
void FollowLeaderDock(NpcDirectives* ship)
{
	if (!IsFollower(ship))
	{
		return;
	}

	NpcDirectives* npc = FindGroupLeader(ship->leader);
	if (npc == nullptr)
	{
		return;
	}

	const unsigned int leader = npc->get_id();
	unsigned int target;
	unsigned int index;
	unsigned int type;
	if (FindDockReservation(leader, target, index, &type) && (type == TERMINAL_JUMP || type == TERMINAL_AIRLOCK))
	{
		SpaceSupport::dock_requests.push_back(DockReservation(ship, target, static_cast<int>(index)));
		pub::SpaceObj::Dock(ship->get_id(), target, static_cast<int>(index), PROCEED_DOCK);
	}
}

// A wing member no longer follows its leader through a gate.
void CancelLeaderDock(NpcDirectives* ship, int leader)
{
	NpcDirectives* npc = FindGroupLeader(leader);
	if (npc == nullptr)
	{
		return;
	}

	const unsigned int id = npc->get_id();
	for (const DockReservation& reservation : SpaceSupport::dock_requests)
	{
		if (reservation.ship == id)
		{
			pub::SpaceObj::TerminalInfo terminal;
			pub::SpaceObj::GetTerminalInfo(reservation.target, reservation.index, terminal);
			if (terminal.type == TERMINAL_JUMP || terminal.type == TERMINAL_AIRLOCK)
			{
				CancelDock(ship->get_id(), reservation.target, false);
			}
			return;
		}
	}
}
