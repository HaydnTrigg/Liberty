#pragma once

#ifndef SYSDB_H
#define SYSDB_H

#include <map>
#include <unordered_map>

#include "Server.h"
#include "StarSystem.h"

/*
 * SysDB.h
 *
 * The star systems of the server: one StarSystem per system of the
 * universe, by system id (SysMap, exported). Startup makes them, Update runs
 * every system a player is in once a frame.
 */

namespace SysDB
{
	//all hashes created using CreateID function have the first bit set
	//solars have their ID field populated with hash of their nickname
	constexpr unsigned int solarHashConst = 0x80000000;

	SERVER_DEC extern std::map<unsigned int, StarSystem> SysMap;
	SERVER_DEC extern std::unordered_map<unsigned int, GameObject*> globalSolarMap;
	SERVER_DEC extern std::unordered_map<unsigned int, GameObject*> globalNonSolarMap;

	void Startup(unsigned int max_players);
	void Shutdown();
	void Update(float delta);
}

#endif // SYSDB_H
