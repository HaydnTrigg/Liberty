#include <float.h>
#include <math.h>

#include <Common/ObjectType.h>

#include "ContentClasses.h"
#include "DockDenial/DockDenial.h"
#include "MissionBases.h"
#include "PlayerClasses.h"

/*
 * DockPoints.cpp
 *
 * Whether and where a ship may dock: the docking points of an object a ship
 * of its classes may use, the free ones, the checks of a dock request (locks,
 * hostility, a moving target) and whether a ship has arrived at its dock.
 */

namespace
{
	// Whether a ship of the classes may use a docking point of the kind.
	bool CanUseDockPoint(VectorSet<unsigned int>& classes, int type)
	{
		switch (type)
		{
		case TERMINAL_BERTH:
		case TERMINAL_UNNAMED_2:
		case TERMINAL_RING:
			return classes.contains(SHIPCLASS_CAN_USE_BERTHS);
		case TERMINAL_MOOR_SMALL:
			return classes.contains(SHIPCLASS_CAN_USE_SMALL_MOORS);
		case TERMINAL_MOOR_MEDIUM:
			return classes.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS);
		case TERMINAL_MOOR_LARGE:
			return classes.contains(SHIPCLASS_CAN_USE_LARGE_MOORS);
		case TERMINAL_JUMP:
		case TERMINAL_AIRLOCK:
			return true;
		default:
			return false;
		}
	}

	// Whether the object has a docking point a ship of the classes may use.
	bool HasDockPointFor(VectorSet<unsigned int>& classes, const unsigned int& object)
	{
		pub::SpaceObj::TerminalInfo terminal;
		for (int i = 0; pub::SpaceObj::GetTerminalInfo(object, i, terminal) == 0; i++)
		{
			if (CanUseDockPoint(classes, terminal.type))
			{
				return true;
			}
		}
		return false;
	}

	// Whether the docking point is reserved.
	bool IsDockPointReserved(const unsigned int& target, int index)
	{
		for (const DockReservation& reservation : SpaceSupport::dock_requests)
		{
			if (reservation.index == index && reservation.target == target)
			{
				return true;
			}
		}
		return false;
	}

	// The attitude of the object's owner towards the reputation 'rep' (1
	// without one).
	float GetObjectAttitude(const unsigned int& object, const int& rep)
	{
		float attitude = 1.0f;
		if (rep != -1)
		{
			int object_rep;
			pub::SpaceObj::GetRep(object, object_rep);
			pub::Reputation::GetAttitude(object_rep, rep, attitude);
		}
		return attitude;
	}

	// The reputation of the faction 'affiliation' with the faction of the
	// object's owner (1 without one).
	float GetObjectReputation(const unsigned int& object, const unsigned int& affiliation)
	{
		float reputation = 1.0f;
		if (affiliation != static_cast<unsigned int>(-1))
		{
			int object_rep;
			unsigned int faction;
			pub::SpaceObj::GetRep(object, object_rep);
			pub::Reputation::GetAffiliation(object_rep, faction);
			if (faction != static_cast<unsigned int>(-1))
			{
				pub::Reputation::GetReputation(faction, affiliation, reputation);
			}
		}
		return reputation;
	}
}

bool IsInDockRange(unsigned int system, const unsigned int& ship, const unsigned int& target, const int& index)
{
	pub::SpaceObj::TerminalInfo terminal;
	if (pub::SpaceObj::GetTerminalInfo(target, index, terminal) != 0)
	{
		return false;
	}

	Vector point;
	Matrix orientation;
	if (pub::SpaceObj::GetHardpoint(target, terminal.hardpoint, &point, &orientation) != 0)
	{
		return false;
	}

	if (GetSystemInfo(system)->find_ship(ship) == nullptr)
	{
		return false;
	}

	Vector position;
	Matrix ship_orientation;
	if (pub::SpaceObj::GetLocation(ship, position, ship_orientation) != 0)
	{
		return false;
	}

	switch (terminal.type)
	{
	case TERMINAL_BERTH:
	case TERMINAL_MOOR_SMALL:
	case TERMINAL_MOOR_MEDIUM:
	case TERMINAL_MOOR_LARGE:
		return (position - point).magnitude_squared() < 200.0f * 200.0f;

	case TERMINAL_JUMP:
		return (position - point).magnitude_squared() < 2500.0f * 2500.0f;

	case TERMINAL_AIRLOCK:
		return (position - point).magnitude_squared() < 500.0f * 500.0f;

	case TERMINAL_RING:
	{
		// Over the landing pad ...
		if (fabs(point.x - position.x) < 10.0 && fabs(point.z - position.z) < 10.0)
		{
			return true;
		}

		// ... on the approach line, 5000 m out from the pad ...
		Transform bay(orientation, point);
		const Vector far_end = bay.rotate_translate(Vector(0.0f, 0.0f, -5000.0f));
		if (fabs(5000.0f - ((position - far_end).fast_magnitude() + (position - point).fast_magnitude())) < 25.0)
		{
			return true;
		}

		// ... or near the docking ring.
		float radius;
		Vector center;
		pub::SpaceObj::GetRadius(target, radius, center);
		return (position - point).fast_magnitude() < radius * 1.85f;
	}

	default:
		return false;
	}
}

// A free docking point of 'target' a ship of the classes may use: 'index' if
// it is given, otherwise a random one - the nearest to 'position' if there is
// one. PROCEED_DOCK: found (in 'index'); DOCK_DENIED: none the ship may use;
// DOCK_IN_USE: all reserved; DOCK: no such docking point. 'index' is -1 for
// every answer but PROCEED_DOCK.
int PickDockPoint(VectorSet<unsigned int>& classes, const unsigned int& target, const Vector* position, int& index)
{
	bool found = false;							// the docking point(s) exist
	bool usable = false;							// ... and the ship may use one
	std::list<int> free;
	pub::SpaceObj::TerminalInfo terminal;

	if (index == -1)
	{
		for (int i = 0; pub::SpaceObj::GetTerminalInfo(target, i, terminal) == 0; i++)
		{
			found = true;
			if (CanUseDockPoint(classes, terminal.type))
			{
				usable = true;
				if (!IsDockPointReserved(target, i))
				{
					free.push_back(i);
				}
			}
		}
	}
	else if (pub::SpaceObj::GetTerminalInfo(target, index, terminal) == 0)
	{
		found = true;
		if (CanUseDockPoint(classes, terminal.type))
		{
			usable = true;
			if (!IsDockPointReserved(target, index))
			{
				free.push_back(index);
			}
		}
	}

	int result = found ? DOCK_DENIED : DOCK;
	if (usable)
	{
		if (free.empty())
		{
			result = DOCK_IN_USE;
		}
		else
		{
			result = PROCEED_DOCK;
			if (index != -1 || position == nullptr)
			{
				index = *RandomElement(free);
			}
			else
			{
				int nearest = -1;
				float best = FLT_MAX;
				for (int point_index : free)
				{
					Vector point;
					pub::SpaceObj::GetTerminalInfo(target, point_index, terminal);
					pub::SpaceObj::GetHardpoint(target, terminal.hardpoint, &point, nullptr);
					point -= *position;
					const float distance = point.magnitude_squared();
					if (distance < best)
					{
						nearest = point_index;
						best = distance;
					}
				}
				index = nearest;
			}
		}
	}

	if (result != PROCEED_DOCK)
	{
		index = -1;
	}
	return result;
}

int CheckDock(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& ship, const Vector* position,
	const unsigned int& target, int& index)
{
	MPlayer* player = FindPlayerByShip(ship);
	bool may_dock = true;
	if (player != nullptr)
	{
		may_dock = player->may_dock(target);
	}

	// Locked, or not for this player (he is told why).
	if (IsDockLocked(ship, target) || (player != nullptr && !may_dock))
	{
		if (player != nullptr)
		{
			if (player->get_mission() != 0 && !may_dock)
			{
				pub::Player::SendNNMessage(player->client, pub::GetNicknameId("dock_disallowed"));
			}
			else
			{
				pub::Player::SendNNMessage(player->client, pub::GetNicknameId("info_access_denied"));
			}
		}
		index = -1;
		return ACCESS_DENIED;
	}

	// A hostile target (but a gate).
	unsigned int type;
	pub::SpaceObj::GetType(target, type);
	if ((type & OBJ_GATES) == 0 && !(GetObjectAttitude(target, rep) > REP_HOSTILE))
	{
		index = -1;
		if (player != nullptr)
		{
			pub::Player::SendNNMessage(player->client, pub::GetNicknameId("nnv_dock_denied_destination_hostile"));
		}
		return DOCK_HOSTILE;
	}

	// A free docking point; the ship waits while the target moves.
	StopLockedFollowers(ship, target);
	int result = PickDockPoint(classes, target, position, index);
	if (result == PROCEED_DOCK)
	{
		pub::SpaceObj::TerminalInfo terminal;
		pub::SpaceObj::GetTerminalInfo(target, index, terminal);

		Vector velocity;
		Vector angular;
		if (pub::SpaceObj::GetMotion(target, velocity, angular) == 0 &&
			(velocity.magnitude() > 0.01 || angular.magnitude() > 0.01))
		{
			result = DOCK_IN_USE;
		}
	}
	return result;
}

bool IsDockedAtFactionBase(const unsigned int& faction, const unsigned int& object)
{
	unsigned int base;
	pub::SpaceObj::GetDockingTarget(object, base);
	if (base == 0)
	{
		return false;
	}
	BaseInfo* info = FindBaseInfo(base);
	return info != nullptr && info->find_faction(faction) != nullptr;
}

bool BaseHasFaction(const int& rep, const unsigned int& base)
{
	unsigned int faction;
	pub::Reputation::GetAffiliation(rep, faction);
	BaseInfo* info = FindBaseInfo(base);
	return info != nullptr && info->find_faction(faction) != nullptr;
}

// Whether a ship of the classes may dock with the object: it is not locked
// for the ship, its owner is not hostile (towards 'rep', or - without one -
// towards the faction 'affiliation') and it has a docking point the ship may
// use.
bool CanDockWith(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
	const unsigned int& ship, const unsigned int& object)
{
	if (IsDockLocked(ship, object))
	{
		return false;
	}

	const float attitude = rep != -1 ? GetObjectAttitude(object, rep) : GetObjectReputation(object, affiliation);
	return attitude > REP_HOSTILE && HasDockPointFor(classes, object);
}

int GetDockType(const unsigned int& object, VectorSet<unsigned int>& classes)
{
	unsigned int type;
	pub::SpaceObj::GetType(object, type);
	if (type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE))
	{
		return TERMINAL_JUMP;
	}
	if (type & OBJ_AIRLOCK_GATE)
	{
		return TERMINAL_AIRLOCK;
	}
	if (type & OBJ_DOCKING_RING)
	{
		return classes.contains(SHIPCLASS_CAN_USE_BERTHS) ? TERMINAL_RING : TERMINAL_NONE;
	}
	if (classes.contains(SHIPCLASS_CAN_USE_BERTHS))
	{
		return TERMINAL_BERTH;
	}
	if (classes.contains(SHIPCLASS_CAN_USE_SMALL_MOORS))
	{
		return TERMINAL_MOOR_SMALL;
	}
	if (classes.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS))
	{
		return TERMINAL_MOOR_MEDIUM;
	}
	return classes.contains(SHIPCLASS_CAN_USE_LARGE_MOORS) ? TERMINAL_MOOR_LARGE : TERMINAL_NONE;
}
