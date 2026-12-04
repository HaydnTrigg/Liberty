#pragma once

#ifndef SRVASTEROID_H
#define SRVASTEROID_H

#include <list>

#include "Server.h"

/*
 * SrvAsteroid.h
 *
 * The server's side of the asteroid fields of a star system: it makes and
 * removes the objects of the asteroids (and asteroid mines) Common.dll's
 * fields report in range of a ship. A multiplayer server reads the fields
 * from the system's ini file (Load); single player takes the fields the
 * client has loaded (Attach).
 */

struct IObjDB;

namespace CmnAsteroid
{
	class CAsteroidSystem;
}

namespace SrvAsteroid
{
	struct SrvAsteroidField;

	// The asteroid fields of one star system.
	class SERVER_DEC SrvAsteroidSystem
	{
	public:
		SrvAsteroidSystem();
		~SrvAsteroidSystem();

		int AddRef();
		int Release();
		void load(const char* file);
		void map_asteroid_fields();
		void set_cmn_system(CmnAsteroid::CAsteroidSystem* system);
		void set_sys_id(unsigned int system);
		void update();

		CmnAsteroid::CAsteroidSystem* cmnSystem;
		std::list<SrvAsteroidField*> fields;
		unsigned int sysID;
		int refCount;
	};

	// The asteroid fields of a system: read for a multiplayer server, taken
	// from the client in single player; their objects once a frame.
	int Load(unsigned int system, const char* file);
	void Attach(unsigned int system);
	int Unload(unsigned int system);
	void Update(IObjDB* database);
}

#endif // SRVASTEROID_H
