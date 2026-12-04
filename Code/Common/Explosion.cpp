#include <string.h>

#include <map>

#include "Archetype.h"
#include "ExplosionArch.h"
#include "INI_Reader.h"

/*
 * Explosion.cpp
 *
 * The explosion archetypes: the [Explosion] blocks LoadExplosion reads,
 * kept by id.
 */

namespace
{
	// The values of "process".
	struct ProcessName
	{
		const char* name;
		int process;
	};

	const ProcessName PROCESS_NAMES[] =
	{
		{ "none", 2 },
		{ "shatter", 0 },
		{ "disappear", 1 },
	};

	// The explosions by id.
	std::map<unsigned int, Archetype::Explosion> explosions;
}

Archetype::Explosion::Explosion(const ID_String& nickname) : id(nickname), radius(0), impulse(0), hullDamage(0), energyDamage(0),
	process(1), lifetimeMin(0), lifetimeMax(10000.0f), numChildPieces(0), debrisImpulse(5.0f), innardsDebrisStartTime(-1.0f),
	innardsDebrisNum(0), innardsDebrisRadius(0)
{
}

// One value of an [Explosion] block.
bool Archetype::Explosion::read(INI_Reader& ini)
{
	if (ini.is_value("radius"))
	{
		radius = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("impulse"))
	{
		impulse = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("hull_damage"))
	{
		hullDamage = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("energy_damage"))
	{
		energyDamage = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("lifetime"))
	{
		lifetimeMin = static_cast<float>(ini.value_num(0));
		lifetimeMax = ini.is_value_empty(1) ? lifetimeMin : static_cast<float>(ini.value_num(1));
	}
	else if (ini.is_value("effect"))
	{
		effects.push_back(Effect());
		Effect& effect = effects.back();
		effect.effect = ID_String(ini.get_value_string(0));
		effect.time = ini.is_value_empty(1) ? -1.0f : static_cast<float>(ini.value_num(1));
	}
	else if (ini.is_value("process"))
	{
		const char* name = ini.get_value_string();
		for (const ProcessName& entry : PROCESS_NAMES)
		{
			if (!_stricmp(name, entry.name))
			{
				process = entry.process;
				break;
			}
		}
	}
	else if (ini.is_value("debris_type"))
	{
		debris.push_back(Debris());
		Debris& entry = debris.back();
		entry.type = ID_String(ini.get_value_string(0));
		if (!ini.is_value_empty(1))
		{
			entry.count = static_cast<float>(ini.get_value_int(1));
		}
	}
	else if (ini.is_value("num_child_pieces"))
	{
		numChildPieces = static_cast<int>(ini.value_num(0));
	}
	else if (ini.is_value("debris_impulse"))
	{
		debrisImpulse = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("innards_debris_object"))
	{
		innardsDebrisObjects.push_back(ID_String(ini.get_value_string()));
	}
	else if (ini.is_value("innards_debris_radius"))
	{
		innardsDebrisRadius = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("innards_debris_start_time"))
	{
		innardsDebrisStartTime = static_cast<float>(ini.value_num(0));
	}
	else if (ini.is_value("innards_debris_num"))
	{
		innardsDebrisNum = static_cast<float>(ini.value_num(0));
	}
	return true;
}

// The values of a new explosion (the id stays).
void Archetype::Explosion::reset()
{
	radius = 0;
	impulse = 0;
	hullDamage = 0;
	energyDamage = 0;
	lifetimeMin = 0;
	lifetimeMax = 10000.0f;
	process = 1;
	debrisImpulse = 5.0f;
	numChildPieces = 0;
	innardsDebrisStartTime = -1.0f;
	innardsDebrisNum = 0;
	innardsDebrisRadius = 0;
	effects.clear();
	innardsDebrisObjects.clear();
	debris.clear();
}

Archetype::Explosion* Archetype::GetExplosion(const ID_String& id)
{
	const auto it = explosions.find(id.id);
	return it != explosions.end() ? &it->second : nullptr;
}

// The values of an [Explosion] block; an explosion that is defined again
// starts from the defaults when 'reset' is set.
bool Archetype::LoadExplosion(INI_Reader& ini, bool reset)
{
	Explosion* explosion = nullptr;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			if (!explosion)
			{
				const ID_String id(ini.get_value_string());
				const auto added = explosions.insert(std::make_pair(id.id, Explosion(id)));
				explosion = &added.first->second;
				if (!added.second && reset)
				{
					explosion->reset();
					explosion->id = id;
				}
			}
		}
		else if (explosion)
		{
			explosion->read(ini);
		}
	}
	return explosion != nullptr;
}

void Archetype::FreeExplosions()
{
	explosions.clear();
}
