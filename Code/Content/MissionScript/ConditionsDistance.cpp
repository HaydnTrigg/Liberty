#include <stdio.h>
#include <string.h>

#include <map>

#include <Common/INI_Reader.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "ContentInternal.h"
#include "MissionScript/MissionScript.h"

/*
 * ConditionsDistance.cpp
 *
 * The conditions on where objects are, tested at every heartbeat (the
 * event's data: the time passed): an object's distance from a position
 * (Cnd_DistVec, for the ships of a label Cnd_DistVecLbl) or from another
 * object (Cnd_DistShip), the tether of two ships (Cnd_TetherBroke), a plane
 * (Cnd_CmpToPlane), a circle flown through (Cnd_DistCircle), zones
 * (Cnd_InZone) and trade lanes (Cnd_InTradelane).
 */

namespace
{
	// The ticks of Cnd_DistVec / Cnd_DistShip: when the time runs.
	enum Tick
	{
		TICK_ALWAYS = 0,
		TICK_TOWARDS = 1,						// only while the distance does not grow
		TICK_AWAY = 2,							// only while it does not shrink
	};

	void ReadTick(INI_Reader& ini, unsigned int index, int& tick)
	{
		if (!ini.is_value_empty(index))
		{
			if (!_stricmp(ini.get_value_string(index), "TICK_AWAY"))
			{
				tick = TICK_AWAY;
			}
			else if (!_stricmp(ini.get_value_string(index), "TICK_TOWARDS"))
			{
				tick = TICK_TOWARDS;
			}
			else if (!_stricmp(ini.get_value_string(index), "TICK_ALWAYS"))
			{
				tick = TICK_ALWAYS;
			}
		}
	}

	void ReadSide(INI_Reader& ini, bool& inside)
	{
		const char* side = ini.get_value_string(0);

		if (!_stricmp(side, "inside"))
		{
			inside = true;
		}
		else if (!_stricmp(side, "outside"))
		{
			inside = false;
		}
	}

	// A squared distance on the right side: the time runs (as the tick says)
	// and the condition holds when it has run out; on the wrong side the time
	// starts again.
	bool CountDistance(float dist, bool inside, float distance, int tick, float time, float& last, float& time_left,
		float duration)
	{
		if (inside ? dist < distance : dist > distance)
		{
			const float change = dist - last;

			last = dist;
			if (tick == TICK_ALWAYS || (change <= 0.0f && tick == TICK_TOWARDS) || (change >= 0.0f && tick == TICK_AWAY))
			{
				time_left -= time;
			}
			return time_left <= 0.0f;
		}

		time_left = duration;
		return false;
	}

	// The player has a ship in a system.
	bool IsInSpace(MissionBase* mission)
	{
		return FindPlayer(mission->owner_client) && mission->owner_player->ship != nullptr &&
			mission->owner_player->get_system() != nullptr;
	}

	float SquaredDistance(const Vector& a, const Vector& b)
	{
		const float dx = a.x - b.x;
		const float dy = a.y - b.y;
		const float dz = a.z - b.z;

		return dx * dx + dy * dy + dz * dz;
	}
}

// ---- Cnd_CmpToPlane -------------------------------------------------------

// "Cnd_CmpToPlane = inside / outside, object, x, y, z, d" (the plane:
// normal . p + d = 0; inside is the negative side).
void Cnd_CmpToPlane::read(INI_Reader& ini)
{
	if (!_stricmp("inside", ini.get_value_string(0)))
	{
		side = 0;
	}
	else if (!_stricmp("outside", ini.get_value_string(0)))
	{
		side = 1;
	}

	object = ini.get_value_string(1);
	normal.x = ini.get_value_float(2);
	normal.y = ini.get_value_float(3);
	normal.z = ini.get_value_float(4);
	offset = ini.get_value_float(5);
}

void Cnd_CmpToPlane::activate()
{
	object_id = mission->find_ship_id(object);
}

bool Cnd_CmpToPlane::test(int event, const void* data)
{
	if (!IsInSpace(mission))
	{
		return false;
	}

	if (IsNullID(object_id))
	{
		object_id = mission->find_ship_id(object);
	}

	Vector location;
	Matrix orientation;

	if (!IsNullID(object_id) && pub::SpaceObj::GetLocation(object_id, location, orientation) == 0)
	{
		const float d = dot_product(normal, location) + offset;

		return (d < 0.0f && side == 0) || (d > 0.0f && side == 1);
	}
	return false;
}

// ---- Cnd_DistCircle -------------------------------------------------------

// "Cnd_DistCircle = object, circle"
void Cnd_DistCircle::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	circle = ini.get_value_string(1);
}

// The circle's plane (its position and its -z axis) and radius, and where
// the object is now.
void Cnd_DistCircle::activate()
{
	Matrix orientation;

	circle_id = pub::GetNicknameId(circle);
	pub::SpaceObj::GetLocation(circle_id, center, orientation);
	normal = orientation * Vector(0.0f, 0.0f, -1.0f);
	normal.normalize();
	plane = -dot_product(normal, center);
	pub::SpaceObj::GetRadius(circle_id, radius, center);

	const unsigned int ship = mission->find_ship_id(object);
	if (!IsNullID(ship))
	{
		pub::SpaceObj::GetLocation(ship, last, orientation);
	}
}

// The object flies through the circle (from its last position to this one,
// in the normal's direction).
bool Cnd_DistCircle::test(int event, const void* data)
{
	bool result = false;
	const unsigned int ship = mission->find_ship_id(object);

	if (IsInSpace(mission) && !IsNullID(ship))
	{
		Vector location;
		Matrix orientation;

		if (pub::SpaceObj::GetLocation(ship, location, orientation) == 0)
		{
			const float denominator = (location.x - last.x) * normal.x + (location.y - last.y) * normal.y +
				(location.z - last.z) * normal.z;

			if (denominator != 0.0f)
			{
				const float t = (location.x * normal.x + location.y * normal.y + location.z * normal.z + plane) /
					denominator;
				Vector direction = location - last;

				direction.normalize();
				if (0.0f < t && t < 1.0f && dot_product(normal, direction) > 0.0f &&
					(center - location).magnitude() < radius)
				{
					result = true;
				}
			}
			last = location;
		}
	}
	return result;
}

// ---- Cnd_DistShip ---------------------------------------------------------

// "Cnd_DistShip = inside / outside, object, other, distance [, time [, tick]]"
void Cnd_DistShip::read(INI_Reader& ini)
{
	ReadSide(ini, inside);
	object = ini.get_value_string(1);
	other = ini.get_value_string(2);

	distance = ini.get_value_float(3);
	if (distance > 0.0f)
	{
		distance = distance * distance;
	}

	if (!ini.is_value_empty(4) && ini.get_value_float(4) > 0.0f)
	{
		duration = ini.get_value_float(4);
	}

	ReadTick(ini, 5, tick);
}

void Cnd_DistShip::activate()
{
	if (object.len != 0)
	{
		object_id = mission->find_object_id(object);
	}
	if (other.len != 0)
	{
		other_id = mission->find_object_id(other);
	}
	time_left = duration;
	last = 0.0f;
}

// The two objects (in one system) are nearer / farther than the distance
// for the time.
bool Cnd_DistShip::test(int event, const void* data)
{
	if (data == nullptr || !IsInSpace(mission))
	{
		return false;
	}

	object_id = mission->find_object_id(object);

	Vector location;
	Matrix orientation;

	if (IsNullID(object_id) || pub::SpaceObj::GetLocation(object_id, location, orientation) != 0)
	{
		return false;
	}

	other_id = mission->find_object_id(other);

	Vector other_location;

	if (IsNullID(other_id) || pub::SpaceObj::GetLocation(other_id, other_location, orientation) != 0)
	{
		return false;
	}

	unsigned int system = 0;
	unsigned int other_system = 0;

	pub::SpaceObj::GetSystem(object_id, system);
	pub::SpaceObj::GetSystem(other_id, other_system);
	if (system != other_system)
	{
		return false;
	}

	return CountDistance((location - other_location).magnitude_squared(), inside, distance, tick,
		*static_cast<const float*>(data), last, time_left, duration);
}

void Cnd_DistShip::save(FILE* file)
{
	fprintf(file, "Cnd_DistShip = %f, %f\n", time_left, last);
}

void Cnd_DistShip::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_DistShip"))
		{
			time_left = ini.get_value_float(0);
			last = ini.get_value_float(1);
		}
	}
}

// ---- Cnd_DistVec ----------------------------------------------------------

// "Cnd_DistVec = inside / outside, object, x, y, z, distance [, time [, tick]]"
void Cnd_DistVec::read(INI_Reader& ini)
{
	ReadSide(ini, inside);
	object = ini.get_value_string(1);
	position.x = ini.get_value_float(2);
	position.y = ini.get_value_float(3);
	position.z = ini.get_value_float(4);

	distance = ini.get_value_float(5);
	if (!(distance <= 0.0f))
	{
		distance = distance * distance;
	}

	if (!ini.is_value_empty(6) && ini.get_value_float(6) >= 0.0f)
	{
		duration = ini.get_value_float(6);
	}

	ReadTick(ini, 7, tick);
}

void Cnd_DistVec::activate()
{
	if (object.len != 0)
	{
		object_id = mission->find_ship_id(object);
	}
	time_left = duration;
	last = 0.0f;
}

// The object is inside / outside the sphere for the time.
bool Cnd_DistVec::test(int event, const void* data)
{
	if (data == nullptr || !IsInSpace(mission))
	{
		return false;
	}

	object_id = mission->find_object_id(object);

	Vector location;
	Matrix orientation;

	if (IsNullID(object_id) || pub::SpaceObj::GetLocation(object_id, location, orientation) != 0)
	{
		return false;
	}

	return CountDistance(SquaredDistance(location, position), inside, distance, tick, *static_cast<const float*>(data),
		last, time_left, duration);
}

void Cnd_DistVec::save(FILE* file)
{
	fprintf(file, "Cnd_DistVec = %f, %f\n", time_left, last);
}

void Cnd_DistVec::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_DistVec"))
		{
			time_left = ini.get_value_float(0);
			last = ini.get_value_float(1);
		}
	}
}

// ---- Cnd_DistVecLbl -------------------------------------------------------

// "Cnd_DistVecLbl = inside / outside, any / all, label, x, y, z, distance [,
// time]"
void Cnd_DistVecLbl::read(INI_Reader& ini)
{
	ReadSide(ini, inside);
	any = !_stricmp(ini.get_value_string(1), "any");
	label.id = CreateID(ini.get_value_string(2));
	position.x = ini.get_value_float(3);
	position.y = ini.get_value_float(4);
	position.z = ini.get_value_float(5);

	distance = ini.get_value_float(6);
	if (!(distance <= 0.0f))
	{
		distance = distance * distance;
	}

	if (!ini.is_value_empty(7) && ini.get_value_float(7) >= 0.0f)
	{
		duration = ini.get_value_float(7);
	}
}

void Cnd_DistVecLbl::activate()
{
	time_left = duration;
}

// One ship of the label is inside / outside the sphere for the time. As
// shipped, the ships share one clock: each ship on the right side counts the
// time down, each on the wrong side starts it again.
bool Cnd_DistVecLbl::test_any(float time)
{
	std::multimap<unsigned int, unsigned int>::iterator end = mission->label_objects.upper_bound(label.id);

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id); it != end;
		++it)
	{
		Vector location;
		Matrix orientation;

		if (pub::SpaceObj::GetLocation(it->second, location, orientation) == 0)
		{
			const float dist = SquaredDistance(location, position);

			if ((inside && dist < distance) || (!inside && dist > distance))
			{
				time_left -= time;
				if (time_left <= 0.0f)
				{
					return true;
				}
			}
			else
			{
				time_left = duration;
			}
		}
	}
	return false;
}

// Every ship of the label is inside / outside the sphere for the time.
bool Cnd_DistVecLbl::test_all(float time)
{
	int count = 0;
	std::multimap<unsigned int, unsigned int>::iterator end = mission->label_objects.upper_bound(label.id);

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id); it != end;
		++it)
	{
		Vector location;
		Matrix orientation;

		if (pub::SpaceObj::GetLocation(it->second, location, orientation) == 0)
		{
			const float dist = SquaredDistance(location, position);

			if ((inside && dist < distance) || (!inside && dist > distance))
			{
				count++;
			}
		}
	}

	if (count == static_cast<int>(mission->label_objects.count(label.id)))
	{
		time_left -= time;
		return time_left <= 0.0f;
	}

	time_left = duration;
	return false;
}

bool Cnd_DistVecLbl::test(int event, const void* data)
{
	if (data == nullptr || !IsInSpace(mission))
	{
		return false;
	}

	const float time = *static_cast<const float*>(data);
	return any ? test_any(time) : test_all(time);
}

void Cnd_DistVecLbl::save(FILE* file)
{
	fprintf(file, "Cnd_DistVecLbl = %f\n", time_left);
}

void Cnd_DistVecLbl::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_DistVecLbl"))
		{
			time_left = ini.get_value_float(0);
		}
	}
}

// ---- Cnd_TetherBroke ------------------------------------------------------

// "Cnd_TetherBroke = ship, other, distance, time [, distance]": the tether
// between the two ships (CONTENT_MSG_SHIP_TETHER) breaks when they are
// farther apart than 'distance' for the time; beyond the inner distance the
// time runs only while they do not come nearer.
void Cnd_TetherBroke::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	other = ini.get_value_string(1);

	distance = ini.get_value_float(2);
	if (distance > 0.0f)
	{
		distance = distance * distance;
	}

	duration = ini.get_value_float(3);

	if (!ini.is_value_empty(4))
	{
		inner_distance = ini.get_value_float(4);
		if (!(inner_distance < 0.0f))
		{
			inner_distance = inner_distance * inner_distance;
		}
	}
}

void Cnd_TetherBroke::activate()
{
	time_apart = 0.0f;
	last_distance = 0.0f;
	last_time = 0.0f;
	ship_id = mission->find_ship_id(ship);
	other_id = mission->find_ship_id(other);
}

bool Cnd_TetherBroke::test(int event, const void* data)
{
	bool result = false;

	if (!IsInSpace(mission))
	{
		return false;
	}

	ship_id = mission->find_ship_id(ship);
	other_id = mission->find_ship_id(other);

	if (!IsNullID(ship_id) && !IsNullID(other_id))
	{
		const float dist = GetDistanceSquared(ship_id, other_id);
		const ShipTetherMessage* tether = static_cast<const ShipTetherMessage*>(data);

		if (tether != nullptr && ship_id == tether->ship && other_id == tether->object)
		{
			tethered = !tether->broken;
		}

		if (tethered && distance <= dist)
		{
			const float time = mission->script_time;
			const float elapsed = last_time == 0.0f ? 0.0f : time - last_time;

			last_time = time;

			const float change = last_distance == 0.0f ? 0.0f : dist - last_distance;

			last_distance = dist;
			if (inner_distance <= dist || (inner_distance > dist && change >= 0.0f))
			{
				time_apart += elapsed;
				if (time_apart >= duration)
				{
					result = true;
				}
			}
		}

		if (!tethered)
		{
			time_apart = 0.0f;
		}
	}
	return result;
}

void Cnd_TetherBroke::save(FILE* file)
{
	fprintf(file, "Cnd_TetherBroke = %f, %f\n", time_apart, last_distance);
}

void Cnd_TetherBroke::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("Cnd_TetherBroke"))
		{
			time_apart = ini.get_value_float(0);
			last_distance = ini.get_value_float(1);
		}
	}
}

// ---- Cnd_InTradelane / Cnd_InZone -----------------------------------------

// "Cnd_InTradelane = yes / no, ship"
void Cnd_InTradelane::read(INI_Reader& ini)
{
	in_lane = ini.get_value_bool(0);
	object = ini.get_value_string(1);
}

// The ship ("Player": the player's) is (not) in a trade lane.
bool Cnd_InTradelane::test(int event, const void* data)
{
	if (!FindPlayer(mission->owner_client) || mission->owner_player->ship == nullptr)
	{
		return false;
	}

	NpcDirectives* ship;

	if (!_stricmp(PLAYER_NICKNAME, object))
	{
		ship = mission->owner_player->ship;
	}
	else
	{
		ship = mission->find_ship(object);
	}

	return ship != nullptr && ship->in_trade_lane() == in_lane;
}

// "Cnd_InZone = yes / no, object [, OBJECT_ZONE / EXCLUSION_ZONE /
// NEBULA_ZONE / DUST_ZONE]"
void Cnd_InZone::read(INI_Reader& ini)
{
	inside = ini.get_value_bool(0);
	object = ini.get_value_string(1);

	if (!ini.is_value_empty(2))
	{
		if (!_stricmp(ini.get_value_string(2), "OBJECT_ZONE"))
		{
			zone_type = 0x7FC0;
		}
		else if (!_stricmp(ini.get_value_string(2), "EXCLUSION_ZONE"))
		{
			zone_type = 0x30000;
		}
		else if (!_stricmp(ini.get_value_string(2), "NEBULA_ZONE"))
		{
			zone_type = 0x8000;
		}
		else if (!_stricmp(ini.get_value_string(2), "DUST_ZONE"))
		{
			zone_type = 0x200000;
		}
	}
}

void Cnd_InZone::activate()
{
	object_id = mission->find_object_id(object);
}

// The object is (not) in a zone of the type (outside also holds when no type
// is given).
bool Cnd_InZone::test(int event, const void* data)
{
	if (!FindPlayer(mission->owner_client) || mission->owner_player->ship == nullptr)
	{
		return false;
	}

	object_id = mission->find_ship_id(object);
	if (IsNullID(object_id))
	{
		return false;
	}

	SystemInfo* info = mission->owner_player->get_system();
	if (info == nullptr)
	{
		return false;
	}

	Vector location;
	Matrix orientation;

	if (pub::SpaceObj::GetLocation(object_id, location, orientation) != 0)
	{
		return false;
	}

	unsigned int zones[8];
	unsigned int count;

	pub::System::InZones(info->get_id(), location, 0.0f, zones, 8, count);

	bool in_zone = false;

	for (unsigned int i = 0; i < count; i++)
	{
		unsigned long properties;

		pub::Zone::GetProperties(zones[i], properties);
		if ((properties & zone_type) != 0)
		{
			in_zone = true;
		}
	}

	return in_zone == inside || (!inside && zone_type == 0);
}
