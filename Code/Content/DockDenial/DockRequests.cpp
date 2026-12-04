#include <Common/ObjectType.h>

#include "ContentClasses.h"
#include "DockDenial/DockDenial.h"
#include "GcsClasses.h"
#include "PlayerClasses.h"

/*
 * DockRequests.cpp
 *
 * The dock requests of the ships (SpaceSupport::request_dock): a ship that
 * may dock gets a docking point reserved, a ship that has to wait joins the
 * queue (the players first) and is asked again when a reservation goes. A
 * reservation goes when the ship docked, gave up or did not come within 90
 * s. The docking bays open and close with the reservations.
 */

std::vector<DockActivation> DockState::activations;
std::vector<DockActivation> DockState::pending_activations;

DockReservation::DockReservation() : system(0), ship(0), target(0), index(-1), at_point(false), time(GetGameTime()),
	unknown20(false)
{
}

// Plays the docking bays' animations that changed and tells the content
// objects about the bays that opened.
void UpdateDockActivations()
{
	std::vector<unsigned int> opened;
	for (const DockActivation& pending : DockState::pending_activations)
	{
		std::vector<DockActivation>::iterator current = DockState::activations.begin();
		while (current != DockState::activations.end() &&
			(current->object != pending.object || current->index != pending.index))
		{
			++current;
		}

		if (current != DockState::activations.end())
		{
			if (current->active != pending.active &&
				pub::SpaceObj::Activate(pending.object, pending.active, pending.index) == 0)
			{
				current->active = pending.active;
				if (pending.active)
				{
					opened.push_back(pending.object);
				}
			}
		}
		else if (pub::SpaceObj::Activate(pending.object, pending.active, pending.index) == 0)
		{
			DockState::activations.push_back(pending);
			if (pending.active)
			{
				opened.push_back(pending.object);
			}
		}
	}
	DockState::pending_activations.clear();

	for (unsigned int object : opened)
	{
		SendContentMessage(ALL_OBJECTS, CONTENT_MSG_JUMPGATE_ACTIVATED, &object);
	}
}

void SetDockActivation(unsigned int object, int index, bool active)
{
	for (DockActivation& pending : DockState::pending_activations)
	{
		if (pending.object == object && pending.index == index)
		{
			if (!pending.active)
			{
				pending.active = active;
			}
			return;
		}
	}

	DockActivation activation;
	activation.object = object;
	activation.index = index;
	activation.active = active;
	DockState::pending_activations.push_back(activation);
}

// A ship that is where it docks opens the bay; a reservation marked by
// CONTROLLER_MSG_DOCKED is given up when the ship is not there, the bay of
// any other is closed. A reservation older than 90 s of a ship that has not
// come: the ship is gone - the dock is cancelled -, or it leads a wing (or
// flies alone) - it is told to dock again.
void UpdateDockReservations()
{
	// What the NPCs whose reservation ran out do.
	struct NpcDockOrder
	{
		NpcDirectives* npc;						// null: the ship is gone, its dock is cancelled
		unsigned int ship;
		unsigned int target;
		int index;
		bool dock;								// the NPC is told to dock again
	};

	std::vector<NpcDockOrder> orders;
	std::list<DockReservation>::iterator it = SpaceSupport::dock_requests.begin();
	while (it != SpaceSupport::dock_requests.end())
	{
		if (!it->unknown20 && !it->at_point && GetTimeDifference(GetGameTime(), it->time) > 90.0)
		{
			NpcDirectives* npc = GetSystemInfo(it->system)->find_ship(it->ship);
			if (npc == nullptr)
			{
				orders.push_back(NpcDockOrder{nullptr, it->ship, it->target, it->index, false});
			}
			else if (!IsFollower(npc))
			{
				orders.push_back(NpcDockOrder{npc, it->ship, it->target, it->index, true});
			}
			++it;
		}
		else if (IsInDockRange(it->system, it->ship, it->target, it->index))
		{
			SetDockActivation(it->target, it->index, true);
			++it;
		}
		else if (it->at_point)
		{
			ReleaseDockReservation(it);
		}
		else
		{
			SetDockActivation(it->target, it->index, false);
			++it;
		}
	}

	for (const NpcDockOrder& order : orders)
	{
		if (order.npc != nullptr)
		{
			pub::AI::DirectiveCancelOp cancel;
			pub::AI::SubmitDirective(order.npc->get_id(), &cancel);
			if (order.dock)
			{
				pub::AI::DirectiveDockOp dock;
				dock.target = order.target;
				pub::AI::SubmitDirective(order.npc->get_id(), &dock);
			}
		}
		else
		{
			CancelDock(order.ship, order.target, false);
		}
	}
}

int RequestDock(unsigned int system, const unsigned int& ship, const unsigned int& target, int& index, bool flag)
{
	SystemInfo* info = GetSystemInfo(system);
	NpcDirectives* npc = info != nullptr ? info->find_ship(ship) : nullptr;
	if (npc == nullptr)
	{
		return DOCK;
	}

	const Vector position = npc->get_position();
	const int rep = npc->rep->get_rep();
	VectorSet<unsigned int> classes = GetClassSet(npc);
	const int result = CheckDock(classes, rep, ship, &position, target, index);
	if (result == PROCEED_DOCK)
	{
		SpaceSupport::dock_requests.push_back(DockReservation(system, npc->id, target, index, flag));
	}
	return result;
}

// A ship asks to dock. The comm manager is told the answer; the ship is told
// to dock (and its wing with it), to wait (it joins the queue, the players
// first), or why not.
int SpaceSupport::request_dock(DockRequestMessage* request)
{
	unsigned int type;
	pub::SpaceObj::GetType(request->target, type);

	// A docking ring's first docking point.
	int index = (type & OBJ_DOCKING_RING) != 0 ? 0 : -1;
	const int result = RequestDock(request->system, request->ship, request->target, index, request->unknown0C);
	SystemInfo* system = GetSystemInfo(request->system);

	if (result != DOCK)
	{
		GcsDockEvent event(system);
		if (index != -1)
		{
			pub::SpaceObj::TerminalInfo terminal;
			pub::SpaceObj::GetTerminalInfo(request->target, index, terminal);
			event.dock_type = terminal.type;
		}
		else
		{
			VectorSet<unsigned int> classes = GetClassSet(system->find_ship(request->ship));
			event.dock_type = GetDockType(request->target, classes);
		}
		event.sender = request->target;
		event.receiver = request->ship;
		event.number = index;
		event.response = result;
		GcsManager::instance.handle(&event);
	}

	switch (result)
	{
	case PROCEED_DOCK:
	{
		unsigned int target_type;
		pub::SpaceObj::GetType(request->target, target_type);
		pub::SpaceObj::Dock(request->ship, request->target, index, PROCEED_DOCK);
		if ((target_type & OBJ_GATES) == 0)
		{
			// At a docking ring or a station the players' ships of the wing
			// stop following.
			const bool players = (target_type & (OBJ_DOCKING_RING | OBJ_STATION)) != 0;
			DockFollowers(request->system, request->ship, false, players);
		}
		else
		{
			DockFollowersAtOnce(request->system, request->ship, request->target, index);
		}
		break;
	}

	case DOCK_IN_USE:
	{
		DockReservation waiting;
		waiting.system = request->system;
		waiting.target = request->target;
		waiting.unknown20 = false;
		waiting.index = index;
		waiting.ship = request->ship;
		waiting.at_point = false;

		// The players' ships, their wings and the NPCs of creation types 0 and
		// 1 wait behind the players; the other NPCs at the end.
		bool behind_players = true;
		if (FindPlayerByShip(waiting.ship) == nullptr && !HasPlayerInGroup(system, waiting.ship))
		{
			NpcShip* npc = system->find_npc_ship(waiting.ship);
			behind_players = npc != nullptr && (npc->creation_type == 0 || npc->creation_type == 1);
		}

		std::list<DockReservation>::iterator it = SpaceSupport::dock_queue.end();
		if (behind_players)
		{
			it = SpaceSupport::dock_queue.begin();
			while (it != SpaceSupport::dock_queue.end() && FindPlayerByShip(it->ship) != nullptr)
			{
				++it;
			}
		}
		SpaceSupport::dock_queue.insert(it, waiting);

		index = -1;
		pub::SpaceObj::Dock(request->ship, request->target, -1, DOCK_IN_USE);
		break;
	}

	case DOCK_DENIED:
	case ACCESS_DENIED:
	case DOCK_HOSTILE:
	case DOCK:
		pub::SpaceObj::Dock(request->ship, request->target, index, static_cast<DOCK_HOST_RESPONSE>(result));
		break;
	}

	return result;
}

// The ship no longer docks: it leaves the queue (its lights go off), its
// reservations go (it is told so) - 'group': those of its wing as well.
void CancelDock(unsigned int ship, unsigned int target, bool group)
{
	SystemInfo* system = nullptr;

	std::list<DockReservation>::iterator it = FindDockEntry(SpaceSupport::dock_queue, ship);
	while (it != SpaceSupport::dock_queue.end())
	{
		if (it->ship == ship)
		{
			if (system == nullptr)
			{
				system = GetSystemInfo(it->system);
			}
			SetShipLights(it->ship, false, true, system);
			it = SpaceSupport::dock_queue.erase(it);
		}
		else
		{
			++it;
		}
	}

	std::list<DockReservation>::iterator reservation = FindDockEntry(SpaceSupport::dock_requests, ship);
	if (reservation != SpaceSupport::dock_requests.end())
	{
		pub::SpaceObj::Dock(ship, reservation->target, -1, DOCK);
		while (reservation != SpaceSupport::dock_requests.end())
		{
			if (reservation->ship == ship)
			{
				if (system == nullptr)
				{
					system = GetSystemInfo(reservation->system);
				}
				ReleaseDockReservation(reservation);
			}
			else
			{
				++reservation;
			}
		}
	}

	NpcDirectives* npc = system != nullptr && group ? system->find_ship(ship) : nullptr;
	if (npc != nullptr)
	{
		std::vector<NpcDirectives*> wing;
		CollectFollowers(wing, npc->leader);
		for (NpcDirectives* member : wing)
		{
			const unsigned int id = member->get_id();
			if (id != ship)
			{
				CancelDock(id, target, false);
			}
		}
	}
}

// The reservation goes (the bay closes unless ships are queued for creation
// there; 'it' moves on), and the ships waiting are asked again: those that
// may dock now do (and leave the queue), those turned away leave it.
void ReleaseDockReservation(std::list<DockReservation>::iterator& it)
{
	if (NpcShipQueue::ships[it->target].empty())
	{
		SetDockActivation(it->target, it->index, false);
	}
	it = SpaceSupport::dock_requests.erase(it);

	std::list<DockReservation>::iterator waiting = SpaceSupport::dock_queue.begin();
	while (waiting != SpaceSupport::dock_queue.end())
	{
		int index = -1;
		int result = DOCK;
		unsigned int type;
		if (pub::SpaceObj::GetType(waiting->target, type) == 0)
		{
			// As shipped: at a docking ring the docking point asked for is 1
			// if the waiting entry was marked by CONTROLLER_MSG_DOCKED, else 0.
			if (type & OBJ_DOCKING_RING)
			{
				index = waiting->at_point ? 1 : 0;
			}
			result = RequestDock(waiting->system, waiting->ship, waiting->target, index, waiting->unknown20);
		}

		switch (result)
		{
		case PROCEED_DOCK:
		{
			SystemInfo* system = GetSystemInfo(waiting->system);
			GcsDockEvent event(system);
			if (index != -1)
			{
				pub::SpaceObj::TerminalInfo terminal;
				pub::SpaceObj::GetTerminalInfo(waiting->target, index, terminal);
				event.dock_type = terminal.type;
			}
			else
			{
				VectorSet<unsigned int> classes = GetClassSet(system->find_ship(waiting->ship));
				event.dock_type = GetDockType(waiting->target, classes);
			}
			event.sender = waiting->target;
			event.receiver = waiting->ship;
			event.number = index;
			event.response = PROCEED_DOCK;
			event.cleared = true;
			GcsManager::instance.handle(&event);

			unsigned int target_type;
			pub::SpaceObj::GetType(waiting->target, target_type);
			pub::SpaceObj::Dock(waiting->ship, waiting->target, index, PROCEED_DOCK);
			if ((target_type & OBJ_GATES) == 0)
			{
				DockFollowers(waiting->system, waiting->ship, false, true);
			}
			else
			{
				DockFollowersAtOnce(waiting->system, waiting->ship, waiting->target, index);
			}
			waiting = SpaceSupport::dock_queue.erase(waiting);
			break;
		}

		case DOCK_HOSTILE:
		case ACCESS_DENIED:
		case DOCK_DENIED:
		case DOCK:
			pub::SpaceObj::Dock(waiting->ship, waiting->target, -1, static_cast<DOCK_HOST_RESPONSE>(result));
			waiting = SpaceSupport::dock_queue.erase(waiting);
			break;

		case DOCK_IN_USE:
			++waiting;
			break;
		}
	}
}

bool FindDockReservation(const unsigned int& ship, unsigned int& target, unsigned int& index, unsigned int* terminal)
{
	for (const DockReservation& reservation : SpaceSupport::dock_requests)
	{
		if (reservation.ship == ship)
		{
			index = reservation.index;
			target = reservation.target;
			if (terminal != nullptr)
			{
				pub::SpaceObj::TerminalInfo info;
				pub::SpaceObj::GetTerminalInfo(reservation.target, index, info);
				*terminal = info.type;
			}
			return true;
		}
	}
	return false;
}
