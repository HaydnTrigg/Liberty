#include <float.h>

#include "ContentInternal.h"

/*
 * ObjDistance.cpp
 *
 * ObjDistance, the space object an NPC of the content controls (the base of
 * NpcPersonality and NpcDirectives): its reputation, its system, where it is,
 * its comm lines in progress and the last ships that attacked it.
 */

NpcObjectInfo::NpcObjectInfo() : base(nullptr), system(nullptr), hit_points(-1)
{
}

NpcObjectInfo::~NpcObjectInfo()
{
}

ObjDistance::ObjDistance(const NpcObjectInfo* info) : id(0), rep(info->rep), base(info->base), system(info->system),
	nickname(info->nickname)
{
}

ObjDistance::~ObjDistance()
{
}

void ObjDistance::cancel_comm(unsigned int, unsigned int comm, bool)
{
	for (std::vector<Comm>::iterator it = comms.begin(); it != comms.end(); ++it)
	{
		if (it->id == comm)
		{
			system->send_comm(id, it->receiver, it->voice, 0, 0, nullptr, 0.5f);
			comms.erase(it);
			return;
		}
	}
}

void ObjDistance::set_comms(const std::vector<Comm>& list)
{
	comms = list;
}

unsigned int ObjDistance::get_affiliation() const
{
	if (rep != nullptr)
	{
		return rep->get_affiliation();
	}
	return static_cast<unsigned int>(-1);
}

int ObjDistance::get_rep() const
{
	if (rep != nullptr)
	{
		return rep->get_rep();
	}
	return -1;
}

void ObjDistance::set_system(SystemInfo* sys)
{
	system = sys;
}

SystemInfo* ObjDistance::get_system() const
{
	return system;
}

Transform ObjDistance::get_transform() const
{
	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(id, position, orientation);
	return Transform(orientation, position);
}

Vector ObjDistance::get_position() const
{
	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(id, position, orientation);
	return position;
}

Matrix ObjDistance::get_orientation() const
{
	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(id, position, orientation);
	return orientation;
}

void ObjDistance::get_motion(Vector& velocity, Vector& angular) const
{
	pub::SpaceObj::GetMotion(id, velocity, angular);
}

// The record of 'ship'; for a new attacker a free record, or else the one
// whose last attack is the oldest, cleared. Always true.
bool ObjDistance::get_attacker(unsigned int ship, Attacker*& attacker)
{
	float oldest_time = FLT_MAX;
	int oldest = -1;
	int free = -1;

	for (int i = 0; i < 8; i++)
	{
		Attacker* a = &attackers[i];
		if (a->ship == ship)
		{
			attacker = a;
			return true;
		}
		if (a->ship == 0)
		{
			free = i;
		}
		if (oldest_time > a->last_time)
		{
			oldest = i;
			oldest_time = a->last_time;
		}
	}

	attacker = &attackers[free != -1 ? free : oldest];
	attacker->clear();
	return true;
}
