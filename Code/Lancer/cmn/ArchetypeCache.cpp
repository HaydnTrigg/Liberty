#include <DALib/DALib.h>

#include "cmn/ArchetypeCache.h"
#include "cmn/MaterialLib.h"

/*
 * cmn/ArchetypeCache.cpp
 *
 * The archetype cache's release and the cache itself (its destructor
 * releases what is left at exit).
 */

void ArchetypeCache::release()
{
	for (int i = 0; i < count; i++)
	{
		MaterialLib_Release(&materials[i]);
		DALib::Engine->release_archetype(archetype[i]);
	}
	reset();
}

ArchetypeCache archetypeCache;
