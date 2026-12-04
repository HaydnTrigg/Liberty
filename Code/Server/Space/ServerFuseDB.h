#pragma once

#ifndef SERVERFUSEDB_H
#define SERVERFUSEDB_H

#include <map>

#include <Common/FuseDB.h>

/*
 * ServerFuseDB.h
 *
 * The fuses of the server, by the id of their name: one of each fuse of the
 * fuse files Common.dll lists (FuseDB::m_FuseINIFiles), read when space
 * starts up and freed when it shuts down.
 */

class ServerFuse;

class ServerFuseDB : public FuseDB
{
public:
	typedef std::map<unsigned int, ServerFuse*> FuseMap;

	static FuseMap& GetFuses();
	static void Load();
	static void Shutdown();

private:
	void LoadFile(const char* file);

	FuseMap fuses;

	static ServerFuseDB db;
};

#endif // SERVERFUSEDB_H
