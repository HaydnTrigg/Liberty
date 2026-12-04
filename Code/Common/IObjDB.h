#pragma once

#ifndef IOBJDB_H
#define IOBJDB_H

#include "Common.h"

/*
 * IObjDB.h
 *
 * The database of the objects of a star system: the objects (CSimple)
 * connect to it, the AI asks it for objects. The server's StarSystem
 * implements it.
 */

struct IObjRW;
struct ISpatialPartition;

namespace Universe
{
	struct ISystem;
}

struct IObjDB
{
	// Where traverse() is: the node and the list it is in (both null before
	// the first call and after the last object), and the object types wanted.
	struct Iterator
	{
		void* node;
		void* list;
		unsigned int types;
	};

	// The next object of the wanted types; null at the end.
	virtual IObjRW* traverse(Iterator& it) = 0;
	virtual IObjRW* find_object(const unsigned int& id) = 0;
	virtual const Universe::ISystem* get_system() const = 0;

	// The spatial index of the objects of the given types, if there is one.
	virtual ISpatialPartition* get_spatial(unsigned int)
	{
		return nullptr;
	}
};

#endif // IOBJDB_H
