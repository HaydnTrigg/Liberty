#include <stdio.h>

#include <list>

#include <Common/INI_Reader.h>

#include "DestroyMission/DestroyMission.h"
#include "MissionDifficulty/MissionDifficulty.h"
#include "NpcClasses.h"

/*
 * MissionBoard.cpp
 *
 * What the mission board shares with the random missions: the description
 * of a random mission (RandomMissionInfo, the [RandomMission] section of a
 * save game), the creator of a mission type, and the systems whose objects
 * the missions keep loaded while they are offered.
 */

namespace
{
	// The time limit of a random mission's clock.
	const float RANDOM_MISSION_TIME = 360.0f;

	// The [RandomMission] value 'name = %g' as Visual C++ 6 printed it.
	void WriteFloat(FILE* file, const char* name, float value)
	{
		char text[32];
		fprintf(file, "%s = %s\n", name, LegacyFormatG(text, sizeof(text), value));
	}
}

RandomMissionInfo::RandomMissionInfo() : player(0), system(0), offer_group(static_cast<unsigned int>(-1)),
	enemy_group(static_cast<unsigned int>(-1)), offer_base(0), offer_ids(0), reward(0), rep_reward(0.0f), rep_hit(0.0f),
	time_limit(RANDOM_MISSION_TIME), difficulty(NO_DIFFICULTY), jump_pref(0)
{
}

void RandomMissionInfo::save(FILE* file)
{
	fprintf(file, "offer_group = %d\n", offer_group);
	fprintf(file, "offer_base = %u\n", offer_base);
	fprintf(file, "offer_ids = %d\n", offer_ids);
	fprintf(file, "reward = %d\n", reward);
	WriteFloat(file, "rep_reward", rep_reward);
	WriteFloat(file, "rep_hit", rep_hit);
	WriteFloat(file, "difficulty", difficulty);
	fprintf(file, "jump_pref = %d\n", jump_pref);
}

void RandomMissionInfo::read_value(INI_Reader& ini)
{
	if (ini.is_value("offer_group"))
	{
		offer_group = ini.get_value_int(0);
	}
	else if (ini.is_value("offer_base"))
	{
		offer_base = ini.get_value_int(0);
	}
	else if (ini.is_value("offer_ids"))
	{
		offer_ids = ini.get_value_int(0);
	}
	else if (ini.is_value("reward"))
	{
		reward = ini.get_value_int(0);
	}
	else if (ini.is_value("rep_reward"))
	{
		rep_reward = ini.get_value_float(0);
	}
	else if (ini.is_value("rep_hit"))
	{
		rep_hit = ini.get_value_float(0);
	}
	else if (ini.is_value("difficulty"))
	{
		difficulty = ini.get_value_float(0);
	}
	else if (ini.is_value("jump_pref"))
	{
		jump_pref = ini.get_value_int(0);
	}
}

// The type is not read: every random mission is a destroy mission.
bool CreateMissionCreator(const char* type, MissionCreateInfo& info)
{
	info.mission = new DestroyMissionCreator;
	return true;
}

void LoadPendingSystem(unsigned int system)
{
	for (unsigned int loaded : RandomMission::loaded_systems)
	{
		if (loaded == system)
		{
			return;
		}
	}

	RandomMission::loaded_systems.push_back(system);
	GetSystemInfo(system)->load(false);
}

void UnloadPendingSystems()
{
	std::list<unsigned int>::iterator it = RandomMission::loaded_systems.begin();
	while (it != RandomMission::loaded_systems.end())
	{
		GetSystemInfo(*it)->unload();
		it = RandomMission::loaded_systems.erase(it);
	}
}
