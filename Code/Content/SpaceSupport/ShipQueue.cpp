#include "Directives.h"
#include "GcsClasses.h"
#include "SpaceSupport/SpaceSupport.h"

/*
 * ShipQueue.cpp
 *
 * The NPC ships waiting to be created at an object: a base they launch from
 * (when a docking point is free) or a jump gate / hole they come through.
 * A ship that launches is placed on its docking point, reserves it until it
 * is clear and is hailed by the station; the guided ships whose behaviour
 * hears SpaceSupport's messages.
 */

std::map<unsigned int, std::list<NpcShipInfo>> NpcShipQueue::ships;

namespace
{
	// The place and orientation of a ship launched from a docking point:
	// turned round (but at a moor), with its "HpMount" hardpoint on the
	// docking point. From a planet's docking ring it comes 10 - 20 km above
	// the ring.
	void PlaceLaunchedShip(NpcShipInfo* info, const unsigned int& type, int dock_type, const Vector& position,
		const Matrix& orientation)
	{
		if ((type & OBJ_DOCKING_RING) != 0)
		{
			const float height = static_cast<float>(rand() * (1.0f / 32768.0f) * 10000.0);

			info->position = position + Vector(0.0f, height + 10000.0f, 0.0f);
			return;
		}

		info->orientation = orientation;
		if (dock_type != 3 && dock_type != 4 && dock_type != 5)
		{
			const Matrix turn = Quaternion(info->orientation.get_j(), PI);

			info->orientation = turn * info->orientation;
		}

		Vector mount;
		Matrix mount_orientation;

		pub::FindHardpoint("HpMount", info->ship_arch, mount, mount_orientation);
		mount = info->orientation * mount + position;

		Vector delta = position - mount;

		delta = info->orientation.get_transpose() * delta;
		info->position = info->orientation * delta + position;
	}

	// A delayed or launch directive at the front of a ship's directives.
	template <class T> COMPTR<T> AddFirstDirective(NpcShipInfo& info, int type)
	{
		COMPTR<T> directive;

		CreateDirective(type, directive);
		info.directives.add_front(directive);
		return directive;
	}
}

std::list<DockReservation>::iterator FindDockEntry(std::list<DockReservation>& list, unsigned int ship)
{
	for (std::list<DockReservation>::iterator it = list.begin(); it != list.end(); ++it)
	{
		if (it->ship == ship)
		{
			return it;
		}
	}
	return list.end();
}

// What can be created at 'queue' now is created ('ship': the last one with a
// despawn time); whether ships are still waiting there.
int QueueNpcShip(const NpcShipInfo& info, unsigned int queue, NpcShip** ship)
{
	NpcShipQueue::ships[queue].push_back(info);

	NpcShip* created = CreateQueuedShips();

	if (ship != nullptr)
	{
		*ship = created;
	}
	return !NpcShipQueue::ships[queue].empty();
}

// A queue whose object is gone, or whose base is closed for now, is dropped
// whole. As shipped, the ship behind a created one waits a round: the search
// goes on behind it (from the front of the queue when the created ship was
// the last).
NpcShip* CreateQueuedShips()
{
	NpcShip* result = nullptr;
	std::map<unsigned int, std::list<NpcShipInfo>>::iterator queue = NpcShipQueue::ships.begin();

	while (queue != NpcShipQueue::ships.end())
	{
		const unsigned int object = queue->first;
		std::list<NpcShipInfo>& waiting = queue->second;
		std::list<NpcShipInfo>::iterator it = waiting.begin();

		while (it != waiting.end())
		{
			unsigned int type;

			if (pub::SpaceObj::GetType(object, type) != 0)
			{
				waiting.clear();
				break;
			}

			NpcShipInfo& info = *it;
			int index = info.dock_index;
			pub::SpaceObj::TerminalInfo terminal;
			Vector dock_position;
			Matrix dock_orientation;

			if ((type & OBJ_GATES) != 0)
			{
				// Through a gate: the wing's members come a moment later.
				if (info.formation_position == 0 || info.leader == -1)
				{
					AddFirstDirective<NpcDelayDirective>(info, 1)->set_delay(2.0f);
				}
			}
			else if ((type & DOCK_OBJECT_TYPES) != 0)
			{
				if ((type & OBJ_DOCKING_RING) != 0)
				{
					index = 1;
				}

				const int rep = info.rep->get_rep();
				const int dock = CheckDock(info.members, rep, 0, nullptr, object, index);

				if (dock == 0 || dock == 2)
				{
					// The ship may not launch there.
					it = waiting.erase(it);
					continue;
				}
				if (dock == 5 || (dock == 3 && info.despawn_time >= 0.0f))
				{
					waiting.clear();
					break;
				}
				if (dock == 3)
				{
					++it;
					continue;
				}

				// As shipped, any other answer than 4 launches the ship from an
				// unknown docking point.
				if (dock == 4)
				{
					pub::SpaceObj::GetTerminalInfo(object, index, terminal);
					pub::SpaceObj::GetHardpoint(object, terminal.hardpoint, &dock_position, &dock_orientation);
				}
				PlaceLaunchedShip(&info, type, terminal.type, dock_position, dock_orientation);

				const bool moor = terminal.type != 2 && terminal.type != 3 && terminal.type != 4 && terminal.type != 5;

				if (info.despawn_time != -1.0f || moor)
				{
					AddFirstDirective<NpcLaunchDirective>(info, 21)->set_target(object, index, terminal.type);
				}
			}

			info.dock_index = index;
			info.spawn_object = object;

			NpcShip* ship = new NpcShip(&info);

			if (info.despawn_time >= 0.0f)
			{
				result = ship;
			}
			info.system->add_ship(ship);

			ObjDistance* created = ship;

			SendContentMessage(ALL_OBJECTS, CONTENT_MSG_NPC_CREATED, &created);
			if ((type & OBJ_GATES) != 0)
			{
				pub::SpaceObj::JumpIn(ship->get_id(), object);
			}
			else if ((type & DOCK_OBJECT_TYPES) != 0)
			{
				DockReservation reservation;

				reservation.system = info.system->get_id();
				reservation.target = object;
				reservation.index = index;
				reservation.ship = ship->id;
				reservation.at_point = true;
				SpaceSupport::dock_requests.push_back(reservation);
				if ((type & LAUNCH_HAIL_TYPES) != 0)
				{
					static_cast<GcsPhantomHandler*>(GetGcsHandler(0))->add(ship->get_id(), ANY_PHANTOM, LAUNCH_HAIL_DELAY);
				}

				GcsLaunchEvent event(info.system);

				pub::SpaceObj::GetTerminalInfo(reservation.target, reservation.index, terminal);
				event.dock_type = terminal.type;
				event.sender = reservation.target;
				event.receiver = ship->id;
				event.number = reservation.index;
				GcsManager::instance.handle(&event);

				// A station launches the ship itself.
				if ((type & OBJ_STATION) == 0)
				{
					pub::SpaceObj::Launch(ship->get_id(), object, 0);
				}
			}

			// (The shipped code steps on from the end of the list, which
			// takes it to the front.)
			it = waiting.erase(it);
			it = it != waiting.end() ? std::next(it) : waiting.begin();
		}

		if (waiting.empty())
		{
			queue = NpcShipQueue::ships.erase(queue);
		}
		else
		{
			++queue;
		}
	}
	return result;
}

void AddGuidedShip(NpcShip* ship)
{
	SpaceSupport::behavior_ships.push_back(ship);
}

// The entry stays (null) until SpaceSupport's message loop drops it.
void RemoveGuidedShip(NpcShip* ship)
{
	for (std::list<NpcShip*>::iterator it = SpaceSupport::behavior_ships.begin();
		it != SpaceSupport::behavior_ships.end(); ++it)
	{
		if (*it == ship)
		{
			*it = nullptr;
			return;
		}
	}
}
