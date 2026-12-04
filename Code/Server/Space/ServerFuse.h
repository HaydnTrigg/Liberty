#pragma once

#ifndef SERVERFUSE_H
#define SERVERFUSE_H

#include <Common/Fuse.h>
#include <Common/ID_String.h>

/*
 * ServerFuse.h
 *
 * A fuse of the server: Common.dll's Fuse (a time line of actions that burns
 * on an object) with the server's actions (ServerFuseAction.h) and the
 * object it burns on. ServerFuseDB reads one of each fuse of the game's fuse
 * files; an object that lights a fuse gets a copy (EqObj::light_fuse).
 */

class INI_Reader;
struct EqObj;

class ServerFuse : public Fuse
{
public:
	ServerFuse(const ID_String& name = ID_String(""), float lifetime = -1.0f) : Fuse(name, lifetime), owner(nullptr),
		destroyRoot(false)
	{
	}

	// Reads the fuse's values and actions (the [fuse] section and the action
	// sections after it).
	bool Read(INI_Reader& ini);

	// The object the fuse burns on, and its actions act on.
	void SetOwner(EqObj* object);

	// The fuse destroys the object (it has a destroy_root action).
	bool DestroysRoot() const
	{
		return destroyRoot;
	}

	EqObj* owner;
	bool destroyRoot;
};

#endif // SERVERFUSE_H
