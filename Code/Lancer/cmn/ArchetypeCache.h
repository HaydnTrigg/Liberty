#pragma once

#ifndef LANCER_CMN_ARCHETYPECACHE_H
#define LANCER_CMN_ARCHETYPECACHE_H

#include <EngBase/IEngine.h>

/*
 * cmn/ArchetypeCache.h
 *
 * Up to 256 engine archetypes with the material libraries loaded for them,
 * released when a system or a base is left and at exit. Nothing in the client
 * adds to it.
 */

struct MaterialLibEntry;

struct ArchetypeCache
{
	ArchetypeCache()
	{
		reset();
	}

	~ArchetypeCache()
	{
		release();
	}

	// Forgets every entry (releases nothing).
	void reset()
	{
		for (int i = 0; i < 256; i++)
		{
			archetype[i] = -1;
			materials[i] = nullptr;
		}
		count = 0;
	}

	// Releases the entries' material libraries and archetypes, then resets.
	void release();

	ARCHETYPE_INDEX archetype[256];
	MaterialLibEntry* materials[256];
	int count;
};

extern ArchetypeCache archetypeCache;

#endif // LANCER_CMN_ARCHETYPECACHE_H
