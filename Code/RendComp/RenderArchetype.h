#pragma once

#ifndef RENDERARCHETYPE_H
#define RENDERARCHETYPE_H

#include <vector>

#include "IRenderComponent.h"

/*
 * RenderArchetype.h
 *
 * What the RenderManager keeps for an engine archetype: the levels of detail
 * its render components created for it.
 *
 * Ported from Conquest's EngComps/RenderMgr/RenderArchetype.h and reconciled
 * against the shipped rendcomp.dll (0x6C31E40 - 0x6C32090). Against the
 * Conquest class the per-level switch-in fractions and the minimum / maximum
 * render and LOD distances made way for one table of switch distances, and
 * the archetype remembers the level it was last rendered with.
 */

//--------------------------------------------------------------------------//
// RenderArchetypeLod
//--------------------------------------------------------------------------//

struct RenderArchetypeLod
{
	RENDER_ARCHETYPE	render_arch;		// The render component's handle of this level.
	IRenderComponent*	render_component;	// The render component that created this level.

	RenderArchetypeLod(void) : render_arch(INVALID_RENDER_ARCHETYPE), render_component(nullptr)
	{
	}
};

//--------------------------------------------------------------------------//
// RenderArchetype
//--------------------------------------------------------------------------//

struct RenderArchetype
{
	RenderArchetype(void);
	RenderArchetype(const RenderArchetype& ra);
	RenderArchetype& operator=(const RenderArchetype& ra);

	int get_num_lod_levels(void) const;

	// Drops the levels there are and makes num_lod_levels empty ones.
	bool set_num_lod_levels(int num_lod_levels);

	const RenderArchetypeLod* get_lod_at_level(int lod_level) const;

	bool set_render_archetype_at_level(int lod_level, RENDER_ARCHETYPE render_arch);
	bool set_render_component_at_level(int lod_level, IRenderComponent* render_component);

	// The level to use at the given distance, NULL if there is none.
	const RenderArchetypeLod* get_lod_at_distance(float distance) const;

	// Level 0 is the most detailed one.
	std::vector<RenderArchetypeLod> lod_levels;

	// One more entry than there are levels (none without levels): level N is
	// used from switch_distances[N] to switch_distances[N + 1].
	std::vector<float> switch_distances;

	// The level the archetype was last rendered with, or was told to use;
	// get_num_lod_levels() when it is not to be drawn at all.
	int current_lod;

	// Bit 0 of the archetype flags (IRenderer2::set_archetype_flags). When
	// set, RenderMgr::render_instance asks the engine for the root of the
	// instance before it chooses a level by distance; nothing else reads it.
	bool unknown0C;
};

//

inline RenderArchetype::RenderArchetype(void)
{
	current_lod = 0;
	unknown0C = false;
}

// A copy starts over at level 0 whatever the current level of the original.
inline RenderArchetype::RenderArchetype(const RenderArchetype& ra)
{
	current_lod = 0;
	unknown0C = false;

	operator=(ra);
}

inline RenderArchetype& RenderArchetype::operator=(const RenderArchetype& ra)
{
	lod_levels = ra.lod_levels;
	switch_distances = ra.switch_distances;
	current_lod = 0;
	unknown0C = ra.unknown0C;

	return *this;
}

inline int RenderArchetype::get_num_lod_levels(void) const
{
	return (int)lod_levels.size();
}

inline bool RenderArchetype::set_num_lod_levels(int num_lod_levels)
{
	lod_levels.assign((size_t)num_lod_levels, RenderArchetypeLod());

	// The shipped DLL left the new distances uninitialized.
	switch_distances.clear();
	if (num_lod_levels)
	{
		switch_distances.assign((size_t)num_lod_levels + 1, 0.0f);
	}

	current_lod = 0;
	return true;
}

inline const RenderArchetypeLod* RenderArchetype::get_lod_at_level(int lod_level) const
{
	return &lod_levels[lod_level];
}

inline bool RenderArchetype::set_render_archetype_at_level(int lod_level, RENDER_ARCHETYPE render_arch)
{
	lod_levels[lod_level].render_arch = render_arch;
	return true;
}

inline bool RenderArchetype::set_render_component_at_level(int lod_level, IRenderComponent* render_component)
{
	lod_levels[lod_level].render_component = render_component;
	return true;
}

inline const RenderArchetypeLod* RenderArchetype::get_lod_at_distance(float distance) const
{
	if (distance < 0.0f)
	{
		return nullptr;
	}

	const int num_lod_levels = get_num_lod_levels();

	for (int lod_level = 0; lod_level < num_lod_levels; lod_level++)
	{
		// The first level that reaches as far as the distance.
		if (switch_distances[lod_level + 1] >= distance)
		{
			return &lod_levels[lod_level];
		}
	}

	return nullptr;
}

#endif // RENDERARCHETYPE_H
