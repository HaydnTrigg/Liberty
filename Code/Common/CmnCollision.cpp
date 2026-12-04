#include <math.h>

#include <map>

#include "Collision.h"
#include "Common.h"
#include "INI_Reader.h"

/*
 * CmnCollision.cpp
 *
 * The [CollisionConsts] block of constants.ini: the impact damage of each
 * object type and the speed at which an impact does that damage in full.
 */

namespace
{
	// The impact damage by object type.
	std::map<unsigned int, float> impact_damage;

	// The speed of an impact that does the type's damage in full.
	float max_impact_speed = 250.0f;
}

// [CollisionConsts]: damage = type, damage; max_impact_speed = speed.
// Unknown types are ignored.
bool Collision::Load(INI_Reader& ini)
{
	if (!ini.is_header("CollisionConsts"))
	{
		return false;
	}

	while (ini.read_value())
	{
		if (ini.is_value("damage"))
		{
			const unsigned int type = DecodeType(ini.get_value_string(0));
			const float damage = ini.get_value_float(1);
			if (type)
			{
				impact_damage.insert(std::make_pair(type, damage));
			}
		}
		else if (ini.is_value("max_impact_speed"))
		{
			max_impact_speed = ini.get_value_float(0);
		}
	}
	return true;
}

void Collision::Free()
{
	impact_damage.clear();
}

// 0 for a type without an entry.
float Collision::GetImpactDamageFromType(unsigned int type)
{
	const auto it = impact_damage.find(type);
	return it != impact_damage.end() ? it->second : 0.0f;
}

// The type's damage, scaled by the impact speed (relative to
// max_impact_speed) and by how squarely the velocity meets the normal.
float Collision::CalcCollisionDamage(unsigned int type, const Vector& normal, const Vector& velocity)
{
	const float speed = velocity.magnitude();
	if (speed <= 0.0f)
	{
		return 0.0f;
	}

	Vector direction = velocity;
	direction /= speed;

	const float impact = fabsf(dot_product(direction, normal));
	const float force = speed / max_impact_speed;
	return GetImpactDamageFromType(type) * (force * impact);
}

// The heavier side of a collision takes the damage scaled by the mass ratio.
float Collision::CalcCollisionDamage(float impact, float mass, float other_mass)
{
	const float damage = COLLISION_DAMAGE_FACTOR * impact;
	return static_cast<float>(damage * (mass > other_mass ? other_mass / mass : 1.0));
}
