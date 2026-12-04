#include "DockDenial/DockDenial.h"
#include "PlayerClasses.h"

/*
 * Gates.cpp
 *
 * The jump gates locked for players (the mission scripts' Act_LockDock /
 * Act_UnlockDock, the save game's locked gates) and for the NPCs.
 */

VectorSet<unsigned int> DockState::npc_locked_gates;
std::vector<LockedGate> DockState::locked_gates;

namespace
{
	// The entry of a gate in the locked gates (end() if it has none).
	std::vector<LockedGate>::iterator FindLockedGate(unsigned int gate)
	{
		std::vector<LockedGate>::iterator it = DockState::locked_gates.begin();
		while (it != DockState::locked_gates.end() && it->gate != gate)
		{
			++it;
		}
		return it;
	}
}

bool IsGateLocked(const unsigned int& player, const unsigned int& gate)
{
	std::vector<LockedGate>::iterator it = FindLockedGate(gate);
	return it != DockState::locked_gates.end() && it->is_locked(player);
}

bool IsDockLocked(unsigned int ship, unsigned int object)
{
	if (ship == 0)
	{
		return false;
	}

	MPlayer* player = FindPlayerByShip(ship);
	if (player != nullptr)
	{
		return IsGateLocked(player->client, object);
	}

	unsigned int system = 0;
	pub::SpaceObj::GetSystem(object, system);
	if (!IsNullID(system))
	{
		SystemInfo* info = GetSystemInfo(system);
		if (info != nullptr)
		{
			NpcDirectives* npc = info->find_ship(ship);
			if (npc == nullptr || npc->is_space_pop())
			{
				return IsDockDenied(object);
			}
		}
	}
	return false;
}

void StopLockedFollowers(const unsigned int& ship, const unsigned int& object)
{
	if (IsNullID(ship))
	{
		return;
	}

	unsigned int system = 0;
	pub::SpaceObj::GetSystem(ship, system);
	SystemInfo* info = GetSystemInfo(system);
	if (info == nullptr)
	{
		return;
	}

	NpcDirectives* npc = info->find_ship(ship);
	if (npc == nullptr || npc->leader == -1)
	{
		return;
	}

	std::vector<NpcDirectives*> followers;
	CollectFollowers(followers, npc->leader);
	for (NpcDirectives* follower : followers)
	{
		MPlayer* player = FindPlayerByShip(follower->get_id());
		if (player != nullptr)
		{
			std::vector<LockedGate>::iterator gate = FindLockedGate(object);
			if (gate != DockState::locked_gates.end() && gate->is_locked(player->client))
			{
				BreakFormation(follower);
			}
		}
	}
}

void LockGateForNpcs(const unsigned int& gate)
{
	DockState::npc_locked_gates.insert(gate);
}

void UnlockGateForNpcs(const unsigned int& gate)
{
	DockState::npc_locked_gates.remove(gate);
}

bool IsDockDenied(const unsigned int& object)
{
	return DockState::npc_locked_gates.contains(object);
}

void GetLockedGates(const unsigned int& client, VectorSet<unsigned int>& gates)
{
	for (const LockedGate& locked : DockState::locked_gates)
	{
		if (locked.clients.contains(client) || locked.clients.contains(ALL_OBJECTS))
		{
			gates.insert(locked.gate);
		}
	}
}

void LockGate(const unsigned int& client, const unsigned int& gate)
{
	std::vector<LockedGate>::iterator it = FindLockedGate(gate);
	if (it != DockState::locked_gates.end())
	{
		it->clients.insert(client);
	}
	else
	{
		VectorSet<unsigned int> clients;
		clients.insert(client);
		DockState::locked_gates.push_back(LockedGate(gate, clients));
	}
}

// The gate (0: every gate) is unlocked for the client (ALL_OBJECTS: for
// everybody - the gate's entry goes). In single player a gate locked for
// everybody is unlocked as well.
void UnlockGate(const unsigned int& client, const unsigned int& gate)
{
	if (client == ALL_OBJECTS)
	{
		std::vector<LockedGate>::iterator it = FindLockedGate(gate);
		if (it != DockState::locked_gates.end())
		{
			DockState::locked_gates.erase(it);
		}
	}
	else if (gate == 0)
	{
		std::vector<LockedGate>::iterator it = DockState::locked_gates.begin();
		while (it != DockState::locked_gates.end())
		{
			it->clients.remove(client);
			if (pub::SinglePlayer())
			{
				it->clients.remove(ALL_OBJECTS);
			}
			if (it->clients.empty())
			{
				it = DockState::locked_gates.erase(it);
			}
			else
			{
				++it;
			}
		}
	}
	else
	{
		std::vector<LockedGate>::iterator it = FindLockedGate(gate);
		if (it != DockState::locked_gates.end())
		{
			it->clients.remove(client);
			if (pub::SinglePlayer())
			{
				it->clients.remove(ALL_OBJECTS);
			}
			if (it->clients.empty())
			{
				DockState::locked_gates.erase(it);
			}
		}
	}
}
