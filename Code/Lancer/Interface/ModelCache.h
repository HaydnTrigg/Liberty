#pragma once

#ifndef LANCER_INTERFACE_MODELCACHE_H
#define LANCER_INTERFACE_MODELCACHE_H

#include <vector>

#include <EngBase/IEngine.h>

/*
 * Interface/ModelCache.h
 *
 * The model archetypes the interface keeps loaded, so that the windows'
 * models (Interface/Object3D.h) find their archetype in the engine by name:
 * the contact list loads its icons into it, Object3D::load adds what it
 * loads with its cache argument set, and Win3D_Shutdown releases everything.
 * Interface/Object3D.cpp defines it.
 */

struct MaterialLibEntry;

// An archetype the engine holds for the cache, and the material libraries
// loaded with it.
struct ModelCacheEntry
{
	ModelCacheEntry(ARCHETYPE_INDEX archetype) : archetype(archetype), model_materials(nullptr), materials(nullptr)
	{
	}

	bool operator==(ARCHETYPE_INDEX other) const
	{
		return archetype == other;
	}

	ARCHETYPE_INDEX archetype;			// (-1: released)
	MaterialLibEntry* model_materials;	// the model file's materials
	MaterialLibEntry* materials;		// the extra material library
};

struct ModelCache
{
	// Every archetype and its material libraries released, the list emptied.
	void release();
	// The model file's archetype - loaded with the file's materials and a
	// material library, unless the engine has it already - kept in the list.
	// False if the file cannot be opened or holds no model.
	bool load(const char* file, const char* materials);

	// An archetype entered, unless it is listed.
	void add(ARCHETYPE_INDEX archetype)
	{
		for (const ModelCacheEntry& entry : entries)
		{
			if (entry == archetype)
				return;
		}
		entries.push_back(ModelCacheEntry(archetype));
	}

	std::vector<ModelCacheEntry> entries;
};

extern ModelCache modelCache;

#endif // LANCER_INTERFACE_MODELCACHE_H
