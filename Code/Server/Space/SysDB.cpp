#include <algorithm>
#include <vector>
#include <unordered_map>

#include <Common/AnimDB.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "SysDB.h"
#include "Space/GameObject.h"
#include "Space/Observer.h"

/*
 * SysDB.cpp
 *
 * The star systems of the server: one StarSystem per system of the
 * universe.
 */

std::map<unsigned int, StarSystem> SysDB::SysMap;
std::unordered_map<unsigned int, GameObject*> SysDB::globalSolarMap;
std::unordered_map<unsigned int, GameObject*> SysDB::globalNonSolarMap;

void SysDB::Startup(unsigned int)
{
	for (Universe::ISystem* system = Universe::GetFirstSystem(); system != nullptr; system = Universe::GetNextSystem())
	{
		auto result = SysMap.insert(std::pair<const unsigned int, StarSystem>(system->get_id(), StarSystem()));
		result.first->second.set_system(system->get_id());
	}
}

void SysDB::Shutdown()
{
	for (auto& entry : SysMap)
	{
		if (entry.second.started)
		{
			entry.second.shutdown();
		}
	}
	SysMap.clear();
	globalSolarMap.clear();
	globalNonSolarMap.clear();
}

void SysDB::Update(float delta)
{
	if (!SinglePlayer())
	{
		AnimDB::Update(delta);
	}

	// Every system a player is in, once.
	std::vector<unsigned int> updated;
	for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
	{
		if (std::find(updated.begin(), updated.end(), player->system) != updated.end())
		{
			continue;
		}

		auto it = SysMap.find(player->system);
		if (it != SysMap.end())
		{
			it->second.update(delta);
		}
		updated.push_back(player->system);
	}
}
