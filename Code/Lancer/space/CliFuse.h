#pragma once

#ifndef LANCER_SPACE_CLIFUSE_H
#define LANCER_SPACE_CLIFUSE_H

#include <map>

#include <Common/Fuse.h>
#include <Common/FuseDB.h>
#include <Common/ID_String.h>

/*
 * space/CliFuse.h
 *
 * The client's fuses (as the server's, Server\Space\ServerFuse.h): a Fuse
 * with the client's actions (space/CliFuseAction.h) and the object it burns
 * on. The database reads every fuse of Common.dll's fuse ini files
 * (FuseDB::m_FuseINIFiles) at Load and deletes them at Shutdown; the objects
 * and the ignite actions find their fuses by name through GetFuses.
 *
 * Common.dll's Fuse calls the actions through their vtables.
 */

class INI_Reader;
struct EquippedObj;

class ClientFuse : public Fuse
{
public:
	ClientFuse(const ID_String& name = ID_String(""), float lifetime = -1.0f) : Fuse(name, lifetime), owner(nullptr)
	{
	}

	// A [Fuse] section: its values and its actions.
	bool Read(INI_Reader& ini);

	// The object it burns on, handed to its actions.
	void SetOwner(EquippedObj* object);

	EquippedObj* owner;
};

class ClientFuseDB : public FuseDB
{
public:
	typedef std::map<unsigned int, ClientFuse*> FuseMap;

	// The fuses by their name's id.
	static FuseMap& GetFuses();

	// Every fuse deleted.
	static void Shutdown();

	// The fuses of every fuse ini file read.
	static void Load();

protected:
	void LoadFile(const char* file);

	FuseMap fuses;

	static ClientFuseDB db;
};

#endif // LANCER_SPACE_CLIFUSE_H
